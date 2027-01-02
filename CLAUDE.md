# Hardwood Manager: repo guide

A Football Manager-style basketball game for Windows: C# / .NET 10, an Avalonia desktop app over a headless core, one SQLite file per save.
This is the short guide to where things live and which rules a change must keep. It leaves out history, version numbers and the work queue.

More detail: `docs/phase1-map.md` (the engine and the session; its line counts and pinned numbers are old, its invariants stand), `docs/balance-audit.md`, `tools/README.md`, `tests/Hardwood.Tests/SaveFixtures/README.md`.

## 1. Layout

| Path | What it is |
|---|---|
| `src/Hardwood.Core` | The whole game with no UI: model, engine, seasons, world, saves. Real data is in `RealWorld/Data/*.json`. |
| `src/Hardwood.Desktop` | The Avalonia app (assembly `HardwoodManager`): `ViewModels/`, `Views/`, `Controls/`, `Graphics/`, `Audio/`, `Portraits/`, `Assets/`. |
| `src/Hardwood.Cli` | Headless runner: seasons, single games, `bench`, `audit`, `madness`, `calib`, `realcheck`. |
| `src/Hardwood.Voice` | The optional studio voice pack. Not in `Hardwood.sln`, not referenced by the game, and stays on `net8.0` (the reason is in its csproj). |
| `tests/Hardwood.Tests` | xUnit and headless Avalonia tests, `SaveFixtures/`, the layout gate, screenshots, the bug finder. |
| `tools/` | `CriticBot` and `TacticsLab` (not in the solution: build them again after changing Core), `ci/` (test shards), `Assets/`, `Render/`, `Voice/`, `data/`. |

### Where the systems live (`src/Hardwood.Core`)

| System | Start at |
|---|---|
| One game, possession by possession | `Engine/GameSimulator.cs`; every tunable in `Engine/EngineConfig.cs` |
| Tactics, coaching, rotations | `Engine/Tactics.cs`, `CoachAi.cs`, `Lineups.cs`, `Timeouts.cs`, `Tiredness.cs`, `InjuryEngine.cs` |
| Injury risk | `Engine/InjuryRisk.cs` (a player's parts) and `StaffEffects.Balance` (the club's): `InjuryEngine.Roll` and the pages read the same ones; drawn by `Desktop/Controls/RiskGraphics.cs` |
| Rare players (a centre who passes like a guard) | `Model/Unicorns.cs`: who has a gift, the role it gives, what it is worth; roles are in `Model/Tactics.cs` |
| Commentary | `Engine/PlayByPlay.cs`, `Presentation/GameCalls.cs`, `Presentation/CrunchCalls.cs` |
| The 2D match | `Presentation/PossessionChoreographer.cs` makes the movement (`UpFloor.cs` up the floor, `SetPlay.cs` and `DriveKick.cs` the half court, `BallPath.cs` the ball, drawn from its segments and heard from the same bounces); `Desktop/Controls/MatchCourt.cs` draws it |
| A career | `Season/GameSession.cs` and its partials, `Season/GameSession.<Topic>.cs` |
| The day loop | `Season/GameSession.Day.cs` (`AdvanceDay`) |
| Your job and the board | `Jobs/Board.cs`, `Season/GameSession.SeasonFate.cs`, `GameSession.JobMarket.cs`, `GameSession.Career.cs` |
| The summer, contracts, market | `Season/Offseason.cs`, `GameSession.Offseason.cs`, `ContractMarket.cs`, `TransferMarket.cs`, `Budgets.cs`; putting your own men up for sale: `GameSession.OpenToOffers.cs` |
| Player growth | `Season/Development.cs` (`Expected`, and `Develop` on July 1), `MonthlyGrowth.cs` (a ninth of the year on the first of each month, November to June), `CollegeWorld.Grow` and `GrowMonth`; how hard your club has practised: `Model/PracticeLoad.cs` (`StaffEffects.LoadGrowth`, `LoadRisk`; every other club is at 1) |
| Every league but the NBA | `World/GameWorld.cs`, `CompetitionSeason.cs`, `UsaPyramid.cs`; quick results in `World/QuickSim.cs` |
| College | `College/CollegeWorld.cs` and the files beside it |
| National teams and FIBA | `International/` |
| People, morale, media | `People/PeopleEngine.cs`, `People/Media.cs`, `Season/StudioShow.cs` |
| The assistant | `Guide/Assistant.cs`; `Guide/FirstMonth.cs` (a college coach's one next step at a time) and `Guide/FirstWeek.cs` (everybody else's first week); "My assistant runs the games" is `Tactic.AssistantRuns`, set in `CoachAi.HandOverGames` and `TakeBackGames` (`Season/GameSession.GamesDuty.cs`) |
| A bid or a loan request as one choice in the Inbox | `Season/GameSession.Choices.cs` (what an answer would do, which letter it came in, how it ended; it only reads), `Desktop/ViewModels/ChoiceStory.cs`, `Views/ChoiceView.axaml` |
| Saves | `Persistence/` |
| Player cards | `Core/Portraits/PlayerLook.cs` (what a man looks like, in the match and on his card), `Desktop/Portraits/PixelCards.cs` and `PortraitService*.cs` (tests set `PortraitService.Off`), `CardRenderer.cs` for the card round him |

