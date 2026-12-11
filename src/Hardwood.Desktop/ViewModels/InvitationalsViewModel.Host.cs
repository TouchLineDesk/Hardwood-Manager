using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;

namespace Hardwood.Desktop.ViewModels;

/// <summary>I3: a swatch or a symbol/shape chip in the event builder.</summary>
public sealed record HostPick(string Key, string Label, bool On, bool Enabled, string Tip, IBrush Fill, IRelayCommand Go)
{
    public IBrush Border => On ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
    public IBrush Bg => On ? InvitationalsViewModel.GoldDim : InvitationalsViewModel.Chip;
    public Thickness Ring => On ? new Thickness(2) : new Thickness(1);
    public InvitationalEvent? Preview { get; init; }
}

/// <summary>I3: a program the host can invite by hand.</summary>
public sealed record HostInvite(Hardwood.Core.Model.Team Team, string Name, string Line, bool On, bool Enabled, string Tip, IRelayCommand Go)
{
    public IBrush Border => On ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
    public IBrush Bg => On ? InvitationalsViewModel.GoldDim : InvitationalsViewModel.Chip;
}

/// <summary>I3: a line of the builder's money projection.</summary>
public sealed record HostMoney(string Label, string Value, IBrush Fg);

/// <summary>
/// I3 (`danny-invitationals-dec10`, host your own; the mock-up's 'Host your own' screen): the event builder. Name; a crest
/// (12 symbols, 5 badge shapes) or an uploaded logo; main and trim colours from 20 presets or any colour (a hue slider or a
/// hex code) with the contrast check; the holiday slot; the venue; the format; entry and money; hand-picked invitations; and
/// the live projection (bids expected against open places, a season's money).
/// </summary>
public sealed partial class InvitationalsViewModel
{
    [ObservableProperty] private bool _showBuilder;
    [ObservableProperty] private bool _canHost;
    [ObservableProperty] private string _hostButtonText = "Event builder";
    [ObservableProperty] private string _hostButtonTip = "";
    [ObservableProperty] private string _builderKicker = "";
    [ObservableProperty] private string _builderName = "";
    [ObservableProperty] private InvitationalEvent? _builderPreview;
    [ObservableProperty] private IReadOnlyList<HostPick> _symbolPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _shapePicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _mainPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _trimPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _slotPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _venuePicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _formatPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostPick> _regionPicks = Array.Empty<HostPick>();
    [ObservableProperty] private IReadOnlyList<HostInvite> _invitePicks = Array.Empty<HostInvite>();
    [ObservableProperty] private IReadOnlyList<HostMoney> _moneyLines = Array.Empty<HostMoney>();
    [ObservableProperty] private string _mainHex = "";
    [ObservableProperty] private string _trimHex = "";
    [ObservableProperty] private double _mainHue;
    [ObservableProperty] private double _trimHue;
    [ObservableProperty] private string _contrastLine = "";
    [ObservableProperty] private string _logoLine = "";
    [ObservableProperty] private bool _hasLogo;
    [ObservableProperty] private string _minPrestigeText = "";
    [ObservableProperty] private string _feeText = "";
    [ObservableProperty] private string _buyInText = "";
    [ObservableProperty] private string _ticketText = "";
    [ObservableProperty] private string _inviteLine = "";
    [ObservableProperty] private string _bidsLine = "";
    [ObservableProperty] private double _bidsFill;
    [ObservableProperty] private string _netLine = "";
    [ObservableProperty] private IBrush _netFg = Brushes.Transparent;
    [ObservableProperty] private string _builderNote = "";
    [ObservableProperty] private bool _canSaveHost;
    [ObservableProperty] private string _saveHostTip = "";
    [ObservableProperty] private string _saveHostText = "Create event";

    /// <summary>Whether a full-page layer (the bid dialog or the event builder) covers the page.</summary>
    public bool ShowLayer => ShowBid || ShowBuilder;
    partial void OnShowBuilderChanged(bool value) => OnPropertyChanged(nameof(ShowLayer));
    partial void OnShowBidChanged(bool value) => OnPropertyChanged(nameof(ShowLayer));

    private HostedEvent _spec = new();
    private bool _building;

    /// <summary>The builder's spec as it stands (tests set fields through the commands, or read it).</summary>
    public HostedEvent Spec => _spec;

    /// <summary>The careers folder's "Event logos" folder, where an uploaded logo is copied (tests point it elsewhere).</summary>
    public static string LogoFolder => Path.Combine(StartViewModel.CareersFolder, "Event logos");

    private void RefreshHostPanel(CollegeWorld c)
    {
        var have = c.Hosted(Me);
        string? block = have == null ? c.HostBlock(Me) : null;
        CanHost = block == null;
        HostButtonText = have == null ? "Event builder" : $"Edit {have.Name}";
        HostButtonTip = block ?? "";
    }

