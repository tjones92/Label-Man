"""Set the printed matter in the office: clipping, trade paper, cheque, typed sheet, handbill, notes and clock dial.

Usage, from the repo root: python Art/Office/make_prints.py   (needs Pillow and numpy)
build_office.py packs the PNGs from Art/Office/prints into the model.
"""
from pathlib import Path
from random import Random
import math

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

here = Path(__file__).resolve().parent
fonts = here.parents[1] / "UI/Fonts"
out = here / "prints"
INK = (44, 38, 33)

STORY = (
    "Small labels crowded the singles field again this week as pressing plants reported full schedules through the quarter. "
    "Operators say the seven-inch disc now takes the bulk of every location. One jobber counted forty new titles on his "
    "counter Monday and had room for nine. Dealers want guaranteed returns before they will stock an unknown name, and the "
    "independents have little choice but to grant them. Distributors in the river towns ask for thirty days and pay in ninety. "
    "Station men report heavy mail on ballads, light mail on instrumentals. A two-man firm working out of a rented office "
    "moved eleven thousand copies in one city on the strength of a single night program, then waited all summer for its money. "
    "Pressing costs are steady. Sleeves are up a fraction. Freight is the complaint heard most often. "
).split()


def font(name, size, weight=None):
    f = ImageFont.truetype(str(fonts / name), size)
    if weight:
        f.set_variation_by_axes([weight])
    return f


def stock(w, h, rgb, seed, foxing=.5):
    """Pulp, a yellowed margin and a little foxing."""
    r = np.random.default_rng(seed)
    def cloud(n, m):
        return np.asarray(Image.fromarray((r.random((m, n))*255).astype("uint8")).resize((w, h), Image.BICUBIC), dtype=float)/255 - .5
    y, x = np.mgrid[0:h, 0:w]
    edge = np.minimum.reduce((x, y, w-1-x, h-1-y))/min(w, h)
    tone = 1 + .035*cloud(9, 6) + .025*cloud(60, 40) + .035*(r.random((h, w))-.5) - .10*np.exp(-edge/.035)
    age = foxing*np.clip(cloud(22, 14)-.30, 0, 1)[..., None]*np.array([.4, .8, 1.3])
    return Image.fromarray((np.clip(np.array(rgb)*tone[..., None]*(1-age), 0, 255)).astype("uint8"))


def printed(paper, ink, seed, strength=.93):
    """Lay an ink plate (white = ink) on paper with the slight mottle of letterpress."""
    r = np.random.default_rng(seed)
    plate = np.asarray(ink.convert("RGBA"), dtype=float)
    alpha = plate[..., 3:]/255*strength*(.88 + .12*r.random(plate.shape[:2]))[..., None]
    base = np.asarray(paper, dtype=float)
    return Image.fromarray((base*(1-alpha) + base*plate[..., :3]/255*alpha).astype("uint8"))


def plate(w, h):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def column(d, x, y, width, bottom, f, start, leading, ink=INK):
    """Justified body copy, starting part-way through the story."""
    i = start
    while y + leading <= bottom:
        line, total = [], 0
        while total + d.textlength(STORY[i % len(STORY)], f) + len(line)*f.size*.25 <= width:
            line.append(STORY[i % len(STORY)])
            total += d.textlength(line[-1], f)
            i += 1
        last = line[-1].endswith(".") and i % 5 == 0
        gap = f.size*.28 if last or len(line) < 2 else (width-total)/(len(line)-1)
        cx = x
        for word in line:
            d.text((cx, y), word, ink, f)
            cx += d.textlength(word, f) + gap
        y += leading
    return i


def headline(d, x, y, width, lines, name, size, ink=INK, weight=None, leading=1.02):
    for line in lines:
        s = size
        while d.textlength(line, font(name, s, weight)) > width:
            s -= 1
        f = font(name, s, weight)
        d.text((x + (width-d.textlength(line, f))/2, y), line, ink, f)
        y += s*leading
    return y


def halftone(grey, cell=5):
    """A 45-degree newspaper screen."""
    g = np.asarray(grey, dtype=float)/255
    y, x = np.mgrid[0:g.shape[0], 0:g.shape[1]]
    a = math.pi/4
    u, v = (x*math.cos(a)+y*math.sin(a))/cell*math.pi, (y*math.cos(a)-x*math.sin(a))/cell*math.pi
    dots = .5 + .25*(np.cos(2*u)+np.cos(2*v))
    return Image.fromarray((np.clip((g-dots)*3.2+.5, 0, 1)*255).astype("uint8"))


