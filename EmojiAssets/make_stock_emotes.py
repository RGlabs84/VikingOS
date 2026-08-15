#!/usr/bin/env python3
"""Generate VikingOS stock emote GIFs: silly dwarf/viking pixel art, 64x64, GIF89a.

Pure stdlib - this box has no Pillow. Encoder writes the most vanilla GIF subset there is:
one global colour table, no interlace, no local tables, disposal 2 + transparent index 0,
NETSCAPE2.0 infinite loop. That is the same shape as the shipped EmojiAssets/anim set.
"""
import os
import struct
import sys

SIZE = 64

# ---------------------------------------------------------------- GIF writer


def lzw_encode(indices, min_code_size):
    clear = 1 << min_code_size
    eoi = clear + 1

    out = bytearray()
    cur = 0          # bit accumulator
    nbits = 0

    code_size = min_code_size + 1
    table = {(i,): i for i in range(clear)}
    next_code = eoi + 1

    def emit(code):
        nonlocal cur, nbits, out
        cur |= code << nbits
        nbits += code_size
        while nbits >= 8:
            out.append(cur & 0xFF)
            cur >>= 8
            nbits -= 8

    emit(clear)
    w = ()
    for px in indices:
        wk = w + (px,)
        if wk in table:
            w = wk
            continue
        emit(table[w])
        if next_code < 4096:
            table[wk] = next_code
            next_code += 1
            # Decoder grows its read width one entry behind us, so grow when we pass 2^n.
            if next_code > (1 << code_size) and code_size < 12:
                code_size += 1
        else:
            emit(clear)
            table = {(i,): i for i in range(clear)}
            next_code = eoi + 1
            code_size = min_code_size + 1
        w = (px,)
    if w:
        emit(table[w])
    emit(eoi)
    if nbits:
        out.append(cur & 0xFF)
    return bytes(out)


def write_gif(path, frames, palette, delay_cs=12):
    """frames: list of SIZE*SIZE index lists. palette: list of (r,g,b); index 0 transparent."""
    n = len(palette)
    depth = max(2, (n - 1).bit_length())
    table_size = 1 << depth

    with open(path, "wb") as f:
        f.write(b"GIF89a")
        f.write(struct.pack("<HHBBB", SIZE, SIZE, 0xF0 | (depth - 1), 0, 0))
        for i in range(table_size):
            r, g, b = palette[i] if i < n else (0, 0, 0)
            f.write(bytes((r, g, b)))
        # NETSCAPE loop-forever
        f.write(b"\x21\xff\x0bNETSCAPE2.0\x03\x01\x00\x00\x00")
        for fr in frames:
            # GCE: disposal 2 (restore to background), transparency on, index 0
            f.write(b"\x21\xf9\x04")
            f.write(struct.pack("<BHB", (2 << 2) | 1, delay_cs, 0))
            f.write(b"\x00")
            # image descriptor, full frame, no local table
            f.write(struct.pack("<BHHHHB", 0x2C, 0, 0, SIZE, SIZE, 0))
            f.write(bytes((depth,)))
            data = lzw_encode(fr, depth)
            for i in range(0, len(data), 255):
                chunk = data[i:i + 255]
                f.write(bytes((len(chunk),)))
                f.write(chunk)
            f.write(b"\x00")
        f.write(b"\x3b")


# ---------------------------------------------------------------- canvas


class Canvas:
    def __init__(self):
        self.px = [0] * (SIZE * SIZE)

    def put(self, x, y, c):
        x, y = int(x), int(y)
        if 0 <= x < SIZE and 0 <= y < SIZE:
            self.px[y * SIZE + x] = c

    def rect(self, x0, y0, w, h, c):
        for y in range(int(y0), int(y0 + h)):
            for x in range(int(x0), int(x0 + w)):
                self.put(x, y, c)

    def disc(self, cx, cy, r, c):
        for y in range(int(cy - r), int(cy + r + 1)):
            for x in range(int(cx - r), int(cx + r + 1)):
                if (x - cx) ** 2 + (y - cy) ** 2 <= r * r:
                    self.put(x, y, c)

    def ellipse(self, cx, cy, rx, ry, c):
        for y in range(int(cy - ry), int(cy + ry + 1)):
            for x in range(int(cx - rx), int(cx + rx + 1)):
                if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                    self.put(x, y, c)

    def line(self, x0, y0, x1, y1, c, w=1):
        steps = int(max(abs(x1 - x0), abs(y1 - y0), 1)) * 2
        for i in range(steps + 1):
            t = i / steps
            x = x0 + (x1 - x0) * t
            y = y0 + (y1 - y0) * t
            if w <= 1:
                self.put(round(x), round(y), c)
            else:
                self.disc(x, y, w / 2, c)

    def outline(self, c_out):
        """Dark outline around every opaque region - makes shapes read on any chat background."""
        src = self.px[:]
        for y in range(SIZE):
            for x in range(SIZE):
                if src[y * SIZE + x]:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < SIZE and 0 <= ny < SIZE and src[ny * SIZE + nx] not in (0, c_out):
                        self.px[y * SIZE + x] = c_out
                        break


