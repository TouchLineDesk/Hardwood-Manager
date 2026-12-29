using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Portraits;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 368: a player's average in one of the five groups; his weakest is outlined in amber.</summary>
public sealed record GroupCell(string Head, int Value, bool Weakest, string Tip)
{
    public string Ink => RatingTiers.Ink(Value);
    public string Fill => RatingTiers.Fill(Value);
    public IBrush Edge => Weakest ? Drawn.Amber : Brushes.Transparent;
}

/// <summary>Run 368: a row of Individual focus.</summary>
public sealed record FocusRow(Player Player, string Sub, string Ca, string Pa, IBrush CaInk, IBrush PaInk, List<GroupCell> Groups, List<DrawnPill> Focus, string Trend, IBrush TrendFg, string SoFar, string TrendTip, bool On, IRelayCommand Go)
{
    public bool HasSoFar => SoFar.Length > 0;
    public string Name => Player.Name;
    public IBrush Bg => On ? Drawn.BlueBg : Brushes.Transparent;
}

/// <summary>Run 368: one attribute under a focus, with its arrow.</summary>
public sealed record FocusAttr(string Label, int Value, string Arrow, IBrush ArrowFg)
{
    public string Ink => RatingTiers.Ink(Value);
    public string Fill => RatingTiers.Fill(Value);
}

public sealed record FocusGroup(string Label, IBrush Top, string Badge, IBrush BadgeBg, IBrush BadgeFg, List<FocusAttr> Attrs);

/// <summary>Run 368: what the picked player's focus does to his growth.</summary>
public sealed record FocusPanel(Player Player, string Sub, List<FocusGroup> Groups, List<string> Pros, List<string> Cons);

/// <summary>Run 368 (queue item 16, `danny-training-plan-mockup-dec5`): Individual focus as drawn. Click a name for what his focus does to
/// each attribute; click a focus to set it. The arrows follow `DevelopmentEngine.ApplyToAttributes`: a focus moves which attributes grow,
/// never how much his ability grows. The engine's 1.6 and 0.8 come out wider once it holds his total to his ability (measured in college, run
/// 368: 1.7-1.9 and 0.5-0.7), so the panel says "faster" and "slower" instead of the mock-up's ×1.6 and ×0.8.</summary>
public sealed partial class StaffViewModel
{
    public const string FollowWeek = "Follow the week";
    public static readonly AttrGroup[] Areas = { AttrGroup.Shooting, AttrGroup.Playmaking, AttrGroup.Defense, AttrGroup.Mental, AttrGroup.Physical };
    private static readonly IBrush[] AreaInks = { Drawn.B("#E0A030"), Drawn.B("#D9772E"), Drawn.B("#3F8FD9"), Drawn.B("#8E6BC9"), Drawn.B("#4FA650") };

    [ObservableProperty] private List<FocusRow> _players = new();
    [ObservableProperty] private FocusPanel? _focusPick;
    private int? _focusId;
    /// <summary>The view brings the panel into sight after a click on a name.</summary>
    internal Action? FocusOpened { get; set; }

    private void FillPlayers()
    {
        var s = Session; var team = s.HumanTeam; var plan = team.Training;
        var order = team.Roster.OrderByDescending(p => p.PotentialAbility - p.CurrentAbility).ThenByDescending(p => p.CurrentAbility).ToList();
        if (order.All(p => p.Id != _focusId)) _focusId = order.FirstOrDefault()?.Id;
        Players = order.Select(p =>
        {
            var (change, _) = s.Projection(p);
            int grown = GameSession.GrownThisSeason(p);   // K110 B (run 581)
            bool leaves = Graduates(p);
            string pa = s.CollegePotentialOf(p)?.ToString() ?? p.PotentialAbility.ToString();
            var groups = Areas.Select(g => (G: g, V: AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Average(a => (double)p.Attributes[a]))).ToList();
            var low = groups.MinBy(x => x.V).G;
            bool own = plan.Focus.TryGetValue(p.Id, out var f);
            var lean = own ? null : plan.FocusFor(p.Id);
            string cls = PlayerViewModel.ShownClass(s, p) is { } c ? $"{c.Short} · " : "";
            return new FocusRow(p, $"{p.PrimaryPosition} · {cls}{p.Age(s.Today)}", p.CurrentAbility.ToString(), pa,
                Drawn.B(PortraitTiers.NumberInk(PortraitTiers.Body(p.CurrentAbility))), Drawn.B(PortraitTiers.NumberInk(PortraitTiers.Badge(int.TryParse(pa, out int v) ? v : p.PotentialAbility))),
                groups.Select(x => new GroupCell(Short(x.G), (int)Math.Round(x.V), x.G == low, $"{AreaName(x.G)}: {x.V:0.0} of 20 on average" + (x.G == low ? " · his weakest" : ""))).ToList(),
                Areas.Select(g => new DrawnPill(AreaName(g), own && f == g, new RelayCommand(() => SetFocus(p, g))))
                    .Prepend(new DrawnPill(lean is { } l && StaffTrainsHere ? $"{FollowWeek} → {AreaName(l)}" : FollowWeek, !own, new RelayCommand(() => SetFocus(p, null)))).ToList(),
                leaves ? "Graduates" : Math.Abs(change) < 0.5 ? "→ steady" : change > 0 ? $"↗ +{change:0}" : $"↘ −{-change:0}", leaves || Math.Abs(change) < 0.5 ? Drawn.Muted : change > 0 ? Drawn.Green : Drawn.Red,
                grown > 0 ? $"+{grown} so far" : "", leaves ? "He turns pro this summer" : $"{(grown > 0 ? $"Up {grown} since the season began. " : "")}The arrow is what's still to come by July 1 at his minutes, before luck. Growth lands month by month, November to July.",
                p.Id == _focusId, new RelayCommand(() => { _focusId = p.Id; FillPlayers(); FocusOpened?.Invoke(); }));
        }).ToList();
        FocusPick = order.FirstOrDefault(p => p.Id == _focusId) is { } pick ? PanelOf(pick) : null;
    }

