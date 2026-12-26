#!/usr/bin/env python3
"""Draws the icon and writes it in the sizes Windows and Linux want. Needs GdkPixbuf with librsvg, and Pillow."""
import pathlib

import gi
from PIL import Image

gi.require_version("GdkPixbuf", "2.0")
from gi.repository import GdkPixbuf  # noqa: E402

HERE = pathlib.Path(__file__).parent
ASSETS = HERE.parent / "src/Wireinput/Assets"

# A mouse, and the line of its reports
(HERE / "wireinput.svg").write_text("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512">
  <defs>
    <linearGradient id="edge" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#00E5FF"/><stop offset="1" stop-color="#7C4DFF"/></linearGradient>
    <linearGradient id="line" gradientUnits="userSpaceOnUse" x1="56" y1="0" x2="456" y2="0"><stop offset="0" stop-color="#00E5FF"/><stop offset="1" stop-color="#7C4DFF"/></linearGradient>
  </defs>
  <rect x="20" y="20" width="472" height="472" rx="108" fill="#13131E" stroke="url(#edge)" stroke-width="12"/>
  <rect x="164" y="84" width="184" height="280" rx="92" fill="#1E1E34" stroke="#E8E8FF" stroke-width="24"/>
  <path d="M256 140V192" stroke="#00E5FF" stroke-width="26" stroke-linecap="round"/>
  <path d="M60 398H150L190 312L250 446L304 352L332 398H452" fill="none" stroke="#13131E" stroke-width="58" stroke-linejoin="round" stroke-linecap="round"/>
  <path d="M60 398H150L190 312L250 446L304 352L332 398H452" fill="none" stroke="url(#line)" stroke-width="26" stroke-linejoin="round" stroke-linecap="round"/>
</svg>
""")


def draw(size, to):
    GdkPixbuf.Pixbuf.new_from_file_at_size(str(HERE / "wireinput.svg"), size, size).savev(str(to), "png", [], [])


draw(256, ASSETS / "wireinput.png")
Image.open(ASSETS / "wireinput.png").save(ASSETS / "wireinput.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
