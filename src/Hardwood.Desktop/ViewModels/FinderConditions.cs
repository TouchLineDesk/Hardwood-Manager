using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 364: one player in the Transactions finder, at another club or a free agent. Everything the conditions read is
/// worked out once, when it's first needed (the pool is about 7,000 players).</summary>
public sealed partial class TargetRow : ObservableObject
{
    public required Player Player { get; init; }
    /// <summary>His club; null for a free agent.</summary>
    public Team? Club { get; init; }
    public bool Free => Club == null;
    public required string League { get; init; }
    public required int Age { get; init; }
    public required GameSession Session { get; init; }
    public required double Scale { get; init; }
    public required TransferFit Squad { get; init; }
    public required IRelayCommand<TargetRow> Pick { get; init; }

    private FeeRange? _fee;
    /// <summary>What your front office expects the fee to be (zero for a free agent).</summary>
    public FeeRange Fee => _fee ??= Club == null ? default
        : TransferMarket.LikelyFee(Player, TransferMarket.Ask(Player, Club, Session.Today, Scale, Session.League.Finance, Session.PaidFor(Player)), Scouting.Knowledge(Session.HumanTeam, Player));
    private StanceInfo? _stance;
    public StanceInfo? Stance => Club == null ? null : _stance ??= TransferMarket.Stance(Player, Club);
    private bool _asked; private string? _wont;
    /// <summary>Why he wouldn't join you, or null. A full roster doesn't count: that's yours to fix.</summary>
    public string? WontCome
    {
        get
        {
            if (_asked) return _wont;
            _asked = true;
            return _wont = Club == null ? Session.CannotTalkWithRoom(Player)
                : Session.TalksAreOver(Player) ? $"{Player.Name}'s agent won't talk to you again this window." : TransferMarket.WontJoin(Player, Scale, Session.MySalaryScale, Session.Today) ?? Session.AimsHigher(Player);
        }
    }
    private bool? _wages;
    /// <summary>The bid the Deal desk opens on, to the $10K it's made in: a release clause, else the low end of the likely fee (0 for a free agent).</summary>
    public long OpeningBid => Club == null ? 0 : (long)Math.Round((AtClause ? Clause : Fee.Low) / 1e4) * 10_000;
    /// <summary>The owner would fund at least his lowest terms, after the fee the desk would open on (H752, run 536: each condition
    /// counted a contender's whole push by itself, so the list was led by men whose desk showed a red cross).</summary>
    public bool WagesFit => _wages ??= Session.WageFit(Player) is { CanFit: true } w
        && (w.FillsRoster || w.Least <= Session.RoomAfterFee(Player, Session.AgreedFees.ContainsKey(Player.Id) ? 0 : OpeningBid));
    private FitInfo? _fit;
    public FitInfo Fit => _fit ??= Squad.For(Player);
    public long Clause => Player.Contract?.Buyout ?? 0;
    /// <summary>The club's price is the release clause: bidding it is the deal.</summary>
    public bool AtClause => Clause > 0 && Fee.High >= Clause;

    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition.ToString();
    public string CA => Player.CurrentAbility.ToString();
    public string PA => Player.PotentialAbility.ToString();
    public string Sub => Club == null ? $"{FreeWhy} · asks {Budgets.Money(Session.PeekDemand(Player).Wage)}" : $"{Club.FullName} · {Budgets.Money(Player.Contract?.Salary ?? 0)}";
    /// <summary>Run 491 (L8): why a free agent is on the market ("Undrafted senior (class of 2027)", "Veteran let go by …", "· hometown").</summary>
    private string FreeWhy => Session.UnwantedLabel(Player) is { Length: > 0 } why ? why : "Free agent";
    public string StanceText => Club == null ? "Free agent" : AtClause ? "Release clause" : Stance!.Label;
    public string StanceTip => Club == null ? "No fee: straight to a contract" : AtClause ? $"Bid {TransactionsViewModel.Money2(Clause)} and they can't refuse. {Stance!.Why}" : Stance!.Why;
    private TransferStance? Colour => Club == null || AtClause ? null : Stance!.Stance;
    public IBrush StanceBg => Colour switch { TransferStance.WontSell => RedBg, TransferStance.WouldListen => Drawn.AmberBg, TransferStance.WantsHimGone => Drawn.GreenBg, _ => InfoBg };
    public IBrush StanceFg => Colour switch { TransferStance.WontSell => Drawn.Red, TransferStance.WouldListen => Drawn.Amber, TransferStance.WantsHimGone => Drawn.Green, _ => Drawn.Blue };
    public string FeeText => Club == null ? "No fee" : Range(Fee);
    public bool FeeOver => Club != null && Fee.Low > Session.TransferBudgetLeft(Player);
    public IBrush FeeFg => Club == null ? Drawn.Muted : FeeOver ? Drawn.Red : Drawn.Ink;
    public string FeeTip => Club == null ? "A free agent costs no fee" : "What your front office expects his club to want" + (FeeOver ? $": over your transfer budget of {Budgets.Money(Session.TransferBudgetLeft(Player))}" : "");
    public string Come => WontCome is not { } why ? "Yes" : why.Contains("weaker league") ? "Weaker league" : SummerCards.Blocked(why);
    public string ComeTip => WontCome ?? (Club == null ? "He'd talk about a contract now" : "He'd talk about a contract once the fee is agreed");
    public IBrush ComeFg => WontCome == null ? Drawn.Green : Drawn.Red;
    public IBrush FitFg => Fit.Improves ? Drawn.Green : Fit.Kind == FitKind.Later ? Drawn.Amber : Drawn.Muted;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Bg), nameof(Edge))] private bool _picked;
    public IBrush Bg => Picked ? PickedBg : Brushes.Transparent;
    public IBrush Edge => Picked ? Drawn.Gold : Brushes.Transparent;

    /// <summary>"$2.5–4.0M", and "$350–600K" for the small leagues' fees.</summary>
    public static string Range(FeeRange f) => f.Low == f.High ? Budgets.Money(f.Low)
        : f.High < 1_000_000 ? $"${f.Low / 1e3:0}–{f.High / 1e3:0}K" : $"${f.Low / 1e6:0.0}–{f.High / 1e6:0.0}M";

    internal static readonly IBrush RedBg = Drawn.B("#3A1E1E"), InfoBg = Drawn.B("#14243F"), PickedBg = Drawn.B("#222A38");
}

