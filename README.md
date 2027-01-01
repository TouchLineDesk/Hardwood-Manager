# Hardwood Manager

A basketball management game for Windows in the spirit of Football Manager. Coach a college program, an NBA team or a club in leagues around the world, one day at a time, with the same living world carrying on around you for decades.

![Home](docs/home.png)

## What's in it

- **Real competitions.** The NBA, all 365 Division I college programs, a pyramid of leagues under the NBA, leagues and cups abroad, FIBA windows, the World Cup and the Olympics. NBA players and head coaches are real. Players abroad, in the lower US leagues, in college and in high school are invented.
- **Transfers, not trades.** Clubs agree a fee, then the player agrees a contract. There are two transfer windows a year, in the summer and in January, and players can go out on loan. There is no salary cap.
- **Exact ratings.** Every player's ability and potential are plain numbers, coloured by tier. Nothing is hidden behind scouting.
- **College the classic way.** You recruit high-school players, they stay four years, and then they turn professional. There are no college transfers.
- **Games you can watch.** Your own games play out live on a 2D court, possession by possession, with substitutions, timeouts, matchups and tactics. You can also simulate them, or let your assistant run them.
- **A career.** Boards and athletic directors with expectations, job offers, national teams, player development, morale, awards and history.

![Match day](docs/match-day.png)

![A live game](docs/live-game.png)

## Play it

Download the newest `HardwoodManager-v…-win-x64.zip` from the [Releases](../../releases) page, unzip it anywhere and run `HardwoodManager.exe`. Nothing else needs to be installed.

Careers are saved in `Documents\Hardwood Manager`, one file each. A newer version loads your older saves.

## Build it

You need the .NET 10 SDK.

```bash
dotnet build Hardwood.sln
dotnet run --project src/Hardwood.Desktop
```

To publish a Windows build:

```bash
dotnet publish src/Hardwood.Desktop -c Release -r win-x64 --self-contained true -o publish
```

| Folder | What it is |
| --- | --- |
| `src/Hardwood.Core` | The whole game with no user interface |
| `src/Hardwood.Desktop` | The Avalonia desktop app |
| `src/Hardwood.Cli` | A headless runner for seasons, single games and balance checks |
| `src/Hardwood.Voice` | The optional studio voice pack |
| `tests/Hardwood.Tests` | The tests |
| `tools` | Build, art and balance tools |

`CLAUDE.md` is the guide to the code, the tests and the rules a change must keep.

## Releases

The version is the one line in `VERSION`. When a change to it is merged into `main`, GitHub builds the Windows zip, starts the program in it and plays a few days, and publishes the release only if that works.

You can run the same check yourself. It saves only in the folder you name, which must be new or empty, so your careers are safe:

```bash
HardwoodManager.exe --self-check C:\Temp\hardwood-check
```

## Licences

Third-party fonts, icons, textures and sounds are listed in `THIRD-PARTY-NOTICES.md`. The game ships without real logos, jerseys or player photos.
