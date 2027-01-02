using Hardwood.Core.College;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Roadmap 1: no clipped, trimmed or cut-off text on the key pages at 1280 and 1480 px, with and without the
/// assistant panel, and at the biggest text sizes (120-130%). Set HW_LAYOUT_REPORT to a file path to write every problem found.
/// </summary>
[Collection(SharedUiState.Name)]
public class LayoutCheckTests
{
    /// <summary>The pages the check covers: every sidebar page, plus a player, another team, and a box score.</summary>
    /// <summary>Item M (#281): your club mid-project, with a new arena, a renewal and an upgrade proposed.</summary>
    /// <summary>Run 61 (#651): three step-up openings for a coach in work, one applied for and one offered (the longest names).</summary>
    internal static void CareerDemo(Hardwood.Core.Season.GameSession s)
    {
        if (!s.Employed) return;
        var ups = s.League.Teams.Where(s.IsStepUp).OrderByDescending(t => t.FullName.Length).Take(3).ToList();
        foreach (var t in ups) s.CoachLeaves(t, "fired");
        var mine = s.Job.Vacancies.Where(x => x.WhileEmployed && x.Status == "open").ToList();
        if (mine.Count > 0) s.Apply(mine[0].TeamId);
        if (mine.Count > 1) { mine[1].Status = "offered"; mine[1].Approach = true; mine[1].DecideOn = s.Today.AddDays(7); }
    }

    internal static void FacilityDemo(Hardwood.Core.Season.GameSession s)
    {
        var f = s.MyFacilities; var t = s.HumanTeam; long lr = s.MyLeagueRevenue;
        t.Money.Balance = Math.Max(t.Money.Balance, 900_000_000);
        f.Medical.Age = Hardwood.Core.Season.Franchise.Info(Hardwood.Core.Model.FacilityKind.Medical).Lifespan;
        f.Analytics.Age = Hardwood.Core.Season.Franchise.Info(Hardwood.Core.Model.FacilityKind.Analytics).Lifespan - 2;
        f.Building.Clear();
        f.Building.Add(new Hardwood.Core.Model.FacilityProject { Kind = Hardwood.Core.Model.FacilityKind.Practice, ToLevel = Math.Min(5, f.Practice.Level + 1), Cost = 78_400_000, SeasonsLeft = 1 });
        f.Proposals = new()
        {
            new() { Kind = Hardwood.Core.Model.FacilityKind.NewArena, ToLevel = 5, Cost = Hardwood.Core.Season.Franchise.CostTo(Hardwood.Core.Model.FacilityKind.NewArena, 5, lr), SeasonsLeft = 3, Instalments = 3, Capacity = 19_800 },
            new() { Kind = Hardwood.Core.Model.FacilityKind.Analytics, ToLevel = Math.Min(5, f.Analytics.Level + 1), Cost = Hardwood.Core.Season.Franchise.CostTo(Hardwood.Core.Model.FacilityKind.Analytics, 4, lr), SeasonsLeft = 1 },
            new() { Kind = Hardwood.Core.Model.FacilityKind.Medical, ToLevel = f.Medical.Level, Cost = 26_500_000, SeasonsLeft = 1, Renewal = true },
        };
    }