Read-only boards (`Season/FinalsShow.cs`, `HotSeat.cs`, `MilestoneChase.cs` ...) are records built from a session. The page's view model turns them into text and colours.

## 2. Build and test

- **SDK:** .NET 10 (`global.json`). In a fresh container unpack `dotnet-sdk-10.0.404-linux-x64.tar.gz` from `builds.dotnet.microsoft.com` into `~/.dotnet` and put that on `PATH`.
- **Build:** `dotnet build Hardwood.sln`. **Run:** `dotnet run --project src/Hardwood.Desktop`. A compiler warning in `src/` is an error (`src/Directory.Build.props`), package advisories apart.
- **Never run `dotnet test` without a `--filter` locally.** The suite takes well over an hour on two cores; CI runs all of it. Run:
  - your own tests, after a build (`--no-build` runs the last one): `dotnet test tests/Hardwood.Tests --no-build --filter "FullyQualifiedName~MyTests"`;
  - the groups your change touches (for a live-game screen, every file in `grep -l SimToEnd tests/Hardwood.Tests/*.cs`);
  - `CharacterizationTests` for anything in Core that could reach a result or a random draw.
- **The layout gate, before every push that touches `src/Hardwood.Desktop` or on-screen text:** `--filter "FullyQualifiedName~LayoutCheckTests"`. It opens the main pages at several window and text sizes and fails on cut, hidden or overlapping text. `HW_LAYOUT_ONLY=Squad,Tactics` limits its main test to those pages (exact names, no spaces: a misspelt name checks nothing and passes); `HW_LAYOUT_SHOTS=<dir>` saves pictures. A new page goes in its page list. It can't see text that a control or bitmap draws itself (the game-flow chart's labels apart): look at those.
- **Look at the screen you changed:** `HW_SCREENSHOT_DIR=<dir>` with `ScreenshotTests`, or capture the page in your own test. Check 1480 px, 1280 px, and 1280 px at 130% text.
- **CI** (`.github/workflows/ci.yml`): nine test machines in Release, each with two test programs side by side (`tools/ci/run-tests.sh`; their lines start with [1] and [2]; `tools/ci/shard.py` splits the classes over the 18 by `timings.json`; the UI tests and the shared collection run one at a time, so they are spread first), an aggregate check named `test`, and a Windows job that publishes the game and **plays the real program**. A push to a PR cancels that PR's older run. On `main` the suite is skipped when the merged files are exactly the ones the PR was tested with (`tools/ci/tested.sh`). If the test program dies or hangs, the log names the tests that were running.
- **The start check** (`Desktop/SelfCheck.cs`, run by `tools/ci/start-check.ps1` on every PR, and on the zip before a release): the program opens, starts a college career, opens every page, watches the first game, saves, loads and plays on, by the names of the buttons. Rename or move one of those buttons and the check changes with it. Locally, about a minute: publish with `-r linux-x64 --self-contained true -o <dir>`, then `xvfb-run -a -s "-screen 0 1600x1000x24" <dir>/HardwoodManager --self-check <new folder>`; its report is `self-check.txt`.
- **A crash** still ends the game. `Desktop/CrashReport.cs` first writes `crash-<date>-<time>.txt` beside the saves (version, page, team, game date, seed, save file, the error, the last lines of `hardwood.log`), and the next start screen offers it once. A bug report that comes with that file has most of what you need.
- **Releases:** a merge to `main` that changes `VERSION` publishes the Windows zip (`release.yml`). No bump, no release. Never tag or release by hand. A merge that touches `src/Hardwood.Voice` or `tools/Voice` also replaces the zip on the `voicepack-v1` release (`voice-pack.yml`), with no bump.
- **Balance:** a change to the engine, ageing, money or league movement needs `audit` on two seeds or more, before and after (`tools/README.md` has the commands). An engine change is also judged on the 2D match: no snapping, no aimless wandering, events where the players are.