def record_photo(w, h, radius, center, label=.37):
    """A press photograph of a disc against a studio sweep. The label is blank: the game prints the player's own there."""
    s = 2
    y, x = np.mgrid[0:h*s, 0:w*s]/s
    dx, dy = x-center[0], y-center[1]
    r, a = np.hypot(dx, dy), np.arctan2(dy, dx)
    g = .60 - .20*(y/h) + .08*(x/w)
    shadow = np.clip(1-(np.hypot(dx-9, dy-13)-radius)/26, 0, 1)
    g *= 1-.55*shadow
    sheen = np.abs(np.cos(a+.72))**26*.42 + np.abs(np.cos(a-.95))**60*.20
    vinyl = .085 + .035*np.sin(r*2.1) + sheen*(.75+.25*np.sin(r*1.3))
    for band in (.56, .67, .77, .88):
        vinyl += .11*np.exp(-((r/radius-band)/.006)**2)
    vinyl[r > radius*.965] += .10
    g = np.where(r < radius, vinyl, g)
    g = np.where(r < radius*label, .84 - .06*(dy/radius), g)
    g = np.where(np.abs(r-radius*(label-.025)) < 1.1, .55, g)
    g = np.where(r < radius*.030, .12, g)
    return Image.fromarray((np.clip(g, 0, 1)*255).astype("uint8")).resize((w, h), Image.LANCZOS)


def clipping():
    w, h = 1536, 824
    mat = stock(w, h, (214, 200, 170), 3, .2)
    x0, y0, x1, y1 = 54, 46, w-54, h-46
    sheet = stock(x1-x0, y1-y0, (205, 184, 143), 4, .9)
    # A bevelled mat window: pale core on two sides, shade on the others.
    ImageDraw.Draw(mat).rectangle((x0-7, y0-7, x1+6, y1+6), fill=(236, 228, 208))
    ImageDraw.Draw(mat).line((x0-7, y1+6, x0-7, y0-7, x1+6, y0-7), fill=(158, 144, 116), width=4)
    ink, d = plate(*sheet.size)
    body = font("Gelasio.ttf", 17)
    left, right = 28, 1096
    y = headline(d, left, 18, 344, ("THE LITTLE RECORD", "WITH THE BIG HOLE"), "AbrilFatface-Regular.ttf", 48)
    d.line((left, y+10, left+344, y+10), INK, 2)
    d.text((left+38, y+15), "Independents take the singles trade", INK, font("Gelasio-Italic.ttf", 18))
    n = column(d, left, y+48, 164, 708, body, 0, 20)
    n = column(d, left+180, y+48, 164, 708, body, n, 20)
    y = headline(d, right, 22, 304, ("PLANTS RUN NIGHTS",), "LibreFranklin.ttf", 40, weight=800)
    n = column(d, right, y+18, 144, 400, body, n, 20)
    n = column(d, right+160, y+18, 144, 400, body, n, 20)
    d.line((right, 418, right+304, 418), INK, 2)
    y = headline(d, right, 428, 304, ("Dealers Ask", "Longer Terms"), "Gelasio.ttf", 38)
    n = column(d, right, y+14, 144, 708, body, n, 20)
    column(d, right+160, y+14, 144, 708, body, n, 20)
    # The disc's centre and label radius are registered to PaintedRecordLabels.WallCentre.
    px, py, pw, ph = 392, 26, 684, 666
    centre = (.574*w-x0-px, .511*h-y0-py)
    dots = halftone(record_photo(pw, ph, 232, centre, .45))
    photo = Image.new("RGBA", (pw, ph), (*INK, 0))
    photo.putalpha(ImageChops.invert(dots))
    ink.alpha_composite(photo, (px, py))
    d.text((px, py+ph+7), "A seven-inch single, shown nearly full size. Operators reorder them by the gross.", INK, font("Gelasio-Italic.ttf", 17))
    sheet = printed(sheet, ink, 5).filter(ImageFilter.GaussianBlur(.5))
    fold = ImageDraw.Draw(sheet, "RGBA")
    fold.line((0, 372, x1-x0, 370), fill=(120, 96, 62, 60), width=3)
    fold.line((0, 375, x1-x0, 373), fill=(245, 230, 196, 70), width=2)
    mat.paste(sheet, (x0, y0))
    mat.save(out / "clipping.png")


