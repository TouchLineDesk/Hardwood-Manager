# Career ties: every player has a past, and the game remembers it — plan

*Danny's picks (Dec 10, from a chat brainstorm): **Legacy mode**, **College-to-pro pipeline** and **Hometown ties**. One
theme ties them together: relationships that last a whole career. This is a plan, not a decision log: nothing here is
built yet, and anything that changes balance, the save format or the engine's results needs Danny's OK first.*

## What already exists (read in the code at v0.379.0)

- **Hometowns, college side only.** `Recruit.State` and `Recruit.HighSchool` (`College/CollegeRecruiting.cs`) give every
  high-school prospect a real US state. Home state already counts in recruiting (`near` bonus: +14 same state, +6 same
  region), in the road trips and team camps (`College/CollegeRoad.cs`), the All-American games' East/West split and the
  invitationals' regions. `PlayerOrigin` (`College/PlayerStories.cs`) keeps a player's state, stars, rank and class, and
  the "hometown hero" story fires for a home-state starter.
- **No hometown for pros.** `Player` has `Nationality` and `BirthDate` but no home state or city, and no college.
  `DraftRecord` is only year, round and pick. Origins are kept only for players who came through recruiting.
- **Legacy pieces.** Program record books and a program Hall (`College/ProgramLegacy.cs`), the league Hall of Fame and
  retired numbers, your own coaching record, milestones and **coaching tree** (`College/CoachingLegacy.cs`,
  `TreeBranch`: your assistants who became college head coaches), and **second careers** for retirees
  (`Season/GameSession.SecondCareers.cs`: former players get staff jobs and benches, and it knows when a retiree is
  "one of yours").

So the work is mostly **carrying what the college game already knows into the pro game**, and **telling the
career as one story**.

## 1. Hometown ties

Goal: a player's home matters for his whole career, not just his recruitment.

- **Data:** give every player a home (US state, or country for internationals), saved once and never changed. Players
  who came through recruiting take it from `Recruit.State`; real players from the real-world data where it has one (check first: it may not); anyone else gets a
  plausible one from a fixed hash (no new random draws, so seeded results stay the same).
- **Pro free agency:** a small "near home" pull toward a club in or near his home state, in the same spirit as the
  college `near` bonus. It should be a tiebreaker, not a discount machine: cap it, and check the balance audit before
  and after.
- **Stories and crowd:** a homecoming game the first time he plays in his home state as a visitor; the crowd and the
  press note a local player; a "coming home" story when he signs there.
- **Trades:** a player traded away from home, or traded home, gets a one-off mood note (no hidden penalty without a
  visible reason).
- **Not yet:** cities, family, high-school rivalries.

## 2. College-to-pro pipeline

Goal: the players you recruited and developed remember you, and you know them better than anyone.

- **Data:** keep each player's college (program id) and, when it was you, a "coached by you" record with the seasons.
  `SecondCareers` already knows "a graduate of your program"; reuse that idea for active players.
- **Scouting edge:** before the draft, your own former players need no scouting: you see their true ratings, because
  you coached them. Players from programs you faced often get a smaller fog reduction.
- **Bond:** a former player of yours gives a small edge in free agency and trades with you (the same capped-tiebreaker
  rule as hometowns), and his mood starts higher if he joins you. A broken promise in college (minutes, role) can count
  against you instead.
- **Your path:** if you move from a college job to an NBA job, your former college players in the league are flagged on
  their player pages and in the draft and free-agency lists ("played for you at Duke, 2027–29").
- **Not yet:** NIL, transfer portal links, AAU.

## 3. Legacy mode

Goal: one place that tells your career as a story over decades, built mostly from data the game already keeps.

- **A career page:** your seasons, titles and milestones (`CoachSeason`, `CoachMilestone`); your coaching tree
  (`TreeBranch`), extended to NBA head coaches and to former players of yours who became coaches (`SecondCareers`);
  your players who made a Hall of Fame; and the pipeline from section 2 (players you recruited who reached the NBA).
- **Your Hall of Fame case:** a running score that builds over the decades from wins, titles, your tree and your
  players, shown with the reasons, and a retirement ceremony when you leave.
- **"Runs your system":** when a coach in your tree or a former player of yours gets a head job, he leans toward the
  systems you ran. That is visible in his profile, and it gives the tree a real effect on the league.
- **Not yet:** playing a new career as your former assistant (a "dynasty" mode).

## Suggested order (each a small PR)