## 3. Invariants

1. **Core has no UI.** No Avalonia types, brushes or view models in `src/Hardwood.Core`; colours are hex strings there.
2. **Presentation never changes a result.** Commentary, the 2D match, boards, sound and studio shows read what happened. They don't write to the session or draw from its streams.
3. **The same seed gives the same game.** The play log on or off, and a live game stepped to its end or simulated, all give the same box score. Watching your game plays the same day as Continue.
4. **`CharacterizationTests` pin this by hash.** A refactor, a speed-up or a display change must leave every pin alone. If one moves, find the draw or the order you changed. Re-pin only when the change is *meant* to move results (or, for the play-by-play pin, the wording): in the same PR, with a comment saying why and the old value.
5. **Order is part of the result.** The steps of `EndDay`, the order of games in a day and the order of players in a list all decide who gets which random number. Don't reorder them in passing. Break sort ties by something stable (`Id`, or `StringComparer.Ordinal` on a name).
6. **A seeded test that breaks after an intended engine change** usually assumed one lucky result. Fix the assumption; don't hunt for a new seed.

## 4. Random numbers

All of the simulation uses `Rng` (`src/Hardwood.Core/Rng.cs`). Never `new Random()` or `string.GetHashCode()` for anything that reaches a result or a save: neither is stable.

| Stream | Owner | Who may draw |
|---|---|---|
| `GameSession._rng` | the session | The day loop and the summer, in their fixed order; one seed for each NBA game, and for your own club's game in any other league or in college. |
| `GameWorld._rng` | the world | Leagues outside the NBA, college and the pyramid (all but your own game), the world's market. |
| A game's own `Rng(seed)` | `GameSimulator` | Only that game's possessions, and the injury roll after it. |
| `CareerRng(salt)` | `GameSession.Career.cs` | The job market while you are in work, all of its summer steps, your successor when you leave, the coaching carousel. A stream per day and salt. (Out of work in season, the daily job market draws from `_rng`.) |
| `new Rng(Seed ^ constant ^ ...)` | the feature | Everything else: draws, cups, FIBA events, owners' names. |

- **A new feature gets its own stream**: `new Rng(Seed ^ <your own constant> ^ <year or date>)`. One extra draw from `_rng` moves every later result in every seeded career.
- **Saving draws.** Each save takes one number from the session's stream and one from the world's, then restarts both from what it wrote, so playing on equals loading. Don't add a `SaveNow()` or change how often the game saves without expecting seeded results to move.
- **A choice only for display** (a phrase, a voice, a camera) uses a stable hash (the FNV-1a helpers) or a private generator seeded from fixed data, as the choreographer does. Never a stream above.

## 5. Saves