/// <summary>A choice in one of the finder's menus.</summary>
public sealed record MenuPick(string Label, bool On, IRelayCommand Go)
{
    public IBrush Bg => On ? Drawn.GoldBg : Brushes.Transparent;
    public IBrush Fg => On ? Drawn.Gold : Drawn.Ink;
}

/// <summary>Run 364: one row of the finder's condition builder (`danny-transactions-mockup-dec5`, after Football Manager's advanced
/// search): a tick, And / Or, a field, an operator and a value. Rows are read from the top down, left to right.</summary>
public sealed class FinderCondition : ObservableObject
{
    public const string Position = "Position", Age = "Age", Ability = "Ability now", Potential = "Potential", Fee = "Likely fee", Come = "Would he come?", Fits = "Fits you?", Wages = "Wages fit?", League = "League";
    public static readonly string[] AllFields = { Position, Age, Ability, Potential, Fee, Come, Fits, Wages, League };
    public const string Is = "Is", IsNot = "Is not", Between = "Is between", AtLeast = "Is at least", AtMost = "Is at most";
    public const string Improves = "Improves my rotation", DepthOrLater = "Depth / later", Below = "Below my level";
    private static readonly string[] PositionChoices = { "Guard", "Forward", "Centre", "PG", "SG", "SF", "PF" };

    private readonly TransactionsViewModel _owner;
    private string _field, _op, _choice = "";
    private bool _on = true, _or;
    private double _a, _b;

