"""
Good Soup Steam achievement icons.

Each ending's own illustration is cropped to a square, shrunk to a small pixel grid, snapped to the game's
101-colour palette (the same one the rooms were tuned toward), given a dark pixel frame, and scaled up with
hard pixel edges to 256 x 256. ALL_STAR has no illustration, so it is drawn here: a gold star on the title
screen's pink. Every icon also gets a "locked" version (greyed and dimmed) for Steam's unachieved state.

Usage: python make_icons.py <stage: crops|icons> <grid size>
"""
import colorsys, os, subprocess, sys, zlib, struct, math

HERE = os.path.dirname(os.path.abspath(__file__))
ART = r"C:\Users\rawkd\OneDrive - The Ohio State University\Documents\GitHub\Algebra\GhostGame\Assets\Resources\Not_Pixelated"
OUT = sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, "out")

# achievement id -> (artwork number, crop x, crop y, crop size) in the 1920 x 1080 source
ICONS = {
    "GOOD_SOUP":             (500, 600, 0, 1080),
    "ACADEMIC_WEAPON":       (502, 330, 0, 1080),
    "KICKED_OUT_OF_COLLEGE": (503, 560, 0, 1080),
    "GOOD_ENDING":           (504, 730, 0, 900),
    "BAD_ENDING":            (505, 500, 80, 1000),
    "PARANOID":              (506, 450, 80, 1000),
    "FAR_CRY":               (507, 300, 80, 1000),
    "MID_SOUP":              (508, 540, 80, 1000),
    "BURNT_DOWN":            (509, 700, 0, 1080),
    "LOCKED_OUT":            (510, 560, 0, 1080),
    "TOUCH_GRASS":           (511, 200, 80, 1000),
}

# ---------------------------------------------------------------- palette (same recipe as the room palette)
def lerp_hue(h, target, amt):
    d = ((target - h + 180) % 360) - 180
    return (h + d * amt) % 360

def build_palette():
    ramps = [('wood', 25, .68), ('skin', 18, .50), ('red', 356, .72), ('pink', 335, .42), ('yellow', 46, .62),
             ('green', 105, .45), ('teal', 176, .50), ('blue', 214, .62), ('violet', 266, .46),
             ('lavender', 252, .20), ('grey', 35, .07)]
    pal = []
    for name, h, s0 in ramps:
        for i in range(9):
            t = i / 8
            v = 0.24 + 0.69 * (t ** 0.85)
            s = min(1.0, s0 * (1.20 - 0.80 * (t ** 1.7)))
            hh = lerp_hue(h, 268, (0.5 - t) * 2 * 0.26) if t < 0.5 else lerp_hue(h, 48, (t - 0.5) * 2 * 0.12)
            pal.append(colorsys.hsv_to_rgb(hh / 360, s, v))
    pal.append((0.13, 0.10, 0.19))
    pal.append((0.955, 0.935, 0.885))
    return pal

def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def oklab(rgb):
    r, g, b = [lin(c) for c in rgb]
    l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b
    m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b
    s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b
    l, m, s = l ** (1 / 3), m ** (1 / 3), s ** (1 / 3)
    return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s)

PAL = build_palette()
PLAB = [oklab(c) for c in PAL]
OUTLINE = PAL[99]            # the palette's near-black violet
CHROMA_WEIGHT = 1.6

def nearest(rgb, pal=PAL, plab=PLAB):
    L, a, b = oklab(rgb)
    best, bd = 0, 1e9
    for i, (pl, pa, pb) in enumerate(plab):
        d = (L - pl) ** 2 + CHROMA_WEIGHT * ((a - pa) ** 2 + (b - pb) ** 2)
        if d < bd:
            bd, best = d, i
    return pal[best]

GREYS = [c for c in PAL[90:99]] + [PAL[99]]
GLAB = [oklab(c) for c in GREYS]

# ---------------------------------------------------------------- png io
def read_png(path):
    d = open(path, 'rb').read()
    pos, idat = 8, b''
    while pos < len(d):
        n, t = struct.unpack('>I4s', d[pos:pos + 8])
        body = d[pos + 8:pos + 8 + n]
        pos += 12 + n
        if t == b'IHDR':
            w, h, bd, ct = struct.unpack('>IIBB', body[:10])
        elif t == b'IDAT':
            idat += body
    ch = {2: 3, 6: 4, 0: 1, 4: 2}[ct]
    raw = zlib.decompress(idat)
    stride = w * ch
    out, prev, p = [], bytearray(stride), 0
    for y in range(h):
        f = raw[p]
        line = bytearray(raw[p + 1:p + 1 + stride])
        p += 1 + stride
        for i in range(stride):
            a = line[i - ch] if i >= ch else 0
            b = prev[i]
            c = prev[i - ch] if i >= ch else 0
            if f == 1: line[i] = (line[i] + a) & 255
            elif f == 2: line[i] = (line[i] + b) & 255
            elif f == 3: line[i] = (line[i] + ((a + b) >> 1)) & 255
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                pr = a if pa <= pb and pa <= pc else (b if pb <= pc else c)
                line[i] = (line[i] + pr) & 255
        out.append(line)
        prev = line
    return [[tuple(r[x * ch + k] / 255 for k in range(3)) for x in range(w)] for r in out]

def write_png(path, grid, scale):
    h, w = len(grid), len(grid[0])
    rows = []
    for y in range(h):
        row = bytearray()
        for x in range(w):
            row += bytes(int(round(max(0, min(1, v)) * 255)) for v in grid[y][x]) * scale
        rows += [bytes(row)] * scale
    def chunk(t, b):
        return struct.pack('>I', len(b)) + t + b + struct.pack('>I', zlib.crc32(t + b) & 0xffffffff)
    raw = b''.join(b'\x00' + r for r in rows)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w * scale, h * scale, 8, 2, 0, 0, 0))
                           + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))

