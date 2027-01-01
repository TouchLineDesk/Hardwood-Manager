using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;

namespace Hardwood.Desktop;

/// <summary>
/// S1 (run 606): the released program checks itself. <c>HardwoodManager.exe --self-check &lt;empty folder&gt;</c> opens the
/// real window, starts a college career from the start screen, opens every page in the menu, plays to the first game,
/// watches some of it, plays on, leaves to the main menu (which saves), loads the career, compares it and plays a day
/// more. It presses the buttons a player presses.
/// <para>It writes <c>self-check.txt</c> and pictures into the folder and ends with exit code 0 (passed), 1 (a step
/// failed or the game crashed), 2 (the folder can't be used) or 3 (it hung). <c>tools/ci/start-check.ps1</c> runs it on
/// Windows for every PR and, in <c>release.yml</c>, on the zip before it is published.</para>
/// <para>Settings, the error log and the career are written in the folder, so it never changes a player's own. Name, logo and
/// face packs are still read from where the player keeps them (a build machine has none).</para>
/// <para>Its pictures are drawn by the game, not taken from the screen: they can't show a graphics driver's fault.
/// <c>start-check.ps1</c> takes one of the real screen, for a person to look at.</para>
/// </summary>
public static class SelfCheck
{
    public const string Switch = "--self-check", ReportName = "self-check.txt";
    public const int Passed = 0, Failed = 1, BadFolder = 2, Hung = 3;
    private const string Seed = "606";
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(8);

    private static readonly object Gate = new();
    private static readonly Stopwatch Clock = new();
    private static string _folder = "", _step = "starting";
    private static int _result = Failed, _pictures;

    /// <summary>The folder after the switch, or null for a normal start. The switch without a folder gives "".</summary>
    public static string? FolderFrom(string[] args)
    {
        int at = Array.IndexOf(args, Switch);
        return at < 0 ? null : at + 1 < args.Length ? args[at + 1] : "";
    }