- **A career must never stop loading.** `SaveCompatibilityTests`, `CollegeSaveCompatibilityTests` and `CareerSaveCompatibilityTests` (pro, abroad, summer, national team) load every file in `SaveFixtures/`. The last one compares whole save files, so a stored field they hold that no longer comes back fails by name (what they don't hold is listed in the README there).
- `SaveNow` writes five stores in one transaction (`SaveAllStore`): `SaveFile`, `SessionStore`, `WorldStore`, `PeopleStore`, `CareerStore`. Write rows with `SaveFile.Exec`: it gives whole numbers, decimals and text to SQLite directly (`SaveRows`) and refuses any other type, so turn a date or an enum into one of those first.
- **Prefer an optional field** on a record already stored as JSON: a safe default, plus a test that loads it with the field missing. No format bump. Don't rename, retype or remove a stored field.
- **A real format change.** The main save: bump `SaveFile.SchemaVersion`, keep the older `real-v*.hwsave` files and add a `real-v<new>.hwsave` (a test wants one for every format up to the current one). The college record: bump `CollegeMigrations.Current`, add a `Step`, and add a fixture made with the *previous* build (`SaveFixtures/README.md`).
- **Prefer deriving to storing.** If a page can work something out from what is kept, don't save it. Say so on screen when an older save can't answer.
- Real-world careers only. Made-up (NABL) saves are refused on purpose.

## 6. Licensing: this repo and its releases are public

- **No real logos, jerseys or player photos** in the repo or a release. The game reads those from the player's own folders on his PC (`HW_GRAPHICS_PACK` and `HW_RW_PACK` point to them in development), never from the repo. Crests, jerseys and cards are drawn in code.
- **Licensed audio lives only in a private repo.** `release.yml` fetches it with a secret and passes `LicensedAudioDir`. Never commit those files; the game must build and play without them.
- **Every bundled asset** (font, icon, texture, sound, render) goes in `THIRD-PARTY-NOTICES.md` with its source and licence.
- **Real:** leagues, clubs, arenas, history, NBA players and head coaches, college programs. **Invented:** the media brands (HSN, never a real network), the players abroad and in the lower US leagues, high-school and college players. A made-up player or coach never gets a real one's full name (`RealWorld/RealNames.cs`).
- A new package needs a stated reason and a licence check, and must work offline.

## 7. Lessons about the code

**Text and layout**
- Real names are long. Try "Shai Gilgeous-Alexander", "Mississippi Valley State", "Texas A&M-Corpus Christi". CI's fonts run a few pixels wider than a dev container's, so leave slack.
- A line that can run long needs `TextWrapping="Wrap"`. A page number and the table beside it must come from the same rule.
- Name the top league with `Brand.Top` / `Brand.TopShort` (name packs can rename it), and seasons with `JobRecords.Season(year)`: `League.Season` is the start year.
- `MyRecord` is the club's whole season; `OwnSeasonRecord()` is only the games you coached. Don't credit a coach hired in January with the autumn.
- The session's `Phase` follows the NBA's calendar. For a club abroad, in the pyramid or in college ask about its own season (`MySeasonDone`, `ReviewedThisSeason`).

**Avalonia**
- The compiler checks every `{Binding}` (run 608): a misspelt one stops the build, and each view and data template needs its `x:DataType`. To reach another control's view model, cast it: `{Binding #Staff.((vm:StaffViewModel)DataContext).StarCommand}`. Never `ReflectionBinding`. A value that is empty or wrong still fails silently: test that the text is on screen.
- `DrawImage`'s source rectangle is in bitmap pixels, not device-independent units. A Skia `SKBitmap` shared across threads needs `SetImmutable()`.
- A page's view model is filled before its view exists. An entrance animation is kept as "due" and played when the board is first on screen (`MilestoneChaseBoard`). Boards have a static `Motion` switch: turn it off in tests and pictures.
- `CaptureRenderedFrame` can be one frame behind after a size change: assert on layout bounds.

**C# and tests**
- A record compares list members by reference, so two equal-looking records with lists differ.
- Format numbers and dates that are read back, or tested, with `CultureInfo.InvariantCulture`.
- A test that touches app-wide static state (`Brand`, `AppSettings`, a board's `Motion`, the portrait cache) goes in `[Collection(SharedUiState.Name)]`, because classes run in parallel, and sets it back in a `finally` (`Run610TestSuiteTests` catches the usual ones: settings, text size, `Motion`, the log sink).
- A test that makes a control, a brush or a window is an `[AvaloniaFact]`, and closes its window. Each one draws with its own rendering state (`TestAppBuilder.OwnRendering`, run 611): before that, a window woken between tests left later windows undrawn, by the order of the classes.
- An entrance runs on the clock, so a test never expects to catch it half way: open a `Moved` before it starts and ask `Did(control)`. A new seeded test checks a rule over several seeds, not one lucky season.
- The bug finder and other opt-in tests report a pass in under a millisecond when their variable isn't set: read their report file, not the test result.