def trade_paper():
    w, h = 1536, 1056
    ink, d = plate(w, h)
    headline(d, 60, 20, w-120, ("THE RECORD TRADE",), "Bevan-Regular.ttf", 142, (122, 34, 26))
    d.line((40, 206, w-40, 206), INK, 5)
    small = font("LibreFranklin.ttf", 22, 600)
    for x, text, anchor in ((48, "THE MUSIC AND COIN MACHINE WEEKLY", "la"), (w/2, "SINGLES  ·  ALBUMS  ·  LOCATIONS", "ma"),
                            (w-48, "THIRTY-FIVE CENTS", "ra")):
        d.text((x, 214), text, INK, small, anchor=anchor)
    d.line((40, 246, w-40, 246), INK, 2)
    headline(d, 40, 258, 960, ("SINGLES SCRAMBLE", "PACKS THE PLANTS"), "LibreFranklin.ttf", 118, weight=850, leading=.98)
    f, x, n = font("Gelasio.ttf", 21), 40, 0
    for _ in range(4):
        n = column(d, x, 512, 222, h-24, f, n, 25)
        x += 246
    d.line((1016, 258, 1016, h-24), INK, 2)
    dots = halftone(record_photo(470, 420, 178, (238, 212)))
    photo = Image.new("RGBA", (470, 420), (*INK, 0))
    photo.putalpha(ImageChops.invert(dots))
    ink.alpha_composite(photo, (1030, 260))
    y = headline(d, 1030, 694, 470, ("Night Programs", "Break New Names"), "Gelasio.ttf", 52)
    n = column(d, 1030, y+16, 222, h-24, f, n, 25)
    column(d, 1276, y+16, 222, h-24, f, n, 25)
    printed(stock(w, h, (184, 171, 141), 11, .3), ink, 12).save(out / "trade_paper.png")


def cheque():
    w, h = 1280, 658
    r = np.random.default_rng(7)
    base = np.asarray(stock(w, h, (176, 183, 160), 21, .1), dtype=float)
    # Safety paper: a fine wavy tint across the whole form.
    y, x = np.mgrid[0:h, 0:w]
    wave = .5+.5*np.sin((y+5*np.sin(x/23))*math.tau/9)
    base *= (1-.055*wave)[..., None]
    ink, d = plate(w, h)
    green = (38, 66, 54)
    d.rectangle((26, 24, w-26, h-24), outline=green, width=4)
    d.rectangle((35, 33, w-35, h-33), outline=green, width=1)
    d.text((68, 58), "MERCHANTS & RIVER BANK", green, font("Bevan-Regular.ttf", 42))
    d.text((70, 116), "COMMERCIAL ACCOUNTS", green, font("LibreFranklin.ttf", 21, 600))
    script, label = font("Gelasio-Italic.ttf", 27), font("LibreFranklin.ttf", 19, 600)
    d.text((1012, 58), "No.", green, script)
    d.text((1064, 50), "1046", (142, 40, 32), font("CourierPrime-Bold.ttf", 44))
    d.text((790, 150), "Date", green, script)
    d.line((850, 180, 1210, 180), green, 2)
    d.text((68, 238), "Pay to the", green, script)
    d.text((68, 268), "order of", green, script)
    d.line((196, 298, 930, 298), green, 2)
    d.rectangle((968, 244, 1212, 302), outline=green, width=2)
    d.text((940, 250), "$", green, font("Gelasio.ttf", 40))
    d.line((68, 390, 1064, 390), green, 2)
    d.text((1078, 364), "Dollars", green, script)
    d.line((740, 540, 1212, 540), green, 2)
    d.text((880, 546), "AUTHORIZED SIGNATURE", green, label)
    d.text((68, 470), "For", green, script)
    d.line((118, 500, 520, 500), green, 2)
    d.text((70, 566), "|:0460|:  0212  118  3007", INK, font("CourierPrime-Bold.ttf", 34))
    printed(Image.fromarray(np.clip(base, 0, 255).astype("uint8")), ink, 22).save(out / "cheque.png")


def typed_sheet():
    w, h = 1184, 560
    ink, d = plate(w, h)
    f, r = font("SpecialElite-Regular.ttf", 40), Random(8)

    def typed(x, y, text):
        for c in text:
            d.text((x, y+r.uniform(-1.6, 1.6)), c, (40, 38, 44, r.randint(200, 255)), f)
            x += 24
    typed(412, 48, "SESSION REPORT")
    typed(412, 74, "______________")
    typed(92, 150, "ARTIST")
    typed(92, 206, "STUDIO                 ENGINEER")
    typed(92, 290, "MATRIX    TITLE           TAKE   TIME")
    typed(92, 316, "-------------------------------------")
    typed(92, 372, "A-101-1                    7     2:21")
    typed(92, 428, "A-101-2                    4     2:34")
    typed(92, 484, "A-102-1")
    printed(stock(w, h, (196, 188, 167), 31, .1), ink, 32).save(out / "typed_sheet.png")


