# Third-party notices

## Lucide icons (src/Hardwood.Desktop/Controls/IconData.cs)

Line icons from Lucide v0.460.0 (https://lucide.dev), also hosted on Streamline as "Lucide Line".

```
ISC License

Copyright (c) for portions of Lucide are held by Cole Bemis 2013-2022 as part of Feather (MIT). All other copyright (c) for Lucide are held by Lucide Contributors 2022.

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
```

## National flags (src/Hardwood.Desktop/Assets/Flags)

Flags from flag-icons 7.6.0 (https://github.com/lipis/flag-icons), the 4x3 SVGs, rendered to 64x48 PNG by `tools/Assets/flags.py`.
Only the PNGs ship; the SVG sources are not in the repository.

```
The MIT License (MIT)

Copyright (c) 2013 Panayiotis Lipiridis

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Broadcast renders (src/Hardwood.Desktop/Assets/Broadcast)

Pre-rendered frames built by `tools/Render/` with Blender 5.1 (the `bpy` module, run headless). Only the rendered frames (JPEG, and a PNG tint mask) ship;
no model, texture or add-on file is in the repository or the release.

| Frame | Made with | Licence |
|---|---|---|
| `draft-stage.jpg` (the HSN draft-night stage) | The stage, screen, side boards, podium and lecterns are modelled in code (`tools/Render/draft_stage.py`); since run 510 the stage is empty (no rendered people). Lettering uses **Anton** (SIL Open Font License 1.1). The screen, the side board, the crest cards, the clock and the name plate are drawn by the game. | Rendered with Blender (`bpy`, a build tool only, not distributed). |

## Crowd audio (src/Hardwood.Desktop/Assets/Audio/Crowd)

Trimmed, layered and re-encoded excerpts from the **Sonniss #GameAudioGDC 2026 bundle** (https://sonniss.com), used under the Sonniss #GameAudioGDC Bundle Licensing Agreement (`docs/licences/sonniss-gameaudiogdc-license.pdf`): royalty-free use and modification in the licensee's projects, no attribution required, the sounds may not be sold as they come, and they may not be used to train AI. Credited anyway:

| File | Source recordings |
|---|---|
| `crowd-bed-low.ogg` | Sonik Sound Library, *Spanish Wallas* (KS014) |
| `crowd-bed-high.ogg` | Jake Fielding, *British Walla and Crowd* (#14); Sonik Sound Library, *Spanish Wallas* (KS014) |
| `crowd-cheer-1.ogg`, `crowd-cheer-2.ogg`, `crowd-cheer-3.ogg`, `crowd-applause.ogg` | Sonik Sound Library, *Spanish Crowds* (KS015) |
| `crowd-fan-whistle.ogg` | SoundBits, *Vox Hominis – Human Effort Voices* |

How they were made: `tools/Assets/audio.py`.

## Match-day audio: crowd, court and band (release builds only)

The release build embeds 30 processed OGGs from **Splice Sounds** (https://splice.com), bought on Danny's Splice account on Nov 22, 2026 and used under the Splice Sounds licence, which covers sounds inside a game. They are not in this repository (they live in a private repo, fetched by the release workflow), and builds without them play the crowd above. The source files carry their packs' prefixes (FF_, BRS_, FNF_OS_, KSHMR_, OSS_, MCS_ and S08SP). The per-file list (source, cut, loudness) is in the private repo's `manifest.csv`.

## Court floor (src/Hardwood.Desktop/Assets/Court)

`court-maple.jpg` is the **Poly Haven wood_floor** diffuse texture (https://polyhaven.com/a/wood_floor, 2K), scaled to 1024 px and recoloured to light maple by `tools/Assets/images.py`. Poly Haven assets are CC0 1.0.

## Card foils (src/Hardwood.Desktop/Assets/Cards)

`foil-*.jpg` are cropped and scaled copies of six textures from **HOLOFOIL** by FRZ Designs (https://takoizu.gumroad.com/l/holofoil), which the pack states are free for personal and commercial use. Made by `tools/Assets/images.py`.

## Card gem bodies (src/Hardwood.Desktop/Assets/Cards/gem-*.jpg)

Cropped and scaled copies of three low-poly backgrounds from **Vecteezy** (https://www.vecteezy.com): "Purple polygonal mosaic background" (#561306), "A red background with diamonds shape" (#34817381) and "Triangle poly prism background" (#34784959). Made by `tools/Assets/images.py`. Downloaded under Vecteezy's licence; under the Free licence the attribution "Vecteezy.com" is required, and the game shows it on its credits line as well as here.

## Audio libraries (src/Hardwood.Desktop/Audio)

The live game's sound (run 153) plays through two MIT-licensed libraries, used as NuGet packages:

- **NAudio** 2.2.1 (`NAudio.Core`, `NAudio.WinMM`), Copyright 2020 Mark Heath, MIT licence: https://github.com/naudio/NAudio
- **NVorbis** 0.10.5, Copyright (c) 2020 Andrew Ward, MIT licence: https://github.com/NVorbis/NVorbis

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions: The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software. THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

The period buzzer and the referee's whistle are synthesised in code (`Synth.cs`); no recording is used for them.

## Studio-show voices (the optional voice pack; not in the game zip)

The voice pack (`HardwoodManager-VoicePack-v1-win-x64.zip`, its own `voicepack-v1` release, built by
`.github/workflows/voice-pack.yml`) carries Kokoro-82M v1.0 (Apache-2.0), MisakiSharp 2.2.0 (Apache-2.0) and
Microsoft.ML.OnnxRuntime 1.20.1 (MIT), with its own notices file (`tools/Voice/VOICE-PACK-NOTICES.md`). None of them is
in this repository or in the game zip; the model files are downloaded by the workflow and checked against
`tools/Voice/pin.json`.

## Barlow Condensed and Big Shoulders Display (src/Hardwood.Desktop/Assets/Fonts)

`BarlowC-800.ttf` (Barlow Condensed ExtraBold, by Jeremy Tribby) and `BigShoulders-900.ttf` (Big Shoulders Display Black, by Patric King):
latin subsets from the @fontsource npm packages, converted from woff to ttf. The player cards and the March bracket use them. Licensed under
the SIL Open Font License 1.1 (https://openfontlicense.org).

## Anton (src/Hardwood.Desktop/Assets/Fonts/Anton-400.ttf)

The broadcast package's headline face (run 509). Anton Regular 2.116, from Google Fonts' `ofl/anton/Anton-Regular.ttf`,
subset to Latin with its extended ranges (run 526, fontTools: names such as Jokić, Dončić and Şengün; before that the basic
latin subset). Copyright 2020 The Anton Project Authors
(https://github.com/googlefonts/AntonFont). Licensed under the SIL Open Font License 1.1 (https://openfontlicense.org).

## The outlines of the fifty states (src/Hardwood.Core/Presentation/StateShapes.cs)

The state outlines in the wood of some pixel floors (visual run V22). Made from the U.S. Census Bureau's cartographic boundary files (2017 edition,
public domain) as carried by the npm package us-atlas 3.0.1 (https://github.com/topojson/us-atlas, Copyright 2013-2019 Michael Bostock, ISC licence),
simplified and rounded to a 100-step grid.

> Permission to use, copy, modify, and/or distribute this software for any purpose with or without fee is hereby granted, provided that the above copyright notice and this permission notice appear in all copies. THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