    /// <summary>The folder must be empty: a career already there could be a player's, and "Continue" would load it.</summary>
    public static bool Usable(string folder)
    {
        try { return folder.Length > 0 && !(Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    internal static int Run(string folder)
    {
        if (!Usable(folder)) return BadFolder;
        try { _folder = Path.GetFullPath(folder); Directory.CreateDirectory(_folder); File.WriteAllText(Path.Combine(_folder, ReportName), ""); }
        catch (Exception) { return BadFolder; }

        // Before anything reads them: nothing of a player's own is read from or written to.
        AppSettings.FilePath = Path.Combine(_folder, "settings.json");
        Core.Diagnostics.Log.FilePath = Path.Combine(_folder, "hardwood.log");
        StartViewModel.FolderOverride = _folder;

        Clock.Start();
        Say($"Hardwood Manager {typeof(SelfCheck).Assembly.GetName().Version}, {RuntimeInformation.OSDescription}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Say($"CRASHED at \"{_step}\": {e.ExceptionObject}");
        using var watchdog = new Timer(_ =>
        {
            Say($"HUNG: still at \"{_step}\" after {Limit.TotalMinutes:0} minutes");
            Environment.Exit(Hung);
        }, null, Limit, Timeout.InfiniteTimeSpan);
        try
        {
            Program.BuildAvaloniaApp().AfterSetup(_ => Dispatcher.UIThread.Post(Start, DispatcherPriority.Background))
                .StartWithClassicDesktopLifetime(Array.Empty<string>());
        }
        catch (Exception e)
        {
            CrashReport.Write(e);   // caught here, so it never reaches the handler a player's crash does
            Say($"CRASHED at \"{_step}\": {e}");
            return Failed;
        }
        Say(_result == Passed ? "PASSED" : $"FAILED at \"{_step}\"");
        return _result;
    }

    private static async void Start()
    {
        var desktop = (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
        try
        {
            await Play((MainWindow)desktop.MainWindow!);
            Step("closing the window");
            // Closing saves too, but says nothing when that fails: so save here first, and ask.
            if (!((MainViewModel)desktop.MainWindow!.DataContext!).SaveOnLeave()) throw new CheckFailed("the career couldn't be saved on closing");
            _result = Passed;
            desktop.MainWindow!.Close();   // as a player leaves: it saves, and the program ends by itself
        }
        catch (CheckFailed e)
        {
            Say($"FAILED: {e.Message}");
            try { Picture((MainWindow)desktop.MainWindow!, "failed"); } catch (Exception x) { Say($"(no picture: {x.Message})"); }
            desktop.Shutdown(Failed);
        }
        // Anything else is a crash: it goes on up, as it would for a player, and Run writes it down.
    }

    private sealed class CheckFailed(string message) : Exception(message);

    private static async Task Play(MainWindow win)
    {
        var vm = (MainViewModel)win.DataContext!;

        Step("opening the window");
        await Until(() => win.IsVisible && Button(win, "NewCareer") != null, "the start screen", 60);
        await Settle();
        Picture(win, "start");

        Step("starting a career");
        await Press(win, "NewCareer");
        var start = (StartViewModel)vm.CurrentPage!;
        start.SeedText = Seed;
        await Press(win, "NextButton");
        await Until(() => start.ShownTeams.Count > 0, "a list of teams", 30);
        start.ShownTeams[start.ShownTeams.Count / 2].Pick!.Execute(null);
        await Press(win, "NextButton");
        await Press(win, "NextButton");
        await Press(win, "StartCareer");
        await Until(() => vm is { HasSession: true, IsBusy: false, CurrentPage: HomeViewModel }, "the new career's Home page (" + start.Status + ")", 120);
        await Settle();
        var s = vm.Session!;
        Say($"{s.HumanTeam.FullName}, {Day(s)}");
        Picture(win, "home");

        foreach (var name in vm.Nav.Where(n => n.IsVisible).Select(n => n.Name).ToList())
        {
            Step($"opening the {name} page");
            vm.Navigate("Home");
            await Settle();
            var link = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.DataContext is NavItem n && n.Name == name)
                ?? throw new CheckFailed($"the menu has no button for {name}");
            Push(link, name);
            await Settle();
            if (name != "Home" && vm.CurrentPage is HomeViewModel) throw new CheckFailed($"{name} didn't open");
            CheckShown(win, vm);
        }
        Say("every page in the menu opened");

        Step("playing to the first game");
        vm.LiveGames = true;
        await PlayUntil(win, vm, "NextGameButton", () => vm.CurrentPage is PreGameViewModel, 90);
        Picture(win, "pregame");

        Step("watching the first game");
        await Press(win, "WatchButton");
        await Until(() => vm.CurrentPage is LiveGameViewModel, "the live game", 60);
        var live = (LiveGameViewModel)vm.CurrentPage!;
        await Settle();
        if (Button(win, "TipOffButton") != null) await Press(win, "TipOffButton");
        if (!live.Running && !live.Complete) await Press(win, "PlayButton");
        int shown = live.Log.Count;
        await Until(() => live.Complete || live.Log.Count > shown, "the first possession to end", 90);
        await Task.Delay(3000);   // the court, its timers and the sound, for a few seconds as a player sees them
        CheckShown(win, vm);
        Picture(win, "live");
        if (!live.Complete) await Press(win, "SimButton");
        await Until(() => live.Complete, "the final score", 60);
        await Task.Delay(2500);   // the final board's wipe
        Picture(win, "final");
        await Press(win, Button(win, "NightContinueButton") != null ? "NightContinueButton" : "ContinueButton");
        await Until(() => !vm.InLiveGame && !vm.IsBusy, "the day to end", 60);
        if (s.MyRecord.Games != 1) throw new CheckFailed($"one game was played and the record is {Record(s)}");
        Say($"first game played, {Record(s)}");

        Step("playing three days more");
        vm.Navigate("Home");
        vm.LiveGames = false;
        var until = s.Today.AddDays(3);
        await PlayUntil(win, vm, "ContinueButton", () => s.Today >= until, 30);

        Step("saving and leaving to the main menu");
        vm.Navigate("Home");
        await Settle();
        var menu = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && ReferenceEquals(b.Command, vm.BackToStartCommand))
            ?? throw new CheckFailed("there is no Main menu button");
        Push(menu, "Main menu");
        await Until(() => Button(win, "ContinueCareer") != null, "the saved career on the start screen", 30);
        var was = (Day(s), s.HumanTeam.FullName, Record(s), s.HumanTeam.Roster.Count, s.Inbox.Count);   // after the save, which can post the day's last news
        await Settle();

        Step("loading the career");
        await Press(win, "ContinueCareer");
        await Until(() => vm is { HasSession: true, IsBusy: false, CurrentPage: HomeViewModel }, "the loaded career's Home page", 120);
        await Settle();
        var again = vm.Session!;
        if (ReferenceEquals(s, again)) throw new CheckFailed("the career wasn't read from its file");
        var now = (Day(again), again.HumanTeam.FullName, Record(again), again.HumanTeam.Roster.Count, again.Inbox.Count);
        if (was != now) throw new CheckFailed($"the loaded career differs: saved {was}, loaded {now}");
        Say($"saved and loaded: {now}");

        Step("playing on after loading");
        vm.LiveGames = false;
        var next = again.Today.AddDays(1);
        await PlayUntil(win, vm, "ContinueButton", () => again.Today >= next, 10);
        Say($"played on to {Day(again)}");
        Picture(win, "end");

        // Sound, art and the like catch their own errors and carry on. A build machine has no speakers, so these don't fail the check.
        if (File.Exists(Core.Diagnostics.Log.FilePath))
            foreach (var line in File.ReadAllLines(Core.Diagnostics.Log.FilePath).Distinct()) Say("  logged: " + line);
    }

    /// <summary>Press a forward button until <paramref name="done"/>, giving every question its safe answer.</summary>
    private static async Task PlayUntil(MainWindow win, MainViewModel vm, string button, Func<bool> done, int presses)
    {
        int still = 0;
        for (int i = 0; !done(); i++)
        {
            var s = vm.Session!;
            var day = s.Today;
            if (i >= presses || still >= 4) throw new CheckFailed($"the game stands still on {Day(s)}, on {vm.CurrentPage?.GetType().Name} (\"{vm.ContinueText}\")");
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            vm.AfterTick();
            if (vm.CurrentPage is not HomeViewModel) vm.Navigate("Home");
            await Settle();
            await Press(win, Button(win, button) != null && !s.HumanPlaysToday ? button : "ContinueButton");
            await Until(() => !vm.IsBusy, "the day to be played", 120);
            await Settle();
            still = s.Today == day ? still + 1 : 0;
        }
    }

    private static string Day(GameSession s) => s.Today.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    private static string Record(GameSession s) => $"{s.MyRecord.Wins}-{s.MyRecord.Losses}";

    private static Button? Button(MainWindow win, string name) =>
        win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);

    private static async Task Press(MainWindow win, string name)
    {
        await Until(() => Button(win, name) is { IsEffectivelyEnabled: true }, $"the button {name}", 30);
        Push(Button(win, name)!, name);
        await Settle();
    }

    private static void Push(Button b, string name)
    {
        if (!b.IsEffectivelyEnabled) throw new CheckFailed($"the button {name} is greyed out");
        ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(b)).Invoke();
    }

