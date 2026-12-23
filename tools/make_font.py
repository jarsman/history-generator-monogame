#!/usr/bin/env python3
"""Makes assets/fonts/NotoSansSC-Regular.ttf, the one font of the game.

The full font is 17.8 MB. This keeps one weight, the Latin letters, every
character of our own texts, and the 3,755 most common Chinese characters, so
that most new texts need no new font.

    pip install fonttools
    python3 tools/make_font.py "NotoSansSC[wght].ttf"

The source is https://github.com/google/fonts/tree/main/ofl/notosanssc
"""
import pathlib
import sys

from fontTools.subset import Options, Subsetter
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
LATIN = [*range(0x20, 0x7F), *range(0xA0, 0x180), *range(0x2010, 0x2027), 0x2030, 0x2032, 0x2033, 0x20AC, 0x2122, 0x2212, 0x2605]
CHINESE_SIGNS = [*range(0x3000, 0x3018), *range(0xFF01, 0xFF5F)]


def common_chinese():
    """The first level of GB 2312, which is ordered by how common a character is."""
    for row in range(0xB0, 0xD8):
        for column in range(0xA1, 0xFF):
            try:
                yield ord(bytes([row, column]).decode("gb2312"))
            except UnicodeDecodeError:
                pass  # five places at the end are empty


def main():
    ours = {ord(c) for po in (ROOT / "locale").glob("*.po") for c in po.read_text(encoding="utf-8")}
    font = instantiateVariableFont(TTFont(sys.argv[1]), {"wght": 400})
    options = Options()
    options.layout_features = []  # the game draws one character after the other
    options.hinting = False
    subsetter = Subsetter(options)
    subsetter.populate(unicodes={*LATIN, *CHINESE_SIGNS, *common_chinese(), *ours})
    subsetter.subset(font)
    target = ROOT / "assets/fonts/NotoSansSC-Regular.ttf"
    font.save(target)
    print(f"{target}: {len(font.getBestCmap())} characters, {target.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