# ---------------------------------------------------------------- image steps
def framed(inner, n):
    """Picture inside a one-cell dark frame with its corners knocked off, like the game's bubbles."""
    g = [[OUTLINE] * n for _ in range(n)]
    for y in range(len(inner)):
        for x in range(len(inner)):
            g[y + 1][x + 1] = inner[y][x]
    # rounded corners: the corner cell and its inner neighbour become frame
    for cy, cx, dy, dx in ((1, 1, 1, 1), (1, n - 2, 1, -1), (n - 2, 1, -1, 1), (n - 2, n - 2, -1, -1)):
        g[cy][cx] = OUTLINE
    return g

def clean_specks(g):
    """Pixel-art tidy-up: a lone pixel whose four neighbours all agree on one colour takes that colour."""
    h, w = len(g), len(g[0])
    out = [row[:] for row in g]
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            n = [g[y - 1][x], g[y + 1][x], g[y][x - 1], g[y][x + 1]]
            if n.count(n[0]) == 4 and g[y][x] != n[0]:
                out[y][x] = n[0]
    return out

def boost(rgb, sat=1.15, val=1.04):
    h, s, v = colorsys.rgb_to_hsv(*rgb)
    return colorsys.hsv_to_rgb(h, min(1, s * sat), min(1, v * val))

def locked(g):
    """Steam's not-yet-earned look: no colour, lower contrast, darker, kept to the palette's greys."""
    out = []
    for row in g:
        r2 = []
        for c in row:
            if c == OUTLINE:
                r2.append(OUTLINE)
                continue
            L = 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]
            L = 0.16 + L * 0.42
            best, bd = GREYS[0], 1e9
            lab = oklab((L, L, L))
            for col, gl in zip(GREYS, GLAB):
                d = (lab[0] - gl[0]) ** 2
                if d < bd:
                    bd, best = d, col
            r2.append(best)
        out.append(r2)
    return out

def star_icon(n):
    """ALL_STAR: a gold star with a dark outline and a couple of sparkles, on the title screen's pink."""
    inner = n - 2
    pink_a, pink_b = (0.78, 0.61, 0.78), (0.86, 0.70, 0.84)
    gold, gold_hi, gold_lo = nearest((0.98, 0.80, 0.30)), nearest((1.0, 0.93, 0.62)), nearest((0.85, 0.58, 0.18))
    cx = cy = (inner - 1) / 2
    R, r = inner * 0.44, inner * 0.19
    pts = []
    for i in range(10):
        ang = -math.pi / 2 + i * math.pi / 5
        rad = R if i % 2 == 0 else r
        pts.append((cx + rad * math.cos(ang), cy + 0.5 + rad * math.sin(ang)))

    def inside(px, py):
        c = False
        j = len(pts) - 1
        for i in range(len(pts)):
            xi, yi = pts[i]
            xj, yj = pts[j]
            if (yi > py) != (yj > py) and px < (xj - xi) * (py - yi) / (yj - yi) + xi:
                c = not c
            j = i
        return c

    g = []
    for y in range(inner):
        row = []
        for x in range(inner):
            # soft diagonal bands of the title pink
            row.append(nearest(pink_b if ((x + y) // max(2, inner // 8)) % 2 == 0 else pink_a))
        g.append(row)
    mask = [[inside(x, y) for x in range(inner)] for y in range(inner)]
    for y in range(inner):
        for x in range(inner):
            if mask[y][x]:
                # lit from the top left
                g[y][x] = gold_hi if (x - cx) + (y - cy) < -inner * 0.18 else (gold_lo if (x - cx) + (y - cy) > inner * 0.16 else gold)
            elif any(0 <= y + dy < inner and 0 <= x + dx < inner and mask[y + dy][x + dx]
                     for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1))):
                g[y][x] = OUTLINE
    white = PAL[100]
    for sx, sy in ((0.16, 0.18), (0.84, 0.78), (0.80, 0.16)):
        x, y = int(sx * inner), int(sy * inner)
        for dx, dy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
            if 0 <= x + dx < inner and 0 <= y + dy < inner and not mask[y + dy][x + dx]:
                g[y + dy][x + dx] = white
    return framed(g, n)

# ---------------------------------------------------------------- main
def main():
    stage, n = sys.argv[1], int(sys.argv[2])
    os.makedirs(OUT, exist_ok=True)
    crops = os.path.join(HERE, "crops%d" % n)
    if stage == "crops":
        os.makedirs(crops, exist_ok=True)
        with open(os.path.join(HERE, "jobs%d.txt" % n), "w") as f:
            for name, (art, x, y, s) in ICONS.items():
                f.write("%s|%d|%d|%d|%s|%d\n" % (os.path.join(ART, "Untitled_Artwork_%d.png" % art), x, y, s,
                                                 os.path.join(crops, name + ".png"), n - 2))
        return
    scale = 256 // n
    for name in ICONS:
        src = read_png(os.path.join(crops, name + ".png"))
        q = [[nearest(boost(c)) for c in row] for row in src]
        g = framed(clean_specks(q), n)
        write_png(os.path.join(OUT, name + ".png"), g, scale)
        write_png(os.path.join(OUT, name + "_locked.png"), locked(g), scale)
    g = star_icon(n)
    write_png(os.path.join(OUT, "ALL_STAR.png"), g, scale)
    write_png(os.path.join(OUT, "ALL_STAR_locked.png"), locked(g), scale)

main()