    [RelayCommand]
    private void OpenBuilder()
    {
        if (C is not { } c) return;
        _spec = c.Hosted(Me)?.Copy() ?? new HostedEvent
        {
            Name = $"{c.Program(Me)!.City} Holiday Classic".Replace("  ", " "), Main = Hex(Session.HumanTeam.PrimaryColor, "#1B2433"), Trim = Hex(Session.HumanTeam.SecondaryColor, "#E2C172"),
        };
        _spec.Host = Me;
        _building = true;
        BuilderName = _spec.Name;
        _building = false;
        ShowBuilder = true; ShowBid = false; Message = "";
        BuildBuilder();
    }

    private static string Hex(string? s, string fallback) => Color.TryParse(s, out var col) ? $"#{col.R:X2}{col.G:X2}{col.B:X2}" : fallback;

    [RelayCommand] private void CloseBuilder() { ShowBuilder = false; Refresh(); }

    partial void OnBuilderNameChanged(string value) { if (_building || !ShowBuilder) return; _spec.Name = value; BuildBuilder(); }
    partial void OnMainHueChanged(double value) { if (_building || !ShowBuilder) return; _spec.Main = FromHue(value, 0.55, 0.24); BuildBuilder(); }
    partial void OnTrimHueChanged(double value) { if (_building || !ShowBuilder) return; _spec.Trim = FromHue(value, 0.85, 0.72); BuildBuilder(); }

    /// <summary>Typed hex codes (any colour): applied when they parse.</summary>
    public void SetHex(bool main, string text)
    {
        var t = text.Trim();
        if (!t.StartsWith('#')) t = "#" + t;
        if (t.Length != 7 || !Color.TryParse(t, out _)) { BuilderNote = "A colour is six hex digits, like #1B2433."; return; }
        if (main) _spec.Main = t.ToUpperInvariant(); else _spec.Trim = t.ToUpperInvariant();
        BuildBuilder();
    }

