using Avalonia.Media;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Makes one button: the page or the live panel decides whether it can be pressed and what pressing it does around the change.</summary>
public delegate Choice PlanButton(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null);

/// <summary>
/// Run 378 (Danny, Dec 8: the live game's tactics panel should match the Tactics page): the plan's questions, buttons and
/// lines, written once. <see cref="TacticsViewModel"/> and <see cref="LiveGameViewModel"/> both build their rows here, so
/// the two can't drift apart.
/// </summary>
public static class PlanRows
{
    /// <summary>The three-way choices on the engine's 0–100 scales: just past where <see cref="RailWords"/> changes its word.</summary>
    public const int Low = 30, Mid = 50, High = 70;

    public static string Tip(SystemOption o) => o.Description + (o.HasReasons ? "\n" + string.Join("\n", o.Reasons) : "");

    /// <summary>What the chosen system or scheme is, and how it does against <paramref name="against"/> when that matters.</summary>
    /// <param name="fit">How well it suits the roster, 0 to 1: the stars on its button. H818 (run 562): when they point the other way from
    /// the matchup, the line says that they are two answers to two questions.</param>
    public static string Line(string describe, double matchup, string? against, double fit = 0.5)
    {
        int i = describe.IndexOf(". ", StringComparison.Ordinal);
        return (i > 0 ? describe[..i] : describe).TrimEnd('.') + (against != null && Math.Abs(matchup) >= MatchupRead.Notable ? $". {(matchup > 0 ? (fit <= 0.4 ? "Few stars: it doesn't suit your players. But it's good" : "Good") : fit >= 0.7 ? "The stars are for your players: it suits them, but it's bad" : "Bad")} against {against}." : ".");
    }

    public static ChoiceRow System(PlanButton b, IReadOnlyCollection<SystemOption> all, OffensiveSystem now, Action<SystemOption> set, string? against) =>
        new("What do you run?", all.Select(o => b(o.Name, o.System == now, () => set(o), Tip(o), o.Fit * 5)).ToList(),
            Line(Systems.Describe(now), all.FirstOrDefault(o => o.System == now)?.Matchup ?? 0, against, all.FirstOrDefault(o => o.System == now)?.Fit ?? 0.5));

    public static ChoiceRow Scheme(PlanButton b, IReadOnlyCollection<SystemOption> all, DefensiveScheme now, Action<SystemOption> set, string? against) =>
        new("How do you defend?", all.Select(o => b(o.Name, o.Scheme == now, () => set(o), Tip(o), o.Fit * 5)).ToList(),
            Line(Systems.Describe(now), all.FirstOrDefault(o => o.Scheme == now)?.Matchup ?? 0, against, all.FirstOrDefault(o => o.Scheme == now)?.Fit ?? 0.5));

    /// <summary>Slow, Normal, Fast; a pace set further out (an older save) shows as itself until you change it.</summary>
    public static ChoiceRow Pace(PlanButton b, double pace, double normal, Action<double> set, string tip)
    {
        int pi = Paces.Index(pace, normal);
        return new("How fast?", Enumerable.Range(0, Paces.Steps.Length).Where(i => i is >= 1 and <= 3 || i == pi)
                .Select(i => b(Paces.Steps[i].Label, i == pi, () => set(normal + Paces.Steps[i].Offset), tip)).ToList(),
            pi < 2 ? "Fewer possessions: helps the weaker team." : pi > 2 ? "More possessions: helps the better team." : "Your league's usual tempo.");
    }

    private static ChoiceRow Three(PlanButton b, string ask, double value, Func<double, string> word, Action<int> set, string low, string mid, string high, string tip)
    {
        string now = word(value);
        return new ChoiceRow(ask, new[] { Low, Mid, High }.Select(v => b(word(v), word(v) == now, () => set(v), tip)).ToList(), now == word(Low) ? low : now == word(High) ? high : mid);
    }

    public static ChoiceRow Threes(PlanButton b, double v, Action<int> set) => Three(b, "How many threes?", v, RailWords.Threes, set,
        "Fewer threes, more shots inside.", "The usual mix for your system.", "More threes, fewer shots inside.", TacticsGuide.SliderLine(TacticsGuide.Slider.ThreeEmphasis, v));
    public static ChoiceRow Stars(PlanButton b, double v, Action<int> set) => Three(b, "Who shoots?", v, RailWords.Stars, set,
        "Shots are spread around.", "Better scorers shoot a bit more.", "Your best scorers take more shots.", TacticsGuide.SliderLine(TacticsGuide.Slider.StarUsage, v));
    public static ChoiceRow Glass(PlanButton b, double v, Action<int> set) => Three(b, "After you miss?", v, RailWords.Glass, set,
        "Fewer offensive rebounds.", "A normal share of offensive rebounds.", "More offensive rebounds.", TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, v));
    public static ChoiceRow Pressure(PlanButton b, double v, Action<int> set, bool college) => Three(b, "How aggressive?", v, RailWords.Pressure, set,
        "You force fewer turnovers.", "A normal number of turnovers forced.", "You force more turnovers.", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, v, college: college));

    public static ChoiceRow Double(PlanButton b, bool on, Action<bool> set, Player? star, Action? again = null) => new("Double their star?", new[]
    {
        b("No", !on, () => set(false), "One man guards him.") with { Again = again },
        b("Yes", on, () => set(true), "He shoots less and worse; his teammates get open looks.") with { Again = again },
    }, on ? $"{star?.LastName ?? "Their star"} shoots less. Others get open looks." : "One man guards him.", Sub: star?.Name ?? "");

    public static ChoiceRow Press(PlanButton b, bool on, Action<bool> set, string tip) => new("Full-court press?", new[]
    {
        b("No", !on, () => set(false), tip), b("Yes", on, () => set(true), tip),
    }, on ? "More turnovers, but easy layups and tired legs." : "You pick them up at half court.");

    /// <summary>Who guards <paramref name="them"/>: each of your five, with how he'd do.</summary>
    public static ChoiceRow Guard(PlanButton b, Player them, bool star, IEnumerable<Player> ours, Player now, Action<Player> set, IReadOnlyList<Player> roster)
    {
        var th = TacticsViewModel.Threat(them);
        return new ChoiceRow(them.Name, ours.Select(d =>
        {
            int g = TacticsViewModel.Grade(d, them);
            var (word, color) = g >= 2 ? ("Edge", Controls.StatChip.Good) : g >= -1 ? ("Even", Controls.StatChip.Muted) : ("Mismatch", Controls.StatChip.Bad);
            return b(Lineups.Label(d, roster), d.Id == now.Id, () => set(d),
                $"{d.Name}: {(th.Interior ? "interior" : "perimeter")} defence {TacticsViewModel.DefenceAgainst(d, th.Interior)} against {th.Word.ToLowerInvariant()} {th.Value}, and how good each man is overall.", sub: word, color: color);
        }).ToList(), Sub: $"{them.PrimaryPosition}{(star ? " · best scorer" : "")}", Player: them);
    }

    /// <summary>His three likeliest roles (his best first, the one in use always there), or all of them, and the button between the two.</summary>
    public static ChoiceRow Role(PlanButton b, Player p, IReadOnlyList<RoleChoice> all, RoleChoice now, bool open, Action<RoleChoice> set, Action toggle, string sub)
    {
        var best = Roles.Best(p);
        var top = all.OrderByDescending(c => c.Role == best).Take(3).ToList();
        if (!top.Contains(now)) top[^1] = now;
        var picks = (open ? all : top).Select(c => b(c.Name, c == now, () => set(c), Roles.Info(c.Role).Summary, c.Stars)).ToList();
        picks.Add(new Choice(open ? "Fewer" : "More…", false, toggle, open ? "Show his three likeliest roles" : "Show every role"));
        // D99 (run 563): what makes him different, and whether he is being used for it.
        string line = Unicorns.Of(p) is not { } g ? "" : Unicorns.Playing(p, now.Role) != null ? $"He {Unicorns.Words(g)}. {Unicorns.Does(g)}"
            : $"He {Unicorns.Words(g)}, and this role doesn't use it. {Roles.Info(best).Name} does.";
        return new ChoiceRow(p.Name, picks, line, Sub: sub, Player: p);
    }

    public static List<RoleChoice> RoleChoices(Player p) => Roles.All.Select(i => new RoleChoice { Role = i.Role, Stars = Roles.Stars(p, i.Role) })
        .OrderByDescending(c => Roles.Natural(p, c.Role)).ThenByDescending(c => c.Stars).ToList();

    /// <summary>One play: less, normal or more of it.</summary>
    public static ChoiceRow Play(PlanButton b, string name, string sub, int step, string tip, Action<int> set) =>
        new(name, new[] { (-2, "Less"), (0, "Normal"), (2, "More") }.Select(x => b(x.Item2, Math.Sign(step) == Math.Sign(x.Item1), () => set(x.Item1), tip)).ToList(), Sub: sub);

    public static SystemOption Option(OffensiveSystem s, IReadOnlyCollection<Player> rot, FitLevel level, double matchup) => new()
    {
        Name = Systems.Name(s), Description = Systems.Describe(s), Fit = Systems.Fit(s, rot, level), System = s, Matchup = matchup,
        Reasons = Systems.Reasons(s, rot, level).Select(Mark).ToList(),
    };
    public static SystemOption Option(DefensiveScheme d, IReadOnlyCollection<Player> rot, FitLevel level, double matchup) => new()
    {
        Name = Systems.Name(d), Description = Systems.Describe(d), Fit = Systems.Fit(d, rot, level), Scheme = d, Matchup = matchup,
        Reasons = Systems.Reasons(d, rot, level).Select(Mark).ToList(),
    };
    private static string Mark(Systems.FitReason r) => (r.Effect >= 0.025 ? "+ " : r.Effect <= -0.025 ? "− " : "· ") + r.Text;
}