    /// <summary>The page on screen has its own view, with words on it.</summary>
    private static void CheckShown(MainWindow win, MainViewModel vm)
    {
        var page = vm.CurrentPage;
        var view = win.GetVisualDescendants().OfType<UserControl>().FirstOrDefault(c => ReferenceEquals(c.DataContext, page) && c.IsEffectivelyVisible && c.Bounds is { Width: > 0, Height: > 0 })
            ?? throw new CheckFailed($"{page?.GetType().Name} has nothing on screen");
        if (!view.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)))
            throw new CheckFailed($"{view.GetType().Name} is empty");
    }

    private static async Task Until(Func<bool> ready, string what, int seconds)
    {
        var wait = Stopwatch.StartNew();
        while (!ready())
        {
            if (wait.Elapsed.TotalSeconds > seconds) throw new CheckFailed($"waited {seconds} s for {what}");
            await Task.Delay(30);
        }
    }

    /// <summary>Time for the page to be laid out and drawn.</summary>
    private static async Task Settle()
    {
        await Task.Delay(120);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    /// <summary>Keep a picture of the window, and check that something is drawn on it.</summary>
    private static void Picture(MainWindow win, string name)
    {
        var size = new PixelSize((int)win.ClientSize.Width, (int)win.ClientSize.Height);
        using var bmp = new RenderTargetBitmap(size);
        bmp.Render(win);
        bmp.Save(Path.Combine(_folder, $"{++_pictures:00}-{name}.png"));
        var px = new int[size.Width * size.Height];
        var pin = GCHandle.Alloc(px, GCHandleType.Pinned);
        try { bmp.CopyPixels(new PixelRect(size), pin.AddrOfPinnedObject(), px.Length * 4, size.Width * 4); }
        finally { pin.Free(); }
        if (name != "failed" && px.Distinct().Take(100).Count() < 100) throw new CheckFailed($"the window is blank ({name})");
    }

    private static void Step(string step) { _step = step; Say(step); }

    private static void Say(string line)
    {
        lock (Gate)
            try { File.AppendAllText(Path.Combine(_folder, ReportName), $"{Clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture),6} s  {line}{Environment.NewLine}"); }
            catch (IOException) { }
    }
}