    internal static string FromHue(double hue, double sat, double light)
    {
        double c = (1 - Math.Abs(2 * light - 1)) * sat, x = c * (1 - Math.Abs(hue / 60 % 2 - 1)), m = light - c / 2;
        var (r, g, b) = hue switch { < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x), < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x) };
        return $"#{(int)Math.Round((r + m) * 255):X2}{(int)Math.Round((g + m) * 255):X2}{(int)Math.Round((b + m) * 255):X2}";
    }

    /// <summary>Steps a number on the builder (+1 or -1): minimum prestige by 5, fee and buy-in by $10K, the ticket by $5.</summary>
    public void Step(string what, int dir)
    {
        switch (what)
        {
            case "prestige": _spec.MinPrestige = Math.Clamp(_spec.MinPrestige + 5 * dir, 0, 80); break;
            case "fee": _spec.Fee = Math.Clamp(_spec.Fee + 10_000 * dir, 0, 300_000); break;
            case "buyin": _spec.BuyIn = Math.Clamp(_spec.BuyIn + 10_000 * dir, 0, 200_000); break;
            case "ticket": _spec.Ticket = Math.Clamp(_spec.Ticket + 5 * dir, 10, 150); break;
        }
        BuildBuilder();
    }

    [RelayCommand] private void StepUp(string what) => Step(what, 1);
    [RelayCommand] private void StepDown(string what) => Step(what, -1);

    /// <summary>
    /// Takes an uploaded logo: PNG, JPG or WebP up to 2 MB that decodes as an image, copied into the careers folder's "Event logos"
    /// folder (the save keeps the copy's name, never the original path). Null when taken, else why not.
    /// </summary>
    public string? UseLogo(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".svg") return "SVG can't be drawn by the game yet: export the logo as a PNG (or JPG or WebP) and upload that.";
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) return "A logo must be a PNG, JPG or WebP file.";
        var info = new FileInfo(path);
        if (!info.Exists) return "That file isn't there.";
        if (info.Length > 2_000_000) return "That file is over 2 MB: use a smaller logo.";
        try
        {
            // Decoded at a capped width, so a small file of huge dimensions can't eat the memory.
            using var s = File.OpenRead(path);
            using var bmp = Avalonia.Media.Imaging.Bitmap.DecodeToWidth(s, 256);
            if (bmp.PixelSize.Width < 16 || bmp.PixelSize.Height < 16) return "That image is too small (16 × 16 at least).";
        }
        catch (Exception) { return "That file isn't an image the game can read."; }
        string name = $"event-{Me}-{DateTime.UtcNow:yyyyMMddHHmmss}{(ext == ".jpeg" ? ".jpg" : ext)}";
        try { Directory.CreateDirectory(LogoFolder); File.Copy(path, Path.Combine(LogoFolder, name), overwrite: true); }
        catch (Exception ex) { return $"The logo couldn't be copied into the careers folder ({ex.Message})."; }
        _spec.Logo = name;
        BuildBuilder();
        return null;
    }

    [RelayCommand] private void RemoveLogo() { _spec.Logo = null; BuildBuilder(); }

    public void BuildBuilder()
    {
        if (C is not { } c) return;
        var h = _spec;
        var have = c.Hosted(Me);
        int? editSeason = c.HostEditSeason(Session.Today);
        int season = editSeason ?? c.Season.Year + 1;
        BuilderKicker = have == null ? $"HOST YOUR OWN · FIRST HELD {SeasonText(season)}" : $"YOUR EVENT · CHANGES APPLY FROM {SeasonText(season)}";
        BuilderPreview = new InvitationalEvent(CollegeWorld.OwnKey, h.Name.Length > 0 ? h.Name : "Your event", h.Kind, h.Size, "", "", h.Symbol, h.Main, h.Trim)
            { HostId = Me, Shape = h.Shape, Logo = h.Logo, Format = h.Format };
        HostPick P(string key, string label, bool on, Action go, string fill = "#00000000", bool enabled = true, string tip = "") =>
            new(key, label, on, enabled, tip, B(fill), new RelayCommand(() => { go(); BuildBuilder(); }));
        SymbolPicks = CollegeWorld.HostSymbols.Select(s => P(s, s, h.Symbol == s && h.Logo == null, () => { h.Symbol = s; h.Logo = null; }) with
            { Preview = new InvitationalEvent("pick", "", h.Kind, 4, "", "", s, h.Main, h.Trim) { Shape = h.Shape } }).ToList();
        ShapePicks = CollegeWorld.HostShapes.Select(s => P(s, s, h.Shape == s, () => h.Shape = s) with
            { Preview = new InvitationalEvent("pick", "", h.Kind, 4, "", "", h.Symbol, h.Main, h.Trim) { Shape = s } }).ToList();
        MainPicks = CollegeWorld.HostColours.Select(col => P(col, col, h.Main == col, () => h.Main = col, col)).ToList();
        TrimPicks = CollegeWorld.HostColours.Select(col => P(col, col, h.Trim == col, () => h.Trim = col, col)).ToList();
        _building = true;
        MainHex = h.Main; TrimHex = h.Trim;
        _building = false;
        double contrast = ThemeService.Contrast(Color.Parse(h.Trim), Color.Parse(h.Main));
        ContrastLine = contrast < 3 ? $"The trim fades into the main colour ({contrast:0.0}:1; 3:1 reads): pick a lighter or darker trim." : $"Contrast {contrast:0.0}:1 · the trim reads on the main colour.";
        HasLogo = h.Logo != null;
        LogoLine = h.Logo != null ? "Your logo · shown on the hub, the event page and the bid screens" : "PNG, JPG or WebP, up to 2 MB · kept in the careers folder";
        SlotPicks = CollegeWorld.HostSlots.Select(s => P(s.Key, s.Label, h.Slot == s.Key, () => h.Slot = s.Key)).ToList();
        VenuePicks = new[] { P("", "Home arena", h.City.Length == 0, () => h.City = "") }
            .Concat(CollegeWorld.HostCities.Select(city => P(city, city, h.City == city, () => h.City = city))).ToList();
        FormatPicks = new[]
        {
            P("4", "Bracket · 4", h.Format == HostFormat.Bracket4, () => h.Format = HostFormat.Bracket4),
            P("8", "Bracket · 8", h.Format == HostFormat.Bracket8, () => h.Format = HostFormat.Bracket8),
            P("12", "Bracket · 12", false, () => { }, enabled: false, tip: "A field of twelve needs byes the bracket doesn't draw yet"),
            P("rr", "Round robin · 4", h.Format == HostFormat.RoundRobin, () => h.Format = HostFormat.RoundRobin),
            P("sc", "Showcase · 4", h.Format == HostFormat.Showcase, () => h.Format = HostFormat.Showcase),
        };
        RegionPicks = new[] { P("", "Any region", h.Region.Length == 0, () => h.Region = "") }
            .Concat(CollegeWorld.HostRegions.Select(r => P(r, r, h.Region == r, () => h.Region = r))).ToList();
        MinPrestigeText = h.MinPrestige == 0 ? "None" : $"{h.MinPrestige}+";
        FeeText = CollegeWorld.Money(h.Fee); BuyInText = CollegeWorld.Money(h.BuyIn); TicketText = $"${h.Ticket}";
        if (h.Invites.Count > h.Size - 1) h.Invites = h.Invites.Take(h.Size - 1).ToList();
        double mine = c.InvPrestige(Me);
        var probe = new InvitationalEvent(CollegeWorld.OwnKey, "", h.Kind, h.Size, "", "", h.Symbol, h.Main, h.Trim)
            { MinPrestige = h.MinPrestige, Regions = h.Region.Length > 0 ? new[] { h.Region } : Array.Empty<string>(), RegionHard = h.Region.Length > 0 };
        var candidates = c.Programs.Where(t => t.Id != Me && (h.Invites.Contains(t.Id) || c.EntryBlock(probe, t.Id) == null))
            .OrderByDescending(t => h.Invites.Contains(t.Id)).ThenBy(t => Math.Abs(c.InvPrestige(t.Id) - mine)).ThenBy(t => t.Id).Take(12).ToList();
        InvitePicks = candidates.Select(t =>
        {
            bool on = h.Invites.Contains(t.Id);
            bool room = on || h.Invites.Count < h.Size - 1;
            return new HostInvite(t, t.City, $"{CollegeWorld.ConferenceShortName(c.ConferenceOf[t.Id])} · prestige {c.InvPrestige(t.Id):0}", on, room, room ? "" : "Every place is spoken for",
                new RelayCommand(() => { if (on) h.Invites.Remove(t.Id); else if (h.Invites.Count < h.Size - 1) h.Invites.Add(t.Id); BuildBuilder(); }));
        }).ToList();
        InviteLine = $"{h.Invites.Count} of {h.Size - 1} places invited · they answer in 7 days";
        var p = c.Project(Me, h, season);
        BidsLine = $"{p.ExpectedBids} bid{(p.ExpectedBids == 1 ? "" : "s")} expected for {p.OpenPlaces} open place{(p.OpenPlaces == 1 ? "" : "s")}";
        BidsFill = p.OpenPlaces == 0 ? 1 : Math.Clamp(p.ExpectedBids / (double)(p.OpenPlaces * 2), 0, 1);
        MoneyLines = new[]
        {
            new HostMoney($"Gate · {p.Crowd:N0} a night of {p.Seats:N0}", CollegeWorld.Money(p.Gate), Good),
            new HostMoney("TV", CollegeWorld.Money(p.Tv), Good),
            new HostMoney(h.BuyIn > 0 ? $"Buy-ins · {p.BuyIns / h.BuyIn} paying" : "Buy-ins · none asked", CollegeWorld.Money(p.BuyIns), Good),
            new HostMoney($"Appearance fees · {h.Size - 1} visitors", "−" + CollegeWorld.Money(p.Fees), Bad),
            new HostMoney(h.City.Length > 0 ? $"Venue · {h.City}" : "Venue · your arena", "−" + CollegeWorld.Money(p.Venue), Bad),
        };
        NetLine = p.Net >= 0 ? $"+{CollegeWorld.Money(p.Net)} a season" : $"−{CollegeWorld.Money(-p.Net)} a season";
        NetFg = p.Net >= 0 ? Good : Bad;
        string? block = have == null ? c.HostBlock(Me) is { } b ? b : null : null;
        block ??= editSeason == null ? $"The field was set {CollegeWorld.FieldsSetOn(c.Season.Year + 1):MMM d}: changes open once the season is drawn" : null;
        block ??= h.Name.Trim().Length < 3 ? "Give the event a name" : null;
        block ??= CollegeWorld.Catalog.Any(e => e.Name.Equals(h.Name.Trim(), StringComparison.OrdinalIgnoreCase)) ? "That name belongs to another event" : null;
        CanSaveHost = block == null;
        SaveHostTip = block ?? "";
        SaveHostText = have == null ? "Create event" : "Save changes";
    }

    [RelayCommand]
    private void SaveHost()
    {
        var why = Session.SaveHostedEvent(_spec);
        if (why != null) { BuilderNote = why; return; }
        var h = C!.Hosted(Me)!;
        Message = $"The {h.Name} is set for {SeasonText(h.FirstSeason)}{(C.HostEditSeason(Session.Today) is { } s && s > h.FirstSeason ? $" (changes apply from {SeasonText(s)})" : "")}. Bids for it open {CollegeWorld.BidsOpen(Math.Max(h.FirstSeason, C.HostEditSeason(Session.Today) ?? h.FirstSeason)):MMM d}.";
        BuilderNote = "";
        ShowBuilder = false;
        Refresh();
    }

    /// <summary>The host answers a bid for its own event (the field table's Accept / Turn down).</summary>
    private void Answer(int id, bool accept)
    {
        Message = Session.AnswerHostedBid(id, accept) ?? "";
        if (Event != null) BuildEvent(Event);
    }
}