# palettes: index 0 transparent, 1 outline (near-black)
OUT = 1


def pal(*colors):
    return [(0, 0, 0), (24, 18, 14)] + list(colors)


# ---------------------------------------------------------------- shared parts


def dwarf_body(c, x, y, tunic, skin, beard, helm, horn, arms="down", bounce=0):
    """A chunky dwarf, feet at y. About 34 wide, 40 tall. x = centre."""
    y += bounce
    # legs / boots
    c.rect(x - 9, y - 8, 7, 8, OUT + 0 if False else tunic)
    c.rect(x + 2, y - 8, 7, 8, tunic)
    c.rect(x - 10, y - 3, 9, 3, helm)   # boots (steel colour)
    c.rect(x + 1, y - 3, 9, 3, helm)
    # tunic
    c.ellipse(x, y - 16, 13, 10, tunic)
    # arms
    if arms == "up":
        c.line(x - 11, y - 20, x - 17, y - 32, tunic, 4)
        c.line(x + 11, y - 20, x + 17, y - 32, tunic, 4)
        c.disc(x - 17, y - 33, 2.5, skin)
        c.disc(x + 17, y - 33, 2.5, skin)
    else:
        c.line(x - 11, y - 18, x - 14, y - 10, tunic, 4)
        c.line(x + 11, y - 18, x + 14, y - 10, tunic, 4)
        c.disc(x - 14, y - 9, 2.5, skin)
        c.disc(x + 14, y - 9, 2.5, skin)
    # head
    c.disc(x, y - 30, 8, skin)
    # beard - big, covers chest
    c.ellipse(x, y - 22, 9, 7, beard)
    c.ellipse(x, y - 26, 8, 4, beard)
    c.rect(x - 3, y - 27, 6, 3, skin)   # mouth gap under nose
    c.disc(x, y - 28, 2, skin)          # nose
    # eyes
    c.put(x - 3, y - 31, OUT)
    c.put(x + 3, y - 31, OUT)
    # helmet
    c.ellipse(x, y - 34, 9, 5, helm)
    c.rect(x - 9, y - 34, 18, 3, helm)
    # horns
    c.line(x - 9, y - 35, x - 14, y - 41, horn, 3)
    c.line(x + 9, y - 35, x + 14, y - 41, horn, 3)


# ---------------------------------------------------------------- emotes