    public FinderCondition(TransactionsViewModel owner, string field)
    {
        _owner = owner; _field = field; _op = OpsOf(field)[0];
        (_a, _b, _choice) = Defaults(field);
        Toggle = new RelayCommand(() => On = !On);
        Flip = new RelayCommand(() => { if (!First) { _or = !_or; Raise(); } });
        Up = new RelayCommand(() => _owner.MoveCondition(this, -1));
        Down = new RelayCommand(() => _owner.MoveCondition(this, 1));
        Remove = new RelayCommand(() => _owner.RemoveCondition(this));
        DecA = new RelayCommand(() => Step(true, -1)); IncA = new RelayCommand(() => Step(true, 1));
        DecB = new RelayCommand(() => Step(false, -1)); IncB = new RelayCommand(() => Step(false, 1));
    }

    public IRelayCommand Toggle { get; }
    public IRelayCommand Flip { get; }
    public IRelayCommand Up { get; }
    public IRelayCommand Down { get; }
    public IRelayCommand Remove { get; }
    public IRelayCommand DecA { get; }
    public IRelayCommand IncA { get; }
    public IRelayCommand DecB { get; }
    public IRelayCommand IncB { get; }

    /// <summary>The three drop-downs' menus (menus, not combo boxes: a combo box drops its pick when its list changes).</summary>
    public IReadOnlyList<MenuPick> FieldMenu => AllFields.Select(f => new MenuPick(f, f == _field, new RelayCommand(() => Field = f))).ToList();
    public IReadOnlyList<MenuPick> OpMenu => Ops.Select(o => new MenuPick(o, o == _op, new RelayCommand(() => Op = o))).ToList();
    public IReadOnlyList<MenuPick> ChoiceMenu => Choices.Select(c => new MenuPick(c, c == _choice, new RelayCommand(() => Choice = c))).ToList();

    private string[] _ops = null!;
    public string[] Ops => _ops ??= OpsOf(_field);
    private IReadOnlyList<string>? _choices;
    public IReadOnlyList<string> Choices => _choices ??= ChoicesOf(_field);

    public string Field
    {
        get => _field;
        set
        {
            if (value == _field || !AllFields.Contains(value)) return;
            _field = value; _ops = OpsOf(value); _op = _ops[0]; _choices = ChoicesOf(value);
            (_a, _b, _choice) = Defaults(value);
            Raise();
        }
    }
    public string Op
    {
        get => _op;
        set
        {
            if (value == _op || !Ops.Contains(value)) return;
            _op = value;
            if (_op == Between && _b < _a) _b = _a;
            Raise();
        }
    }
    public string Choice
    {
        get => _choice;
        set { if (value == _choice || !Choices.Contains(value)) return; _choice = value; Raise(); }
    }
    public bool On { get => _on; set { if (_on == value) return; _on = value; Raise(); } }
    /// <summary>Joined to the rows above with Or instead of And.</summary>
    public bool Or { get => _or; set { if (_or == value) return; _or = value; Raise(); } }
    public double A { get => _a; set { _a = Clamp(value); if (_op == Between && _b < _a) _b = _a; Raise(); } }
    public double B { get => _b; set { _b = Clamp(value); if (_a > _b) _a = _b; Raise(); } }

    public bool First { get; private set; }
    public bool Last { get; private set; }
    public bool CanUp => !First;
    public bool CanDown => !Last;
    public bool IsChoice => ChoicesOf(_field).Count > 0;
    public bool IsNumber => !IsChoice;
    public bool IsBetween => IsNumber && _op == Between;
    public string Tick => _on ? "✓" : "";
    public IBrush TickBg => _on ? Drawn.Gold : Brushes.Transparent;
    public IBrush TickEdge => _on ? Drawn.Gold : Drawn.Bar;
    public string Join => First ? "Where" : _or ? "Or" : "And";
    public IBrush JoinFg => First ? Drawn.Muted : _or ? Drawn.Blue : Drawn.Ink;
    public IBrush JoinBg => First ? Brushes.Transparent : Drawn.Row;
    public double Dim => _on ? 1 : 0.5;
    public string AText => Show(_a, !IsBetween);
    public string BText => Show(_b, false);
    public IBrush AInk => Ink(_a);
    public IBrush BInk => Ink(_b);
    public string ATip => Show(_a, true);
    public string BTip => Show(_b, true);
    /// <summary>How many players are left after this row.</summary>
    public int Left { get; private set; }
    public string LeftText => _on ? $"→ {Left:N0}" : "—";
    public IBrush LeftFg => !_on ? Drawn.Bar : Left == 0 ? Drawn.Red : Drawn.Gold;

