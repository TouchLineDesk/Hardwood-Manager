#!/usr/bin/env python3
"""Run 280 (Danny's Dec 1 note -flags): render the national flags the game shows to small PNGs.

Source: flag-icons 7.6.0 (https://github.com/lipis/flag-icons, MIT, Panayiotis Lipiridis), its 4x3 SVGs.
Only the rendered PNGs ship (src/Hardwood.Desktop/Assets/Flags/<iso>.png, 64x48); the SVGs are not committed.

    npm pack flag-icons@7.6.0 && tar xzf flag-icons-7.6.0.tgz
    python3 tools/Assets/flags.py package/flags/4x3

The ISO codes are read from src/Hardwood.Core/International/Flags.cs, so the set always matches what the game asks for.
Needs rsvg-convert (librsvg).
"""
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
CODES = ROOT / "src/Hardwood.Core/International/Flags.cs"
OUT = ROOT / "src/Hardwood.Desktop/Assets/Flags"
W, H = 64, 48


def main() -> None:
    src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path("package/flags/4x3")
    isos = sorted(set(re.findall(r'\] = "([a-z]{2})"', CODES.read_text(encoding="utf-8"))))
    OUT.mkdir(parents=True, exist_ok=True)
    for iso in isos:
        svg = src / f"{iso}.svg"
        if not svg.exists():
            sys.exit(f"missing {svg}")
        subprocess.run(["rsvg-convert", "-w", str(W), "-h", str(H), "-o", str(OUT / f"{iso}.png"), str(svg)], check=True)
    print(f"{len(isos)} flags -> {OUT}")


if __name__ == "__main__":
    main()