def make_skol():
    """Two golden tankards clink; foam and a spark on contact."""
    GOLD, DGOLD, FOAM, SPARK = 2, 3, 4, 5
    palette = pal((212, 160, 60), (150, 105, 34), (245, 240, 225), (255, 235, 120))
    frames = []

    def mug(c, x, y, tilt):
        """tilt: +n leans the TOP n px toward +x. Drawn row by row as a parallelogram."""
        h = 14
        for row in range(h):
            shift = round(tilt * (h - 1 - row) / (h - 1))
            colour = DGOLD if row >= h - 4 else GOLD
            c.rect(x - 6 + shift, y - h + row, 13, 1, colour)
        # foam: three bumps riding the tilted rim
        top = y - h
        c.rect(x - 7 + tilt, top - 2, 15, 3, FOAM)
        for bx in (-4, 1, 6):
            c.disc(x + bx + tilt, top - 3, 2, FOAM)
        # C-handle on the outer side (away from the clink), attached to the body
        side = -1 if tilt > 0 else 1
        hx = x + side * 6 + (tilt // 2 if side > 0 else 0)
        mid = round(tilt * 0.5)
        c.rect(hx + (side * 1), y - 11 + (mid if side < 0 else 0), side * 5, 2, DGOLD)
        c.rect(hx + side * 5, y - 10, 2 * side, 6, DGOLD)
        c.rect(hx + (side * 1), y - 4, side * 5, 2, DGOLD)

    import math
    for gap, tilt, spark in ((12, 0, 0), (8, 2, 0), (4, 4, 1), (4, 4, 2), (8, 2, 0), (12, 0, 0)):
        c = Canvas()
        mug(c, 32 - gap - 7, 48, +tilt)
        mug(c, 32 + gap + 7, 48, -tilt)
        if spark:
            r = 5 if spark == 1 else 9
            for ang in range(8):
                a = ang * math.pi / 4 + (0.4 if spark == 2 else 0)
                c.line(32 + math.cos(a) * 2, 28 + math.sin(a) * 2,
                       32 + math.cos(a) * r, 28 + math.sin(a) * r, SPARK, 2)
        c.outline(OUT)
        frames.append(c.px)
    return frames, palette, 10


def make_chop():
    """An axe chops a log; chips fly."""
    WOOD, BARK, STEEL, HAFT, CHIP = 2, 3, 4, 5, 6
    palette = pal((196, 152, 96), (110, 72, 40), (200, 205, 215), (150, 105, 50), (222, 186, 128))
    frames = []

    poses = [  # (axe head cx, cy, handle angle deg-ish as end point, chips)
        (44, 14, (58, 4), 0),
        (38, 24, (56, 10), 0),
        (30, 40, (50, 22), 1),
        (30, 40, (50, 22), 2),
        (36, 26, (55, 12), 0),
        (44, 14, (58, 4), 0),
    ]
    for hx, hy, (ex, ey), chips in poses:
        c = Canvas()
        # log
        c.rect(10, 46, 44, 12, BARK)
        c.ellipse(10, 52, 4, 6, WOOD)
        if chips:
            c.line(30, 46, 27, 52, OUT)   # crack
        # handle then head
        c.line(hx, hy, ex, ey, HAFT, 3)
        c.ellipse(hx, hy, 7, 5, STEEL)
        c.rect(hx - 8, hy - 2, 6, 7, STEEL)
        if chips == 1:
            c.rect(22, 38, 3, 3, CHIP)
            c.rect(38, 40, 3, 3, CHIP)
        elif chips == 2:
            c.rect(16, 30, 4, 3, CHIP)
            c.rect(44, 32, 4, 3, CHIP)
            c.rect(24, 24, 3, 3, CHIP)
        c.outline(OUT)
        frames.append(c.px)
    return frames, palette, 10


def make_vikingdance():
    """A dwarf bounces side to side, arms up."""
    TUNIC, SKIN, BEARD, HELM, HORN = 2, 3, 4, 5, 6
    palette = pal((60, 90, 160), (232, 190, 150), (200, 90, 30), (155, 160, 170), (240, 234, 216))
    frames = []
    for dx, bounce, arms in ((-6, 0, "up"), (0, 4, "down"), (6, 0, "up"), (0, 4, "down")):
        c = Canvas()
        dwarf_body(c, 32 + dx, 60, TUNIC, SKIN, BEARD, HELM, HORN, arms=arms, bounce=bounce)
        c.outline(OUT)
        frames.append(c.px)
    return frames, palette, 14


def make_longboat():
    """A drakkar bobs across the waves."""
    HULL, SHIELD, SAILR, SAILW, SEA, PROW = 2, 3, 4, 5, 6, 7
    palette = pal((122, 82, 44), (190, 60, 50), (170, 40, 40), (235, 228, 210), (52, 96, 150), (150, 110, 60))
    frames = []
    for i in range(6):
        bob = (0, -1, -2, -2, -1, 0)[i]
        c = Canvas()
        y = 40 + bob
        # sail (striped)
        for s in range(5):
            c.rect(24 + s * 4, y - 26, 4, 20, SAILR if s % 2 == 0 else SAILW)
        c.line(22, y - 28, 46, y - 28, HULL, 2)
        c.line(34, y - 28, 34, y + 2, HULL, 2)
        # hull: wide at the rail, tapering to the keel, curling up at both ends
        for row in range(7):
            c.rect(10 + row * 2, y + row, 48 - row * 4, 1, HULL)
        c.rect(8, y - 2, 6, 3, HULL)     # stern rise
        # prow: dragon neck curling up and forward
        c.line(56, y, 59, y - 8, PROW, 3)
        c.line(59, y - 8, 56, y - 12, PROW, 3)
        c.disc(56, y - 13, 2.5, PROW)
        c.put(54, y - 13, OUT)           # eye
        # shields along the rail
        for s in range(4):
            c.disc(22 + s * 8, y + 1, 3, SHIELD)
        # sea - two rows of waves, scrolling
        off = i * 2
        for wx in range(-8, SIZE + 8, 8):
            c.ellipse(wx + off % 8, 52, 5, 3, SEA)
            c.ellipse(wx + 4 - (off % 8), 57, 6, 4, SEA)
        c.rect(0, 55, SIZE, 9, SEA)
        c.outline(OUT)
        frames.append(c.px)
    return frames, palette, 12


def make_dwarfrage():
    """Close-up dwarf face going red, steam from the helmet."""
    SKIN, RED, BEARD, HELM, STEAM = 2, 3, 4, 5, 6
    palette = pal((232, 190, 150), (225, 90, 60), (200, 90, 30), (155, 160, 170), (235, 235, 235))
    frames = []
    for i in range(6):
        hot = i in (2, 3, 4)
        shake = (-1, 1)[i % 2] if hot else 0
        c = Canvas()
        x = 32 + shake
        # beard fills the lower half
        c.ellipse(x, 50, 20, 14, BEARD)
        c.ellipse(x, 40, 17, 10, BEARD)
        # face
        c.disc(x, 32, 14, RED if hot else SKIN)
        c.rect(x - 8, 40, 16, 5, RED if hot else SKIN)
        c.disc(x, 38, 3.5, RED if hot else SKIN)   # nose
        # angry brows + eyes
        c.line(x - 10, 26, x - 3, 29, OUT, 2)
        c.line(x + 10, 26, x + 3, 29, OUT, 2)
        c.put(x - 6, 32, OUT)
        c.put(x + 6, 32, OUT)
        # helmet
        c.ellipse(x, 20, 15, 7, HELM)
        c.rect(x - 15, 20, 30, 4, HELM)
        # steam puffs
        if hot:
            r = 2 + (i - 2)
            c.disc(x - 20, 16 - (i - 2) * 3, r, STEAM)
            c.disc(x + 20, 16 - (i - 2) * 3, r, STEAM)
        c.outline(OUT)
        frames.append(c.px)
    return frames, palette, 11


def make_huzzah():
    """Helmet tossed, spins, lands back on the head."""
    TUNIC, SKIN, BEARD, HELM, HORN, SPARK = 2, 3, 4, 5, 6, 7
    palette = pal((90, 130, 70), (232, 190, 150), (150, 100, 40), (155, 160, 170), (240, 234, 216), (255, 235, 120))
    frames = []

    def base(c, arms):
        # dwarf drawn WITHOUT dwarf_body's helmet: bare head with a hair tuft, helmet drawn separately
        dwarf_body(c, 32, 60, TUNIC, SKIN, BEARD, HELM, HORN, arms=arms)
        c.ellipse(32, 26, 9, 6, SKIN)     # erase the built-in helmet band
        c.ellipse(32, 24, 6, 3, BEARD)    # hair tuft

    def helmet(c, cx, cy, flip):
        c.ellipse(cx, cy, 9, 5, HELM)
        c.rect(cx - 9, cy if not flip else cy - 3, 18, 3, HELM)
        s = -1 if flip else 1
        c.line(cx - 9, cy - s, cx - 14, cy - s * 6, HORN, 3)
        c.line(cx + 9, cy - s, cx + 14, cy - s * 6, HORN, 3)

    # throw: arms up holding it, then it flies while the arms drop, caught again on the way down
    path = [(24, False, "up", False), (13, False, "down", False), (6, True, "down", True),
            (13, False, "down", False), (24, False, "up", False)]
    for hy, flip, arms, spark in path:
        c = Canvas()
        base(c, arms)
        helmet(c, 32, hy, flip)
        if spark:
            c.rect(12, 8, 2, 2, SPARK)
            c.rect(50, 12, 2, 2, SPARK)
            c.rect(31, 1, 2, 2, SPARK)
        c.outline(OUT)
        frames.append(c.px)
    # final: helmet seated, arms up in triumph
    c = Canvas()
    dwarf_body(c, 32, 60, TUNIC, SKIN, BEARD, HELM, HORN, arms="up")
    c.outline(OUT)
    frames.append(c.px)
    return frames, palette, 12


EMOTES = {
    "skol": make_skol,
    "chop": make_chop,
    "vikingdance": make_vikingdance,
    "longboat": make_longboat,
    "dwarfrage": make_dwarfrage,
    "huzzah": make_huzzah,
}


def main(outdir):
    os.makedirs(outdir, exist_ok=True)
    for name, fn in EMOTES.items():
        frames, palette, delay = fn()
        path = os.path.join(outdir, name + ".gif")
        write_gif(path, frames, palette, delay)
        print(f"{name}.gif  {len(frames)} frames  {os.path.getsize(path)} bytes")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "stock_out")