    internal void Place(bool first, bool last, int left)
    {
        First = first; Last = last; Left = left;
        OnPropertyChanged(string.Empty);
    }

    public bool Test(TargetRow r)
    {
        if (IsChoice)
        {
            bool hit = _field switch
            {
                Position => _choice switch
                {
                    "Guard" => r.Player.PrimaryPosition is Core.Model.Position.PG or Core.Model.Position.SG,
                    "Forward" => r.Player.PrimaryPosition is Core.Model.Position.SF or Core.Model.Position.PF,
                    "Centre" => r.Player.PrimaryPosition == Core.Model.Position.C,
                    _ => r.Pos == _choice,
                },
                Come => r.WontCome == null == (_choice == "Yes"),
                Wages => r.WagesFit == (_choice == "Yes"),
                Fits => _choice == Improves ? r.Fit.Improves : _choice == Below ? r.Fit.Kind == FitKind.Below : r.Fit.Kind is FitKind.Depth or FitKind.Later,
                _ => r.League == _choice,
            };
            return hit == (_op == Is);
        }
        double v = _field switch { Age => r.Age, Ability => r.Player.CurrentAbility, Potential => r.Player.PotentialAbility, _ => r.Fee.Low / 1e6 };
        const double e = 1e-9;
        return _op switch { Between => v >= _a - e && v <= _b + e, AtLeast => v >= _a - e, _ => v <= _a + e };
    }

    private void Step(bool a, int dir)
    {
        double v = a ? _a : _b, step = _field switch { Age => 1, Fee => _owner.FeeStep, _ => 5 };
        // To the next whole step, so a budget of $6.37M steps to 6.0 or 6.5.
        v = dir > 0 ? Math.Floor(v / step + 1e-6) * step + step : Math.Ceiling(v / step - 1e-6) * step - step;
        if (a) A = v; else B = v;
    }

    private double Clamp(double v) => Math.Round(_field switch { Age => Math.Clamp(v, 16, 45), Fee => Math.Clamp(v, 0, 300), _ => Math.Clamp(v, 40, 200) }, 2);
    private string Show(double v, bool tier) => _field switch
    {
        Age => v.ToString("0"),
        Fee => v == 0 ? "No fee" : $"${v:0.0#}M",
        _ => tier ? $"{v:0} · {PortraitTiers.For((int)v).Name}" : v.ToString("0"),
    };
    private IBrush Ink(double v) => _field is Ability or Potential ? Drawn.B(PortraitTiers.CaInk((int)v)) : Drawn.Ink;

    private static string[] OpsOf(string f) => f switch
    {
        Come or Wages => new[] { Is },
        Position or Fits or League => new[] { Is, IsNot },
        Age => new[] { Between, AtLeast, AtMost },
        Fee => new[] { AtMost, AtLeast, Between },
        _ => new[] { AtLeast, AtMost, Between },
    };
    private IReadOnlyList<string> ChoicesOf(string f) => f switch
    {
        Position => PositionChoices, Come or Wages => new[] { "Yes", "No" }, Fits => new[] { Improves, DepthOrLater, Below }, League => _owner.Leagues, _ => Array.Empty<string>(),
    };
    private (double, double, string) Defaults(string f) => f switch
    {
        Age => (22, 30, ""), Ability => (_owner.UsualAbility, 200, ""), Potential => (Math.Min(200, _owner.UsualAbility + 20), 200, ""),
        Fee => (_owner.BudgetM, Math.Max(_owner.BudgetM, 40), ""), Position => (0, 0, "Centre"), Come or Wages => (0, 0, "Yes"), Fits => (0, 0, Improves), _ => (0, 0, _owner.Leagues.FirstOrDefault() ?? ""),
    };

    private void Raise()
    {
        OnPropertyChanged(string.Empty);
        _owner.Find();
    }
}