def wall_pieces():
    # One atlas for the cork board: handbill in the left half, four notes in the right.
    w, h = 1024, 704
    atlas = Image.new("RGB", (w, h), (205, 190, 155))
    ink, d = plate(500, 690)
    headline(d, 24, 18, 452, ("DANCE!",), "AlfaSlabOne-Regular.ttf", 118, (150, 38, 28))
    headline(d, 24, 166, 452, ("SATURDAY NIGHT",), "AlfaSlabOne-Regular.ttf", 58)
    d.rectangle((24, 246, 476, 466), fill=INK)
    for i, x in enumerate((110, 204, 300, 392)):   # four players on a bandstand
        d.ellipse((x-20, 288, x+20, 332), fill=(196, 180, 148))
        d.rounded_rectangle((x-34, 336, x+34, 466), 14, fill=(150, 136, 110) if i % 2 else (112, 100, 82))
        d.line((x-40, 404-i*7, x+46, 372+i*5), fill=(214, 198, 164), width=7)
    headline(d, 24, 480, 452, ("THE FOUR COMETAIRES",), "AlfaSlabOne-Regular.ttf", 46, (150, 38, 28))
    headline(d, 24, 540, 452, ("AND THEIR GUITARS",), "LibreFranklin.ttf", 34, weight=800)
    headline(d, 24, 588, 452, ("VETERANS HALL   ·   8 TILL 12", "LADIES 50c     GENTS 75c"), "LibreFranklin.ttf", 28, weight=700, leading=1.2)
    atlas.paste(printed(stock(500, 690, (222, 196, 132), 41), ink, 42), (6, 7))
    pen = (34, 48, 84)
    notes = ((("Jukebox route -", "call Eddie re: Tues.", "14 locations!"), (222, 206, 168)),
             (("PRESSING PLANT", "500 min.  11c ea.", "cash up front"), (212, 196, 154)),
             (("Rent due 1st", "$85", "(ask for a week)"), (226, 216, 190)),
             (("WHO TO CALL", "the night DJ", "the rack man", "Mother"), (204, 188, 146)))
    for i, (lines, rgb) in enumerate(notes):
        ink, d = plate(248, 340)
        for y in range(56, 330, 34):
            d.line((0, y, 248, y), (110, 130, 150, 120), 1)
        for j, line in enumerate(lines):
            f = font("Yellowtail-Regular.ttf", 38)
            while d.textlength(line, f) > 220:
                f = font("Yellowtail-Regular.ttf", f.size-1)
            d.text((14, 22+j*68), line, pen, f)
        atlas.paste(printed(stock(248, 340, rgb, 50+i, .3), ink, 60+i), (514+(i % 2)*254, 7+(i//2)*350))
    atlas.save(out / "wall_pieces.png")

    dial = stock(640, 640, (222, 211, 180), 71, .15)
    ink, d = plate(640, 640)
    for m in range(60):
        a, long = m*math.tau/60, 26 if m % 5 == 0 else 12
        d.line([(320+rr*math.sin(a), 320-rr*math.cos(a)) for rr in (300, 300-long)], INK, 8 if m % 5 == 0 else 3)
    f = font("LibreFranklin.ttf", 66, 650)
    for n in range(1, 13):
        a = n*math.tau/12
        d.text((320+232*math.sin(a), 320-232*math.cos(a)), str(n), INK, f, anchor="mm")
    d.text((320, 214), "STANDARD ELECTRIC", INK, font("LibreFranklin.ttf", 17, 600), anchor="mm")
    printed(dial, ink, 72).save(out / "clock_dial.png")


def slip():
    w, h = 768, 330
    ink, d = plate(w, h)
    d.text((36, 24), "RECEIVED ON ACCOUNT", (38, 52, 84), font("LibreFranklin.ttf", 34, 800))
    d.text((580, 24), "No. 218", (142, 40, 32), font("CourierPrime-Bold.ttf", 32))
    for y in (118, 174, 230, 286):
        d.line((36, y, w-36, y), (38, 52, 84), 2)
    f = font("Yellowtail-Regular.ttf", 42)
    for y, text in ((74, "Studio, three hours"), (130, "Two reels of tape"), (186, "Balance on the first")):
        d.text((48, y), text, (32, 40, 62), f)
    printed(stock(w, h, (186, 163, 122), 81, .2), ink, 82).save(out / "slip.png")


if __name__ == "__main__":
    out.mkdir(exist_ok=True)
    for piece in (clipping, trade_paper, cheque, typed_sheet, wall_pieces, slip):
        piece()