    /// <summary>In college a senior turns pro this summer, so your training no longer moves him.</summary>
    private bool Graduates(Player p) => Session.InCollege && p.Age(CollegeWorld.NextSummer(Session.Today)) >= CollegeWorld.GraduateAge;

    /// <summary>Sets what he works on (null = the team's week) and shows what it does.</summary>
    public void SetFocus(Player p, AttrGroup? focus)
    {
        if (_loading || !Session.Employed || !TrainingManual) return;   // H52 (run 84)
        var all = Session.HumanTeam.Training.Focus;
        if (focus is { } g) all[p.Id] = g; else all.Remove(p.Id);
        _focusId = p.Id;
        Session.SaveNow();
        FillPlayers();
        FillGauges(Session.HumanTeam.Training, Session.HumanTeam.Training.Sessions());   // how many follow the week
    }

    private FocusPanel PanelOf(Player p)
    {
        var s = Session; var plan = s.HumanTeam.Training;
        bool own = plan.Focus.ContainsKey(p.Id), leaves = Graduates(p);
        var work = plan.FocusFor(p.Id);
        var focus = StaffTrainsHere && !leaves ? work : null;
        double change = leaves ? 0 : s.Projection(p).Change + GameSession.GrownThisSeason(p);   // K110 B: the whole year, so June reads as October did
        // Mental (and young players' physical) growth comes first, so a gain under about 3 leaves next to nothing for his skills.
        bool up = change >= 0.5, down = change <= -0.5, skills = change >= 3;
        int age = p.Age(s.InCollege ? CollegeWorld.NextSummer(s.Today) : new DateOnly(s.League.Season + 1, 7, 1));
        // College players change only as they grow along their path; a pro's mental and physical sides move with age too.
        bool ages = !leaves && (!s.InCollege || up);
        var groups = Areas.Select((g, gi) =>
        {
            (string Badge, IBrush Bg, IBrush Fg, string Arrow, IBrush ArrowFg) x = ("steady", Drawn.Track, Drawn.Grey, "–", Drawn.Muted);
            var normal = ("normal", Drawn.Track, Drawn.Grey, "▲", Drawn.Green);
            (string, IBrush, IBrush, string, IBrush) Extra(string badge) => (badge, Drawn.GreenBg, Drawn.Green, "▲▲", Drawn.Green);
            if (IsSkill(g)) x = skills ? focus != null ? focus == g ? Extra("faster") : ("slower", Drawn.AmberBg, Drawn.Amber, "▽", Drawn.Amber) : normal : up && focus == g ? ("a little", Drawn.GreenBg, Drawn.Green, "▲", Drawn.Green) : down ? ("declining", Drawn.Track, Drawn.Grey, "▼", Drawn.Red) : x;
            else if (!ages) { }
            else if (g == AttrGroup.Mental) x = focus == g ? Extra("extra") : age <= 31 ? normal : x;
            else if (age >= 30) x = focus == g ? ("slower decline", Drawn.AmberBg, Drawn.Amber, "▼", Drawn.Amber) : ("declining", Drawn.Track, Drawn.Grey, "▼", Drawn.Red);
            else x = focus == g ? Extra("extra") : up || age <= 22 ? normal : x;
            return new FocusGroup(AreaName(g), AreaInks[gi], x.Badge, x.Bg, x.Fg,
                AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Select(a => new FocusAttr(PlayerViewModel.ShortName(a), p.Attributes[a], x.Arrow, x.ArrowFg)).ToList());
        }).ToList();

        var (pros, cons) = leaves ? (new[] { "Nothing left to plan: he turns pro this summer" }, new[] { "A focus changes nothing for him now" })
            : !StaffTrainsHere ? (new[] { "Nothing to gain from a focus here" }, new[] { "In this league what a player works on doesn't change his growth" })
            : !up && (focus == null || IsSkill(focus) || !ages) ? (new[] { focus == null ? "Nothing to slow down" : "Ready if he starts growing again" }, new[] { "He isn't growing this year, so a focus on his skills changes little" })
            : !skills && (focus == null || IsSkill(focus)) ? (new[] { focus == null ? "Even growth, what there is of it" : $"What little skill growth he has goes to {AreaName(focus.Value)}" }, new[] { "He's only growing a little this year" })
            : IsSkill(focus) ? (new[] { $"{AreaName(focus!.Value)} attributes grow faster", "The best way to fix a weak skill group or build a specialist" },
                new[] { "The other two skill groups grow slower", "His ability grows the same either way: this is a trade" })
            : focus == AttrGroup.Mental || focus == AttrGroup.Physical ? (new[] { focus == AttrGroup.Physical && age >= 30 ? "Slows the physical decline that starts at 30" : $"Extra {AreaName(focus.Value).ToLowerInvariant()} growth this year" },
                new[] { "The extra comes out of his skills, which grow slower: his ability grows the same" })
            : (new[] { "Even growth across the skill groups", "Nothing slowed down" }, new[] { "No group grows faster", "His weakest group stays his weakest" });
        string cls = PlayerViewModel.ShownClass(s, p) is { } c ? $"{c.Short} · " : "";
        return new(p, $"{p.PrimaryPosition} · {cls}{p.Age(s.Today)} · focus: {(own ? AreaName(work!.Value) : FollowWeek + (focus is { } l ? $" (it leans {AreaName(l)})" : StaffTrainsHere ? " (no lean: even)" : ""))}", groups, pros.ToList(), cons.ToList());
    }
}
