# Game assets from bought or downloaded packs

The raw packs live **only on Danny's PC**, in `C:\Users\Danie\OneDrive\Desktop\HW\asset`
(`audio\`, `floor\`, `cards\`). They are never committed. The scripts here turn the few files
the game uses into small, game-ready copies under `src/Hardwood.Desktop/Assets/`, which are
committed and embedded in the desktop app (see `Hardwood.Desktop.csproj`).

## Rebuild

```
ASSET_ROOT=<folder holding audio/ floor/ cards/> python3 tools/Assets/audio.py  <out>/audio
ASSET_ROOT=<same folder>                         python3 tools/Assets/images.py <out>
```

Needs `ffmpeg` (with libvorbis), `numpy` and `Pillow`. Copy the results over the files below.

## What is in the repo

| File (under `src/Hardwood.Desktop/Assets/`) | Made from | What it is for |
|---|---|---|
| `Audio/Crowd/crowd-bed-low.ogg` (45 s loop) | Sonik Sound Library, *Spanish Wallas*: "Crowd, Walla, Dense Immersive Group of Adults…" (Sonniss GDC 2026) | The crowd murmur for a thin house. Loops seamlessly. |
| `Audio/Crowd/crowd-bed-high.ogg` (55 s loop) | Jake Fielding, *British Walla and Crowd* #14, layered with the Sonik walla (Sonniss GDC 2026) | The full-house murmur. Crossfade it with `bed-low` by attendance and momentum. |
| `Audio/Crowd/crowd-cheer-1..3.ogg` (3–5 s) | Sonik Sound Library, *Spanish Crowds*: "Small Club, 50 People… Cheering and Applause" (5.1 folded to stereo) | Reactions: a make, a three, a big block or a run. |
| `Audio/Crowd/crowd-applause.ogg` (7 s) | The same Sonik recording, its clapping tail | Timeouts, substitutions, the end of a period. |
| `Audio/Crowd/crowd-fan-whistle.ogg` (2 s) | SoundBits, *Vox Hominis*, "Whistle Male 06 09" | A fan whistling in the stands. **It is not a referee's whistle.** |
| `Court/court-maple.jpg` (1024², tiles) | Poly Haven **wood_floor** (2K diffuse), recoloured to light maple | Under the painted court in the 2D live view (M4). |
| `Cards/foil-*.jpg` (768×1152) | **HOLOFOIL** by FRZ Designs: textures 13 (diamond), 5 (pearl), 1 (amethyst), 2 (ruby), 11 (opal), 9 (prism) | The foil layer: Pearl and the Diamond badge (Danny, Nov 21), opal and prism kept for special cards. |
| `Cards/gem-amethyst.jpg`, `gem-ruby.jpg`, `gem-sapphire.jpg` (768×1152) | **Vecteezy** low-poly backgrounds: "Purple polygonal mosaic background" (#561306), "A red background with diamonds shape" (#34817381), "Triangle poly prism background" (#34784959) | The faceted bodies for the **Amethyst** and **Ruby** tiers (Danny picked gems over foil, Nov 21); sapphire is a spare. Vecteezy free licence: credit "Vecteezy.com". |

All audio has a 90 Hz high-pass and a light hall echo so the outdoor and pub recordings sound
indoors. The beds are normalised to −26 and −20 dBFS RMS, the cheers to −18, so nothing clips.

## Still missing (not in any pack Danny has)

- A **referee's whistle** and the **shot-clock/period buzzer**: draw them in code (a pea-whistle
  trill and a square-wave buzzer) or buy SoundDogs *Basketball Sound FX*.
- ~~Sneaker squeaks, dribbles, rim and backboard hits~~: in the licensed Splice pack (run 160, below).
- A crowd **"aww"** for a home turnover (the bed dips instead), and **players shouting**.

## The licensed match-day pack (Splice; release builds only, #1070)

30 OGGs (48 kHz stereo, Vorbis q5; effects −16 LUFS, beds −23 LUFS) made from 23 Splice WAVs on Nov 22, 2026
(`claude/sound-intake-2026-11-22.md` in the project has every cut and level). They live in the private
`TouchLineDesk/hardwood-licensed-audio` repo, never here. `release.yml` checks it out with the
`LICENSED_AUDIO_TOKEN` secret and builds with `-p:LicensedAudioDir=…`, which embeds them as `Licensed.<file>`;
`CrowdMixer` uses them when `crowd-bed-1.ogg` and `crowd-bed-3.ogg` are there, else the M6 files above.

| File(s) | Cue in the game |
|---|---|
| `crowd-bed-1`, `crowd-bed-3` (`-2` spare) | the low and high beds |
| `crowd-yeah-1` / `crowd-cheer-1` / `crowd-erupt-1` | Cheer / BigCheer / Erupt (dunk, and-one, late lead change) |
| `crowd-boo-1..4`, `crowd-oh-1`, `crowd-student-1..2` | Boo, Oh, Student |
| `court-bounce-1`, `court-squeak-1..6` | dribbles while carried; cuts, drives, closeouts |
| `court-swish-1`, `court-shot-bounce-1`, `court-backboard-1` | made jumper/three/free throw; layup; dunk |
| `court-rim-1..2`, `court-backboard-2` | misses |
| `band-drumline-1..2`, `band-brass-stab-1` | before the tip and at each break; after a home dunk or late lead change |

**Run 293 (match day A1, the court's own sounds):** no new files. The same clips are placed from the game itself
(`Reactions.Court`): the dribble runs under the handler the whole time he has the ball, its tempo from his speed;
a ball nobody has (after a make, a long loose ball) bounces on the floor; squeaks come from the drawn paths (a hard stop
or a sharp cut) and from bodies landing on a rebound; each shot's sound is read from the engine's result: a make always
ends in the net (`court-swish-1`, the glass finish or the slam), now and then after a touch of the rim (`court-rim-*`
played lighter and higher, `RimIn`) or the glass on a mid-range bank; a miss never sounds the net (the rim out; the back
iron, `court-rim-*` heavier and lower, on a long one; the glass on a short one). The way in or out is a presentation pick
(a hash of the game's seed, the possession and the moment), never the engine's random stream. The referee has four
code-made whistles (`Synth.Whistles`: a long trill, a sharp blast, a lower trill and a double tweet), played in turn.
Not done: an airball (the engine has no such result; the students' "AIR-BALL" waits for A2 with the ball drawn short),
and new Splice clips (the private audio repo isn't reachable from the scheduled runs).

**Run 295 (match day A2, the student section):** no new files. The two student clips now have their own uses
(`Reactions.StudentSection`, college home side only, #1051): `crowd-student-1` (the stomp) is the "DE-FENSE" rhythm from
when the visitors set up in the half court until their trip ends (some trips in a close game, most late and close and
louder, a few when well ahead, none when well behind); `crowd-student-2` (the chant and claps) leads the eruption, greets
a timeout (with the band's hit), jeers a visitor's airball (a missed three now and then drawn short of the rim, a
presentation pick) and rises behind the basket as a visitor steps to the line. One student sound at a time; the stomp
fades when the trip ends. Still missing (no clip in the pack): a voiced "DE-FENSE" and "AIR-BALL", and organised
cheers such as "LET'S GO <school>". `tests/Hardwood.Tests/AudioFixtures/crowd-student-1..2.ogg` are stand-in sine tones
made with ffmpeg for the mixer's tests, not the licensed clips.

## Looked at and not used

- ambientCG WoodFloor068/069/070: parquet (basket weave), not court strips.
- ambientCG Metal017 (rusty), Metal048C and Metal049C (painted): they do not read as bronze,
  silver or gold. The card metals are drawn in code instead.
- Poly Haven old_wooden_floor_03: too worn for a court.

## Adding more

Danny drops a new pack into `HW\asset\<area>\`. A session with his computer linked copies only
what it needs, extends the scripts above, adds a row here and a section to
`THIRD-PARTY-NOTICES.md`, and commits the processed files only.