    private static IEnumerable<(string name, Action<MainViewModel> open)> Pages(MainViewModel vm, LiveGameViewModel? live = null, StudioShowViewModel? studio = null)
    {
        if (studio != null) yield return ("Studio show", v => { v.CurrentPage = studio; });
        if (live != null) yield return ("Live game", v => { v.CurrentPage = live; live.PixelView = false; live.Sheet = -1; live.Refresh(); live.ShowBreakCard(final: false); });
        // Run 355: one right panel (four tabs), and sheets over the court.
        if (live != null) yield return ("Live stats", v => { v.CurrentPage = live; live.HideBreakCommand.Execute(null); live.Sheet = -1; live.Open("stats"); live.Refresh(); });
        if (live != null) yield return ("Live subs", v => { v.CurrentPage = live; live.Open("subs"); live.PickersOpen = true; live.Refresh(); });
        if (live != null) yield return ("Live plays", v => { v.CurrentPage = live; live.Open("plays"); live.Refresh(); });
        if (live != null) yield return ("Live box", v => { v.CurrentPage = live; live.Sheet = LiveGameViewModel.BoxSheet; live.Refresh(); });
        if (live != null) yield return ("Live tactics", v => { v.CurrentPage = live; live.Sheet = -1; live.Open("calls"); live.Refresh(); });
        if (live != null) yield return ("Live flow", v => { v.CurrentPage = live; live.Sheet = LiveGameViewModel.FlowSheet; live.Refresh(); });
        // Run 542: the match screen's views, with every panel open and with none, and its two new tabs.
        if (live != null) yield return ("Live coach", v => { v.CurrentPage = live; live.Sheet = -1; live.SetView("coach"); live.Open("matchups"); live.Refresh(); });
        if (live != null) yield return ("Live theirs", v => { v.CurrentPage = live; live.Open("theirs"); live.Refresh(); });
        if (live != null) yield return ("Live shouts", v => { v.CurrentPage = live; live.Fold("panel"); live.Refresh(); });
        if (live != null) yield return ("Live broadcast", v => { v.CurrentPage = live; live.SetView("tv"); live.Refresh(); });
        if (live != null) yield return ("Live full court", v => { v.CurrentPage = live; live.SetView("court"); live.Refresh(); });
        if (live != null) yield return ("Live pixel", v => { v.CurrentPage = live; if (live.BoardUp) live.StepOneCommand.Execute(null); live.HideBreakCommand.Execute(null); live.Sheet = -1; live.PixelView = true; live.SetView("court"); live.Refresh(); });   // visual run V1 (the first live page puts the discs back)
        foreach (var nav in vm.Nav.ToList())
            // The page keeps its view between visits (run 72): each size checks the tiles here and the table below.
            yield return (nav.Name, v =>
            {
                v.Navigate(nav.Name);
                if (v.CurrentPage is ScheduleViewModel sc) sc.GameView = "Cards";
                if (v.CurrentPage is RotationViewModel rv) rv.View = "Cards";
                if (v.CurrentPage is SquadViewModel sq) sq.View = "Cards";
                if (v.CurrentPage is AwardsViewModel aw) aw.View = "Cards";
            });
        yield return ("Player", v =>
        {
            v.Navigate("Roster");
            var roster = (RosterViewModel)v.CurrentPage!;
            roster.Open(roster.Rows[0]);
        });
        yield return ("Team page", v => v.ShowTeam(v.Session!.League.Teams.First(t => t != v.Session.HumanTeam)));
        // Run 70 (review #13 rank 8): the team page opens on collector cards; its table is checked here.
        yield return ("Team page table", v =>
        {
            v.ShowTeam(v.Session!.League.Teams.OrderByDescending(t => t.FullName.Length).First(t => t != v.Session.HumanTeam));
            ((TeamViewModel)v.CurrentPage!).SelectedTab = 1;
            ((TeamViewModel)v.CurrentPage!).RosterView = "Full table";
        });
        // O1 (run 328): the Overview opens first; the roster cards one tab along; the Overview of a club abroad and of a
        // lower-tier US club (the longest names, for the widest text).
        yield return ("Team roster cards", v =>
        {
            v.ShowTeam(v.Session!.League.Teams.First(t => t != v.Session.HumanTeam));
            ((TeamViewModel)v.CurrentPage!).SelectedTab = 1;
            ((TeamViewModel)v.CurrentPage!).RosterView = "Cards";
        });
        // Run 362 (queue item 11): the roster as drawn, the rafters and the club's identity, on the longest-named club.
        yield return ("Team roster as drawn", v =>
        {
            v.ShowTeam(v.Session!.League.Teams.OrderByDescending(t => t.FullName.Length).First(t => t != v.Session.HumanTeam));
            ((TeamViewModel)v.CurrentPage!).SelectedTab = 1;
        });
        yield return ("Team legacy", v =>
        {
            v.ShowTeam(v.Session!.HumanTeam);
            ((TeamViewModel)v.CurrentPage!).SelectedTab = 2;
        });
        yield return ("Team club identity", v =>
        {
            v.ShowTeam(v.Session!.League.Teams.OrderByDescending(t => t.FullName.Length).First(t => t != v.Session.HumanTeam));
            ((TeamViewModel)v.CurrentPage!).SelectedTab = 3;
        });
        yield return ("Team overview abroad", v =>
        {
            var w = v.Session!.World;
            v.ShowTeam(w.Competitions.Where(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && !Hardwood.Core.World.UsaPyramid.IsPyramid(c.Key))
                .SelectMany(c => c.Clubs).OrderByDescending(t => t.FullName.Length).First());
        });
        yield return ("Team overview lower tier", v =>
        {
            var w = v.Session!.World;
            v.ShowTeam(w.Competitions.Where(c => Hardwood.Core.World.UsaPyramid.IsPyramid(c.Key))
                .SelectMany(c => c.Clubs).OrderByDescending(t => t.FullName.Length).First());
        });
        // Run 72 (review #13 rank 9): Schedule & Results opens on scoreboard tiles; its table is checked here.
        yield return ("Schedule table", v =>
        {
            v.Navigate("Schedule & Results");
            ((ScheduleViewModel)v.CurrentPage!).GameView = "Full table";
        });
        // Run 73 (review #13 rank 10): Rotation opens on the depth chart; its table is checked here.
        yield return ("Rotation table", v =>
        {
            v.Navigate("Rotation");
            ((RotationViewModel)v.CurrentPage!).View = "Full table";
        });
        // Run 74 (review #13 rank 11): Squad opens on mood cards; its table is checked here.
        yield return ("Squad table", v =>
        {
            v.Navigate("Squad");
            ((SquadViewModel)v.CurrentPage!).View = "Full table";
        });
        yield return ("Records book", v => v.Navigate("History"));
        // I2 (run 209): the International page with a World Cup played (the longest page; it scrolls).
        yield return ("International World Cup", v =>
        {
            var s = v.Session!;
            var h = s.World.International;
            if (h.Windows.Count == 0) // I3 (run 210): a window played, so the qualifying panel and the ranking's points show
                foreach (var w in Hardwood.Core.International.FibaCalendar.InYear(2026).Where(e => e.Kind == Hardwood.Core.International.FibaEventKind.Window && e.Start.Month == 11))
                    Hardwood.Core.International.Qualifying.Play(h, w, Hardwood.Core.International.NationalTeams.Build(Hardwood.Core.International.WorldCup.Entries(s, w.Start), w.Start), s.Seed);
            if (h.WorldCups.Count == 0 && Hardwood.Core.International.WorldCup.Play(s, 2027) is { } cup) h.WorldCups.Add(cup);
            // I4 (run 211): the Olympics and the continental championships, so the cup panel and the medals panel show.
            if (h.Olympics.Count == 0 && Hardwood.Core.International.Olympics.Play(s, 2028) is { } oly)
            {
                h.OlympicQualifiers.AddRange(oly.Qualifiers);
                h.Olympics.Add(oly.Olympics);
            }
            if (h.Continentals.Count == 0) h.Continentals.AddRange(Hardwood.Core.International.Continentals.Play(s, 2029));
            v.Navigate("International");
        });
        // I6a (run 214): the national-team job: two offers on the page, then a nation coached with its pool to pick from.
        yield return ("International offers", v =>
        {
            var s = v.Session!;
            var job = s.NationalJobState;
            if (job.Code == null)
                job.Offers = Hardwood.Core.International.NationalJob.OffersFor(Hardwood.Core.International.NationalTeams.Ranked(s), s.Coach.Reputation, s.Seed, s.Today);
            v.Navigate("International");
        });
        yield return ("International job", v =>
        {
            var s = v.Session!;
            var job = s.NationalJobState;
            if (job.Code == null)
            {
                if (job.Offers.Count == 0)
                    job.Offers = Hardwood.Core.International.NationalJob.OffersFor(Hardwood.Core.International.NationalTeams.Ranked(s), s.Coach.Reputation, s.Seed, s.Today);
                s.AcceptNationalOffer(job.Offers[0].Code);
                if (job.Picks.Count > 0) s.ToggleNationalPick(job.Picks[^1]); // eleven picked, so the fill note shows
            }
            v.Navigate("International");
        });
        yield return ("Recruiting", v =>
        {
            v.Navigate("College");
            var college = (CollegeViewModel)v.CurrentPage!;
            college.Tab = 4;
            college.SelectedRecruit = college.Recruits.FirstOrDefault();
        });
        // People part 2: a locker-room moment open in the inbox, with its answers and their hints.
        yield return ("Locker room", v =>
        {
            var s = v.Session!;
            if (!s.OpenDecisions.Any())
            {
                s.Post("Locker room: Example clash", "Two senior players had words at practice and it carried into the film session.", "Squad");
                s.Media.Decisions.Add(new Hardwood.Core.People.PendingDecision
                {
                    Id = s.Media.NextId++, Kind = "locker", Topic = "feud", TeamId = s.HumanTeam.Id, Created = s.Today, Expires = s.Today.AddDays(7),
                    Title = "Locker room: Example clash", Text = "Two senior players had words at practice.", MessageId = s.Inbox[0].Id,
                    Options = new()
                    {
                        new() { Label = "Sit them down together", Hint = "Both calm down; spirit up for three weeks (more with good man-management)" },
                        new() { Label = "Back the veteran", Hint = "The veteran is pleased, the younger man is not" },
                        new() { Label = "Let them sort it out", Hint = "Spirit dips for three weeks" },
                    },
                });
            }
            v.Navigate("Inbox");
            var inbox = (InboxViewModel)v.CurrentPage!;
            inbox.Filter = inbox.Filters[0];
            inbox.Selected = inbox.Items.First(i => i.HasDecision);
        });
        // The inbox clean-up (#243): the delete buttons armed, both settings and the longest note on screen.
        yield return ("Inbox clean-up", v =>
        {
            v.Navigate("Inbox");
            var inbox = (InboxViewModel)v.CurrentPage!;
            inbox.Filter = inbox.Filters[^1];
            inbox.DeleteShownCommand.Execute(null);
            inbox.AutoClear = inbox.AutoClearOptions[^1];
        });
        // Money buys things (item M, #281): facilities with a project under way and the longest proposals.
        yield return ("Facilities", v =>
        {
            FacilityDemo(v.Session!);
            v.Navigate("Board");
        });
        // Visual run V14: the club's block with a proposal's card open, and the block of the club with the longest name.
        yield return ("The block", v => { FacilityDemo(v.Session!); v.Navigate(MainViewModel.BlockPage); var page = (BlockViewModel)v.CurrentPage!; page.Picked = null; page.Picked = Enum.GetValues<Hardwood.Desktop.Controls.BlockSpot>().Cast<Hardwood.Desktop.Controls.BlockSpot?>().FirstOrDefault(p => { page.Picked = p; return page.Offers.Count > 0; }) ?? Hardwood.Desktop.Controls.BlockSpot.Arena; });
        yield return ("Block visit", v => { v.ShowBlock(v.Session!.World.Clubs.Where(v.Session!.HasBlock).MaxBy(t => t.FullName.Length)!); ((BlockViewModel)v.CurrentPage!).Picked = Hardwood.Desktop.Controls.BlockSpot.Medical; });
        // The career path (run 61, #651): bigger jobs open while in work, one applied for, one offer, and Resign's confirm.
        yield return ("Career jobs", v =>
        {
            CareerDemo(v.Session!);
            v.Navigate("Board");
            // Run 81: only ever the first press (the question). The page is kept between window sizes, so a second press
            // used to resign, and every page after this one was checked for a coach out of work from the second size on.
            var board = (BoardViewModel)v.CurrentPage!;
            if (!board.ConfirmingResign) board.ResignCommand.Execute(null);
        });
        // College recruiting (decision #162): prospects, the recruiting classes and the class rankings.
        yield return ("College prospects", v => { v.Navigate("College"); ((CollegeViewModel)v.CurrentPage!).Tab = 3; });
        yield return ("College high school", v => { v.Navigate("College"); ((CollegeViewModel)v.CurrentPage!).Tab = 5; });
        yield return ("College classes", v => { v.Navigate("College"); ((CollegeViewModel)v.CurrentPage!).Tab = 6; });
        yield return ("Box score", v =>
        {
            v.Navigate("Schedule & Results");
            var sched = (ScheduleViewModel)v.CurrentPage!;
            sched.OpenBox(sched.Games.First(g => g.Played));
        });
        // Run 364: the finder as it opens, with every kind of condition and the longest names, his contract talks, and Release.
        yield return ("Find players", v => { v.Navigate("Transactions"); ((TransactionsViewModel)v.CurrentPage!).Tab = TransactionsViewModel.FindTab; });
        yield return ("Find players, every condition", v =>
        {
            v.Navigate("Transactions");
            var tx = (TransactionsViewModel)v.CurrentPage!;
            tx.Tab = TransactionsViewModel.FindTab; tx.ClearAllCommand.Execute(null);
            foreach (var f in FinderCondition.AllFields) { var c = tx.AddCondition(f); if (c.IsNumber) { c.Op = FinderCondition.Between; c.A = 0; c.B = 300; } if (c.IsChoice) c.On = false; }
            tx.PickTarget(tx.Rows.OrderByDescending(r => r.Name.Length + (r.Club?.FullName.Length ?? 0)).First());
        });
        yield return ("Release", v => { v.Navigate("Transactions"); var tx = (TransactionsViewModel)v.CurrentPage!; tx.ClearAllCommand.Execute(null); tx.Tab = TransactionsViewModel.ReleaseTab; tx.Waive(tx.Ours.First()); });
        // Run 612: the longest name open to offers (the window is shut here, so the card says when bids come), and another picked.
        yield return ("Open to offers", v =>
        {
            var men = v.Session!.HumanTeam.Roster.Where(p => v.Session.CannotOffer(p) == null).OrderByDescending(p => p.Name.Length).ToList();
            v.Session.OfferForSale(men[0]);
            v.Navigate("Transactions");
            ((TransactionsViewModel)v.CurrentPage!).OpenSale(men[1]);
        });
        // Run 614: a bid as a full-page choice, the side that sells picked, from the club with the longest name for the man with the longest.
        yield return ("Inbox choice", v =>
        {
            var s = v.Session!;
            var p = s.HumanTeam.Roster.OrderByDescending(x => x.LastName.Length).ThenBy(x => x.Id).First(); var club = s.League.Teams.Where(t => t != s.HumanTeam).OrderByDescending(t => t.Name.Length).First();
            var bid = new Hardwood.Core.Season.IncomingBid { PlayerId = p.Id, FromTeamId = club.Id, Fee = 123_450_000, Expires = s.Today.AddDays(5), WantsToGo = true };
            s.IncomingBids.Add(bid);
            v.OpenChoice();
            ((InboxViewModel)v.CurrentPage!).Story!.Side = ChoiceStory.Go;
            s.IncomingBids.Remove(bid);   // only for the picture: the other pages are checked without it
        });
        // Run 66 (review #13 rank 5): staff cards with a vacant role and "Fills a vacancy" chips; the longest name picked.
        yield return ("Staff cards", v =>
        {
            var t = v.Session!.HumanTeam;
            if (t.Staff.FirstOrDefault(x => x.Role == Hardwood.Core.Model.StaffRole.StrengthCoach) is { } sc) v.Session.FireStaff(sc);
            v.Navigate("Staff & Training");
            var st = (StaffViewModel)v.CurrentPage!;
            st.FindFor(Hardwood.Core.Model.StaffRole.StrengthCoach);
            if (st.Market.Count > 0) st.PickMarket(st.Market.OrderByDescending(r => r.Name.Length).First());
        });
        // Run 286 (Danny's `-staff-training`, S1): the Overview's department panels with an empty post, Your staff's job and
        // impact lines, and Responsibilities.
        yield return ("Staff overview", v =>
        {
            var t = v.Session!.HumanTeam;
            if (t.Staff.FirstOrDefault(x => x.Role == Hardwood.Core.Model.StaffRole.Physio) is { } ph) v.Session.FireStaff(ph);
            v.Navigate("Staff & Training");
            ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.OverviewTab;
        });
        yield return ("Staff yours", v => { v.Navigate("Staff & Training"); var st = (StaffViewModel)v.CurrentPage!; st.Tab = StaffViewModel.OverviewTab; st.PickOurs(st.Ours[0]); });
        // Run 613: the Injury balance, previewing the hardest week, and a player's injury risk.
        yield return ("Staff balance", v => { v.Navigate("Staff & Training"); var st = (StaffViewModel)v.CurrentPage!; st.Tab = StaffViewModel.BalanceTab; st.BalanceLoad = 100; });
        yield return ("Player risk", v => { v.ShowPlayer(v.Session!.HumanTeam.Roster.OrderByDescending(p => p.Name.Length).First()); ((PlayerViewModel)v.CurrentPage!).Tab = PlayerViewModel.RiskTab; });
        yield return ("Staff duties", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.DutiesTab; });
        yield return ("Staff training", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.TrainingTab; ((StaffViewModel)v.CurrentPage!).TrainingSub = StaffViewModel.WeekView; });
        yield return ("Staff focus", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.TrainingTab; ((StaffViewModel)v.CurrentPage!).TrainingSub = StaffViewModel.FocusView; });
        // Danny, #447 / D54: the My bids list, one row in every status, with the longest names and reactions.
        yield return ("My bids", v =>
        {
            SeedBids(v.Session!);
            v.Navigate("Transactions");
            ((TransactionsViewModel)v.CurrentPage!).Tab = 1;
        });
        // Danny, #470: a drawn bracket, with the longest club names in the boxes (built here; the gate's season is young).
        yield return ("Leagues bracket", v =>
        {
            v.Navigate("Leagues");
            var lp = (WorldViewModel)v.CurrentPage!;
            lp.Tab = 4;
            var teams = v.Session!.League.Teams.OrderByDescending(t => t.Name.Length).Take(16).ToList();
            var first = Enumerable.Range(0, 8).Select(i => new Hardwood.Core.Season.BookSeries("East First Round", teams[2 * i], teams[2 * i + 1], 4, i % 4, teams[2 * i], false)).ToList();
            var second = Enumerable.Range(0, 2).Select(i => new Hardwood.Core.Season.BookSeries("East Semifinals", teams[4 * i], teams[4 * i + 2], 2, 3, null, false)).ToList();
            lp.MainBracket = Hardwood.Core.Season.LeagueBook.Columns(first.Concat(second));
            lp.ThirdBracket = Hardwood.Core.Season.LeagueBook.Columns(first.Take(4).Select(x => x with { Round = "Third-place quarter-finals", ThirdPlace = true }));
        });
        // Run 64: Leagues → Stats as leader cards (League Leaders' cards are checked with the nav pages).
        yield return ("Leagues stat cards", v =>
        {
            v.Navigate("Leagues");
            ((WorldViewModel)v.CurrentPage!).Tab = 2;
        });
        // Run 363: the drawn table opens by division; the league view has the longest chips. Then the leaders' totals and top 40.
        yield return ("Standings by league", v => { v.Navigate("Standings"); ((StandingsViewModel)v.CurrentPage!).ShowView(StandingsViewModel.ByLeague); });
        yield return ("Leaders totals", v => { v.Navigate("League Leaders"); var l = (LeadersViewModel)v.CurrentPage!; l.View = "Cards"; l.Totals = true; });
        yield return ("Leaders table", v => { v.Navigate("League Leaders"); ((LeadersViewModel)v.CurrentPage!).ShowFull("Points"); });
        // Review #13: the vote tables cut "Giannis Antetokounmpo" and the stat lines at 1480 px. The longest real names.
        yield return ("Awards", v =>
        {
            v.Navigate("Awards");
            var a = (AwardsViewModel)v.CurrentPage!;
            foreach (var list in new[] { a.Mvp, a.Dpoy, a.Roy, a.SixthMan })
            {
                list.Clear();
                foreach (var (name, i) in new[] { "Shai Gilgeous-Alexander", "Giannis Antetokounmpo", "Nickeil Alexander-Walker" }.Select((n, i) => (n, i)))
                    list.Add(new VoteRow { Rank = i + 1, Name = name, Team = "OKC", Share = "21%", ShareValue = 0.21, StatLine = "29.8 pts, 14.4 reb, 10.6 ast, 68 wins" });
            }
            a.BuildCards();   // run 75: the winner cards and ladders with the longest names
            a.NightRevealAllCommand.Execute(null);   // run 511: the winner named, so the cards under the board show
        });
        // Run 511: the awards-night board's finalists with the longest real names (when the fixture has a finished season).
        yield return ("Awards night", v =>
        {
            v.Navigate("Awards");
            var a = (AwardsViewModel)v.CurrentPage!;
            a.View = "Cards";
            a.Mvp.Clear();
            foreach (var (name, i) in new[] { "Shai Gilgeous-Alexander", "Giannis Antetokounmpo", "Nickeil Alexander-Walker" }.Select((n, i) => (n, i)))
                a.Mvp.Add(new VoteRow { Rank = i + 1, Name = name, Team = "OKC", Share = "21%", ShareValue = 0.21, StatLine = "29.8 pts, 14.4 reb, 10.6 ast, 68 wins" });
            a.BuildCards();
            a.NightNextCommand.Execute(null);
        });
        // Run 534: the season preview is down 45 days in, so this is its empty page; Run534SeasonPreviewTests scans the board on a career's first day.
        yield return ("Season preview", v => v.Navigate(MainViewModel.SeasonPreviewPage));
        // Run 533: the All-Star starters' board, all ten out, with the longest real names among them.
        yield return ("All-Star starters", v =>
        {
            Run533AllStarTests.Seed(v.Session!);
            v.Navigate(MainViewModel.AllStarPage);
            ((AwardsViewModel)v.CurrentPage!).StarAllCommand.Execute(null);
        });
        // Run 75 (review #13 rank 12): Awards opens on cards; its vote tables are checked here.
        yield return ("Awards table", v =>
        {
            v.Navigate("Awards");
            ((AwardsViewModel)v.CurrentPage!).View = "Full table";
        });
    }

    /// <summary>One bid in each status for the layout check and screenshots, on the market's longest-named players.</summary>
    public static void SeedBids(Hardwood.Core.Season.GameSession s)
    {
        if (s.MyBids.Count > 0) return;
        var picks = s.Market().OrderByDescending(x => x.player.Name.Length + x.club.FullName.Length).Take(6).ToList();
        var statuses = new[] { Hardwood.Core.Season.MyBidStatus.FeeAgreed, Hardwood.Core.Season.MyBidStatus.Countered, Hardwood.Core.Season.MyBidStatus.Rejected,
            Hardwood.Core.Season.MyBidStatus.Rejected, Hardwood.Core.Season.MyBidStatus.Signed, Hardwood.Core.Season.MyBidStatus.FellThrough };
        var reactions = new[] { "They'd take it", "Close: they want a little more", "No sale without a premium", "Nowhere near: they're insulted", "Release clause: can't refuse", "They'd take it" };
        for (int i = 0; i < picks.Count; i++)
            s.MyBids.Add(new Hardwood.Core.Season.MyBid
            {
                PlayerId = picks[i].player.Id, Player = picks[i].player.Name, ClubId = picks[i].club.Id, Club = picks[i].club.FullName,
                Window = s.MyBids.Count > 0 ? s.MyBids[0].Window : "Summer 2026", Fee = 12_340_000 + i * 1_110_000, Bids = i == 1 ? 2 : 1, Status = statuses[i],
                Counter = 14_750_000, Reaction = reactions[i], Answered = s.Today, Wage = 9_870_000, Years = 4,
                Note = i == 5 ? "The window shut before he agreed terms." : "",
            });
    }

    /// <summary>Tables size their columns over several layout passes; let them finish before looking.</summary>
    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    [AvaloniaFact]
    public void Key_pages_show_all_their_text()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-layout-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current;
        var oldPath = AppSettings.FilePath;
        // Toggling the assistant saves settings; keep that away from the real settings file.
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var gate = new List<string>();
        var lines = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            // Review #11 (run 33): the start page itself, the first screen a new player sees (the real world's NBA list).
            foreach (var (width, guide, scale) in new[] { (1480, true, 1.0), (1480, false, 1.0), (1280, true, 1.0), (1280, false, 1.0), (1480, true, 1.3), (1280, true, 1.2), (1280, true, 1.3) })
            {
                window.Width = width;
                window.ApplyScale(scale);
                vm.Guide.On = guide;
                Settle(window);
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } startShots)
                {
                    Directory.CreateDirectory(startShots);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(startShots, $"{width}-{(guide ? "a" : "n")}-{scale * 100:0}-start.png"));
                }
                foreach (var p in LayoutCheck.Scan(window))
                {
                    string line = $"{width}px {(guide ? "assistant" : "no-assist")} {scale:P0} | {"Start",-20} | {p}";
                    lines.Add(line);
                    gate.Add(line);
                }
            }
            window.Width = 1480;
            window.ApplyScale(1.0);
            start.NewGame();
            var session = vm.Session!;
            for (int i = 0; i < 45; i++) session.AdvanceDay();
            vm.AfterTick();
            // A live game two quarters in (match day, roadmap 2), played on the side so the season isn't touched.
            var game = new Hardwood.Core.Engine.GameSimulator().StartLive(session.HumanTeam, session.League.Teams.First(t => t != session.HumanTeam),
                session.League.Rules, 77, session.Today);
            for (int i = 0; i < 115; i++) game.Step();
            var live = new LiveGameViewModel(vm, game, new());
            // Danny's pre-game studio show (#446) for the same side game.
            var studio = new StudioShowViewModel(vm, game, new());

            var sizes = new List<(int width, bool guide, double scale, bool gated)>
            {
                (1480, true, 1.0, true), (1480, false, 1.0, true), (1280, true, 1.0, true), (1280, false, 1.0, true),
            };
            // The biggest text sizes (roadmap 1): 130% at 1480 px is a 1138 px window, 120% at 1280 px a 1067 px one.
            sizes.Add((1480, true, 1.3, true));
            sizes.Add((1280, true, 1.2, true));
            sizes.Add((1280, true, 1.3, true));
            if (report != null) sizes.Add((1280, false, 1.3, false));
            foreach (var (width, guide, scale, gated) in sizes)
            {
                window.Width = width;
                window.ApplyScale(scale);
                vm.Guide.On = guide;
                foreach (var (name, open) in Pages(vm, live, studio))
                {
                    // HW_LAYOUT_ONLY=Tactics,Squad checks just those pages (a quick local run; CI checks them all).
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_ONLY") is { Length: > 0 } only && !only.Split(',').Contains(name)) continue;
                    vm.InLiveGame = name.StartsWith("Live ");   // run 355: as in play, the sidebar and the assistant fold for a live game
                    open(vm);
                    try { Settle(window); }
                    catch (InvalidOperationException e) { throw new InvalidOperationException($"{name} at {width}px {(guide ? "with" : "without")} the assistant, {scale:P0}: {e.Message}", e); }
                    // Pages behind a tab: History's records book (roadmap 4).
                    if (name is "Records book")
                    {
                        ((HistoryViewModel)((MainViewModel)window.DataContext!).CurrentPage!).Tab = 1;
                        Settle(window);
                    }
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"{width}-{(guide ? "a" : "n")}-{scale * 100:0}-{name.Replace(" & ", "-").Replace(' ', '-').ToLower()}.png"));
                    }
                    if (window.TopBarOverlap() is > 1 and var overlap)
                    {
                        string line = $"{width}px {(guide ? "assistant" : "no-assist")} {scale:P0} | {name,-20} | top bar overlaps itself by {overlap:0}px";
                        lines.Add(line);
                        if (gated) gate.Add(line);
                    }
                    foreach (var p in LayoutCheck.Scan(window))
                    {
                        string line = $"{width}px {(guide ? "assistant" : "no-assist")} {scale:P0} | {name,-20} | {p}";
                        lines.Add(line);
                        if (gated) gate.Add(line);
                    }
                }
            }
            window.ApplyScale(1.0);
        }
        finally
        {
            // Close the window and let its last render finish here, not in the next test's session.
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath;
            AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
            if (report != null) File.WriteAllLines(report, lines);
        }
        Assert.True(gate.Count == 0, $"{gate.Count} pieces of text are cut off:\n" + string.Join("\n", gate.Take(60)));
    }

    [AvaloniaFact]
    public void A_college_career_shows_all_its_text()
    {
        // College sim C2 (#168): a program's pages in January (conference play under way), at 1280 and 1480 px, with and
        // without the assistant, and at 130%.
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-college-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.PlayLeague = StartViewModel.CollegeChoice;
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"start | {p}");
            start.SelectedTeam = start.Teams[1];
            start.AssistantRuns = true;   // run 582: as a new career ships; the gate above keeps the coach's own bench
            start.NewGame();
            var session = vm.Session!;
            Assert.True(session.InCollege);
            while (session.Today < new DateOnly(2027, 1, 20)) session.AdvanceDay();
            vm.AfterTick();
            // Pro-only pages are hidden for a college coach.
            Assert.False(vm.Nav.First(n => n.Name == "Transactions").IsVisible);
            Assert.False(vm.Nav.First(n => n.Name == "Offseason").IsVisible);
            var pages = new (string name, Action<MainViewModel> open)[]
            {
                ("Home", v => v.Navigate("Home")), ("Roster", v => v.Navigate("Roster")), ("Board", v => v.Navigate("Board")),
                ("Program", v => v.Navigate("Program")), ("Campus", v => { v.Navigate("Campus"); ((CampusViewModel)v.CurrentPage!).Picked = Hardwood.Desktop.Controls.CampusSpot.Arena; }),   // visual run V12
                // Visual run V13: a past season on the campus timeline, and the campus of the program with the longest name.
                ("Campus past", v => { var undo = VisualRun13Tests.Fill(v.Session!); v.Navigate("Campus"); undo(); ((CampusViewModel)v.CurrentPage!).FrameAt = 7; }),
                ("Campus visit", v => { v.ShowCampus(v.Session!.World.College!.Programs.MaxBy(t => t.FullName.Length)!); ((CampusViewModel)v.CurrentPage!).Picked = Hardwood.Desktop.Controls.CampusSpot.Arena; }),
                // Visual run V15: the choices, with the longest name an arena can be given; and Main Street's card.
                ("Campus custom", v => { v.Navigate("Campus"); var page = (CampusViewModel)v.CurrentPage!; page.Customizing = page.Naming = true; page.ArenaDraft = "WWWWWWWW MMMMMMMM WWWWWWW WWWW"; page.NameArenaCommand.Execute(null); }),
                // Visual run V16: the look's own choices; the names, with the longest there can be; the two cards with members.
                ("Campus look", v => { v.Navigate("Campus"); var page = (CampusViewModel)v.CurrentPage!; page.Customizing = true; page.Naming = false; }),
                ("Campus names", v => { VisualRun16Tests.Remember(v.Session!); v.Navigate("Campus"); var page = (CampusViewModel)v.CurrentPage!; page.Refresh(); page.Customizing = page.Naming = true; page.CourtFor = page.GymFor = "Marcus Whitfield-Oyelaran"; page.SectionDraft = "WWWWWWWW MMMMMMMM WWWWWWW"; page.NameSectionCommand.Execute(null); page.Traditions[3].Go.Execute(null); }),
                ("Campus hall", v => { v.Navigate("Campus"); ((CampusViewModel)v.CurrentPage!).Picked = Hardwood.Desktop.Controls.CampusSpot.Hall; }), ("Campus walk", v => { v.Navigate("Campus"); ((CampusViewModel)v.CurrentPage!).Picked = Hardwood.Desktop.Controls.CampusSpot.Walk; }),
                ("Campus street", v => { v.Navigate("Campus"); var page = (CampusViewModel)v.CurrentPage!; page.OwnArenaNameCommand.Execute(null); page.Picked = Hardwood.Desktop.Controls.CampusSpot.Street; }),
                ("Standings", v => v.Navigate("Standings")), ("Schedule & Results", v => { v.Navigate("Schedule & Results"); ((ScheduleViewModel)v.CurrentPage!).GameView = "Cards"; }),
                ("Squad", v => { v.Navigate("Squad"); ((SquadViewModel)v.CurrentPage!).View = "Cards"; }),
                ("Squad table", v => { v.Navigate("Squad"); ((SquadViewModel)v.CurrentPage!).View = "Full table"; }), ("Rotation", v => { v.Navigate("Rotation"); ((RotationViewModel)v.CurrentPage!).View = "Cards"; }),
                ("Rotation table", v => { v.Navigate("Rotation"); ((RotationViewModel)v.CurrentPage!).View = "Full table"; }), ("Tactics", v => v.Navigate("Tactics")),
                ("Tactics defence", v => { v.Navigate("Tactics"); ((TacticsViewModel)v.CurrentPage!).SelectedTab = TacticsViewModel.DefenceTab; }),
                ("Tactics matchups", v => { v.Navigate("Tactics"); ((TacticsViewModel)v.CurrentPage!).SelectedTab = TacticsViewModel.MatchupsTab; }),
                ("Tactics game day", v => { v.Navigate("Tactics"); ((TacticsViewModel)v.CurrentPage!).SelectedTab = TacticsViewModel.GameDayTab; }),
                ("Tactics roles", v => { v.Navigate("Tactics"); ((TacticsViewModel)v.CurrentPage!).SelectedTab = TacticsViewModel.RolesTab; }),
                ("Box score", v =>
                {
                    v.Navigate("Schedule & Results");
                    var sched = (ScheduleViewModel)v.CurrentPage!;
                    sched.OpenBox(sched.Games.Last(g => g.Played));
                }),
                ("Schedule table", v => { v.Navigate("Schedule & Results"); ((ScheduleViewModel)v.CurrentPage!).GameView = "Full table"; }),
                // Danny's #529: the schedule filtered to one event (the longest chip row a college season has), with the head-to-head card.
                ("Schedule filtered", v =>
                {
                    v.Navigate("Schedule & Results");
                    var sched = (ScheduleViewModel)v.CurrentPage!;
                    sched.GameView = "Cards";
                    sched.SetFilter(sched.Filters.Last().Name);
                    sched.Selected = sched.Games.FirstOrDefault(g => g.Played) ?? sched.Games.FirstOrDefault();
                }),
                // The Top 25 as a logo grid (Danny, #528), and its table view.
                ("Top 25", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 0; col.PollView = "Grid"; }),
                ("Top 25 table", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 0; col.PollView = "Table"; }),
                // Bracketology (C4 part 1, #191): the projected field, the bubble and our projection, in January.
                ("Bracketology", v => { v.Navigate("College"); ((CollegeViewModel)v.CurrentPage!).Tab = 2; }),
                // Run 518: the HSN bubble watch board (Standings' college tab), in January.
                ("Bubble watch", v => v.Navigate(MainViewModel.BubbleWatchPage)),
                // The recruiting trail (C3, #173): the coach's board with a scouted, offered prospect selected.
                ("Recruiting", v =>
                {
                    v.Navigate("College");
                    var col = (CollegeViewModel)v.CurrentPage!;
                    col.Tab = 5;
                    col.TrailView = "Best fits";
                    if (col.SelectedTrail == null && col.TrailRows.Count > 0)
                    {
                        col.SelectedTrail = col.TrailRows[0];
                        col.OfferTrailCommand.Execute(null);
                        // K15a (run 146): a pitch that misses, then a call, for the longest reply and the "why" line.
                        var miss = CollegeWorld.Pitches.First(k => k != CollegeWorld.PriorityOf(col.SelectedTrail!.Player));
                        col.TrailPitch = CollegeWorld.PitchName(miss);
                        col.CallTrailCommand.Execute(null);
                    }
                    col.OpenRecruitScreen();   // run 282: his own recruiting screen, with the longest reply
                }),
                ("Recruiting leaning elsewhere", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 5; col.TrailView = CollegeViewModel.LeaningElsewhere; col.BoardView = "Cards"; }),
                // Run 68 (review #13 rank 7): the board's full table, the high-school class as star cards (the longest
                // name picked) and as a table, and the class rankings.
                ("Recruiting cards", v =>
                {
                    v.Navigate("College");
                    var col = (CollegeViewModel)v.CurrentPage!;
                    col.Tab = 5; col.TrailView = "All uncommitted"; col.BoardView = "Cards";
                    col.PickTrail(col.TrailCards.OrderByDescending(r => r.Name.Length + r.LeaningText.Length).First());
                }),
                ("Recruiting table", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 5; col.TrailView = "All uncommitted"; col.BoardView = "Full table"; }),
                ("High school", v =>
                {
                    v.Navigate("College");
                    var col = (CollegeViewModel)v.CurrentPage!;
                    col.Tab = 6; col.BoardView = "Cards"; col.StarFilter = "All";
                    col.PickHighSchool(col.HighSchoolCards.OrderByDescending(r => r.Name.Length + r.Where.Length).First());
                }),
                ("High school table", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 6; col.BoardView = "Full table"; }),
                ("Class rankings", v => { v.Navigate("College"); var col = (CollegeViewModel)v.CurrentPage!; col.Tab = 7; col.BoardView = "Cards"; }),
                // CP2 (run 131): the Staff page's college projection, and a freshman's player page with "This summer".
                ("Staff", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.OverviewTab; }),
                // Run 286 (S1): the staff tabs in college words (the recruiting department, the athletic trainer).
                ("Staff yours", v => { v.Navigate("Staff & Training"); var st = (StaffViewModel)v.CurrentPage!; st.Tab = StaffViewModel.OverviewTab; st.PickOurs(st.Ours[0]); }),
                ("Staff balance", v => { v.Navigate("Staff & Training"); var st = (StaffViewModel)v.CurrentPage!; st.Tab = StaffViewModel.BalanceTab; st.BalanceLoad = 100; }),
                ("Player risk", v => { v.ShowPlayer(v.Session!.HumanTeam.Roster.OrderByDescending(p => p.Name.Length).First()); ((PlayerViewModel)v.CurrentPage!).Tab = PlayerViewModel.RiskTab; }),
                ("Staff duties", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.DutiesTab; }),
                ("Staff training", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.TrainingTab; }),
                ("Staff focus", v => { v.Navigate("Staff & Training"); ((StaffViewModel)v.CurrentPage!).Tab = StaffViewModel.TrainingTab; ((StaffViewModel)v.CurrentPage!).TrainingSub = StaffViewModel.FocusView; }),
                // O1 (run 328): a program's Overview (the AD, the conference, NCAA tournaments, the floor).
                ("Team overview", v => v.ShowTeam(v.Session!.HumanTeam)),
                ("Player", v => v.ShowPlayer(v.Session!.HumanTeam.Roster.Where(p => v.Session.ClassYearOf(p) is { Final: false })
                    .OrderByDescending(p => p.Name.Length).First())),
                // CP3 (run 132): the alumni tracker. A new career has no graduates yet, so a few NBA players stand in as
                // alumni (the longest club name among them) to fill the table; the empty state is checked on first open.
                ("Your pros empty", v => { v.Navigate("College"); ((CollegeViewModel)v.CurrentPage!).Tab = 8; }),
                ("Your pros", v =>
                {
                    var s = v.Session!;
                    var c = s.World.College!;
                    if (c.Alumni.Count == 0)
                    {
                        int y = 2019;
                        foreach (var p in s.League.Teams.OrderByDescending(t => t.FullName.Length).Take(4).SelectMany(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(2)))
                            c.Alumni[p.Id] = new Alumnus(s.HumanTeam.Id, y++);
                        s.RefreshProPitch();
                    }
                    v.Navigate("College");
                    var col = (CollegeViewModel)v.CurrentPage!;
                    col.Tab = 8;
                    col.Refresh();
                }),
            };
            foreach (var (width, guide, scale) in new[] { (1480, true, 1.0), (1480, false, 1.0), (1280, true, 1.0), (1280, false, 1.0), (1280, true, 1.3) })
            {
                window.Width = width;
                window.ApplyScale(scale);
                vm.Guide.On = guide;
                foreach (var (name, open) in pages)
                {
                    open(vm);
                    Settle(window);
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"college-{width}-{(guide ? "a" : "n")}-{scale * 100:0}-{name.Replace(" & ", "-").Replace(' ', '-').ToLower()}.png"));
                    }
                    if (window.TopBarOverlap() is > 1 and var overlap) problems.Add($"{width}px {(guide ? "assistant" : "no-assist")} {scale:P0} | {name} | top bar overlaps itself by {overlap:0}px");
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {(guide ? "assistant" : "no-assist")} {scale:P0} | {name} | {p}");
                }
            }
            window.ApplyScale(1.0);
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
            if (report != null) File.AppendAllLines(report, problems);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} pieces of text are cut off:\n" + string.Join("\n", problems.Take(60)));
    }

    [AvaloniaFact]
    public void The_march_madness_bracket_shows_all_its_text()
    {
        // College depth part 2: the bracket in early April (Final Four week), every region and the Final Four, at 1280 and 1480 px.
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-bracket-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            var session = vm.Session!;
            while (session.Today < new DateOnly(2027, 4, 3)) session.AdvanceDay();
            vm.AfterTick();
            Assert.True(session.World.College!.Season.Selected);
            foreach (int width in new[] { 1480, 1280 })
                foreach (var view in Hardwood.Core.College.MadnessBracket.Regions.Append("Final Four"))
                {
                    window.Width = width;
                    vm.Navigate("College");
                    var college = (CollegeViewModel)vm.CurrentPage!;
                    college.Tab = 2;
                    college.BracketView = view;
                    Settle(window);
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"{width}-bracket-{view.Replace(' ', '-').ToLower()}.png"));
                    }
                    // Run 90: the Final Four view is the weekend page (four teams, the semis and the final), not two bracket columns.
                    Assert.Equal(view == "Final Four" ? 0 : 4, college.BracketColumns.Count);
                    // Run 190: a region view draws that region (the bars on screen), the weekend page none.
                    Assert.Equal(view != "Final Four", college.ShowRegion);   // run 360: a region is drawn as cards
                    if (view == "Final Four") Assert.True(college.ShowFinalFour && college.WeekendGames.Count == 3 && college.WeekendTeams.Count == 4);
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {view} | {p}");
                }
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
            if (report != null) File.AppendAllLines(report, problems);
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(40)));
    }

    [AvaloniaFact]
    public void Flow_chart_run_labels_stay_off_the_line()
    {
        // Review #6: "11-2", "9-2 8-0" and "14-0" sat on the win-probability line.
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(51)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var sim = new Hardwood.Core.Engine.GameSimulator();
        int shown = 0;
        for (int g = 0; g < 30; g++)
        {
            var r = sim.Simulate(league.Teams[g % 8], league.Teams[8 + g % 8], Hardwood.Core.Model.Rules.Nba, (ulong)(300 + g), keepLog: true);
            foreach (var size in new[] { new Avalonia.Size(420, 150), new Avalonia.Size(640, 150), new Avalonia.Size(900, 190) })
            {
                var labels = Hardwood.Desktop.Controls.GameFlowChart.PlaceLabels(r, size);
                var (prob, _) = Hardwood.Desktop.Controls.GameFlowChart.Areas(size);
                var line = Hardwood.Desktop.Controls.GameFlowChart.LinePoints(r, (prob, Hardwood.Desktop.Controls.GameFlowChart.Span(r)));
                var runScores = Hardwood.Core.Engine.GameFlow.Runs(r).Select(x => x.Score).ToHashSet();
                foreach (var l in labels.Where(l => runScores.Contains(l.Text)))
                {
                    shown++;
                    Assert.False(Hardwood.Desktop.Controls.GameFlowChart.CrossesLine(line, l.Box), $"game {g}, {size}: \"{l.Text}\" on the line");
                }
            }
        }
        Assert.True(shown > 30, $"only {shown} run labels shown");
    }

    [AvaloniaFact]
    public void Chart_labels_fit_their_slot()
    {
        var c = Avalonia.Media.Colors.Gray;
        foreach (var label in new[] { "League avg", "2026-27", "We allow", "Conference finals" })
            foreach (double room in new[] { 40.0, 55, 80 })
            {
                var lines = Hardwood.Desktop.Controls.BarChart.FitLabel(label, room, c);
                Assert.InRange(lines.Count, 1, 2);
                // Either everything fits, or it's the last resort (one line at the smallest size) for a tiny slot.
                Assert.True(lines.All(l => l.Width <= room) || (lines.Count == 1 && room < 50), $"{label} at {room}px");
            }
    }

    [AvaloniaFact]
    public void Text_size_setting_scales_the_window_and_is_saved()
    {
        var old = AppSettings.Current;
        var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings());
        try
        {
            Assert.Equal(1.0, UiScale.Current);
            Assert.Equal(0.9, UiScale.Clamp(0.5));
            Assert.Equal(1.75, UiScale.Clamp(4));   // run 369: 150% and 175%, in a window wide enough
            Assert.Equal(1.3, UiScale.Fit(1.75, 1280), 3); Assert.Equal(1.5, UiScale.Fit(1.5, 1480), 3); Assert.Equal(1.75, UiScale.Fit(1.75, 1920), 3); Assert.Equal(1.3, UiScale.Fit(1.3, 1100), 3);
            Assert.Equal(1.0, UiScale.Clamp(double.NaN));

            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var settings = new SettingsViewModel(vm);
            Assert.Equal("100%", settings.SizeText);
            settings.SetSize(115);
            Assert.Equal(1.15, AppSettings.Current.UiScale, 3);
            var t = Assert.IsType<Avalonia.Media.ScaleTransform>(window.FindControl<LayoutTransformControl>("ScaleRoot")!.LayoutTransform);
            Assert.Equal(1.15, t.ScaleX, 3);
            Assert.Equal(1.15, AppSettings.Load().UiScale, 3); // written to settings.json
            Assert.Equal("115%", settings.Sizes.Single(x => x.On).Label);
            settings.SetSize(175);
            for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            var wide = Assert.IsType<Avalonia.Media.ScaleTransform>(window.FindControl<LayoutTransformControl>("ScaleRoot")!.LayoutTransform);
            Assert.Equal(1480 / UiScale.NarrowestLayout, wide.ScaleX, 2);   // run 369: the biggest size a 1480 px window fits
            window.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath;
            AppSettings.Use(old);
        }
    }
}