1. Home and college data on every player, saved, shown on the player page. No effects yet. Save-compatible: old saves
   fill the fields from what they already know.
   **Built in v0.382.0:** `People/CareerTies.cs` (`Roots`, `CareerTies.Of`), `CollegeWorld.Ties` (saved with the college
   world), `GameSession.RootsOf`; the player page's header line "Ohio · Duke Blue Devils" with a tooltip. Real players keep
   their country (no home state in the real data) and their real college from the alumni lists.
2. Stories and labels only: homecoming, "played for you", "coming home". Still no effect on results.
   **Built in v0.383.0:** `CareerTies.PlayedForYou` (your finished college seasons at his program inside his years there:
   "Played for you at Duke Blue Devils, 2027-29") on his page, the draft board's Fit chip and the free-agent rows; the
   homecoming (a player of yours who played tonight as a visitor where he grew up, not where his own club plays; once per
   player); "Coming home" (you sign or buy a player from your club's state or country whose last club wasn't there; once per
   club) and a reunion with a former college player of yours. Stories live in the college world's story book (no new save
   field). A club's state comes from its city (`CareerTies.StateOfClub`, `CollegeWorld.KnownHomeState`): an unknown town is
   never guessed, and a real American with no home state on record never gets a homecoming.
3. The scouting edge for your own former players (no balance effect on AI teams).
4. The career page and coaching tree view (Legacy mode, read-only).
   **Built in v0.385.0:** your profile's **Legacy** tab (`ProfileViewModel.Legacy.cs`; `GameSession.FormerPlayers / HallCases`
   in `GameSession.CareerPage.cs`): every player who played for you in college and where he is now (top league first, then
   the rest of the pros, college, free agents and the retired), with his draft pick and any Hall of Fame; your case for each
   program's Hall of Fame by the coaches' rule (`CoachingLegacy.HallWorthy`: the long road and the title road, your numbers
   against each); and your former players who coach (the second-career book). Seasons, milestones and the assistants' tree
   stay on the College career tab. Read-only: nothing is saved and nothing draws a number. Not yet: a running Hall of Fame
   score across a whole career (a coaches' Hall of Fame doesn't exist yet), the tree beyond college benches.
5. **Ask Danny before this one:** the capped free-agency pulls (home and former coach), with the balance audit's
   numbers before and after.
   **Built in v0.415.0 (D88 A; the merge waits for Danny's OK on the audit numbers):** a computer club where a free agent
   grew up adds `CareerTies.HomePull` (0.05; half in his home region) to its score in the summer choices
   (`Offseason.AiFreeAgency`'s stars, `AiSettle`, `SettlePrime`: last season's win share + a 0–0.35 random lean + 0.05 a
   position of need), wired by `WorldMarket.Attach` (`Offseason.HomePullOf`, roots read once a summer, no random number).
   With your club, a former college player of yours asks 5% less and a player whose home is where your club plays 3% less,
   6% at most (`ContractTalks.Demand(tie:)`, `GameSession.TieShare/TieNote`); the league's floors still hold, and the talks
   say why ("He played for you at Duke Blue Devils (2027-29): he asks 5% less of you…"). He joins 5 (3, at most 6) morale
   points happier. Your own players' renewals keep the loyalty rule; college recruiting keeps its own home bonus. The audit
   has two new rows (free agents signing where they grew up / in their home region); `audit --homepull 0` is the A/B.
   Not yet: your sporting director's delegated signings feel the home pull like a computer club but pay the market ask
   (no tie cut, no morale lift), as `AskOf` never read the talks' demand.
6. The "runs your system" lean for your tree.
   **Built in v0.387.0:** a head coach from your coaching tree (an assistant who took a head job) or a former player of yours
   who coaches leans to the system and scheme you ran when he was with you: `CoachAi.TreeLean` (half a fit step) added to
   that system and scheme in his plans (`RankSystems`/`RankSchemes`, read by `PlanFor`, `Expected` and `TheirPlan`). What you
   ran is kept where the man already is: `TreeBranch.System/Scheme` (the spring he leaves), `CoachSeason.System/Scheme`
   (each counted college season) and `SecondCareer.LeanSystem/LeanScheme/LeanFrom` (the summer he retires: his last season
   with you, or his college seasons with you). `GameSession.SyncTreeLeans` sets `Team.Lean` (not saved) on their benches each
   day; your own bench never leans. Shown on the tree's cards and the College career tab ("Runs your Motion · 2-3 zone"), the
   Legacy tab's coaches and his Team page ("Plays like you"). Branches and seasons kept before this build claim nothing.

## Checks for every step

- Seeded games and seasons give the same results until step 5 (`cli game --seed 7 --log` output identical). From step 5 the
  summers' free-agent choices move (the games themselves don't).
- Old saves load; new fields have sensible defaults.
- Nothing hidden: every effect a player feels has a line on screen saying why.
