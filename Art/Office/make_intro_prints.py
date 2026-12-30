"""Set the printed matter seen only in the opening: the lawyer's letter and envelope, the old wall calendar, labels, cards.

Usage, from the repo root: python Art/Office/make_intro_prints.py   (needs Pillow and numpy)
build_intro_props.py maps the pieces out of the one atlas by the AREAS table below.
"""
from random import Random
import math

try:
    from PIL import Image, ImageDraw, ImageFilter
except ImportError:     # Blender's Python has no Pillow and only reads AREAS
    Image = None
else:
    from make_prints import INK, font, headline, out, plate, printed, stock

SIZE, TALL = 2048, 1880
# x, y, width, height of each piece
AREAS = {
    "letter": (4, 4, 900, 1164), "envelope": (912, 4, 800, 350), "wall_calendar": (912, 362, 560, 800),
    "door_card": (1480, 362, 500, 300), "whiskey": (1480, 670, 400, 400), "aspirin": (1480, 1078, 300, 200),
    "month": (4, 1180, 300, 234), "day": (312, 1180, 300, 247), "year": (620, 1180, 300, 247),
    "matchbook": (928, 1180, 240, 300), "index_card": (1176, 1180, 296, 178), "carton": (928, 1490, 520, 360),
    "party_hat": (4, 1440, 900, 420), "ink": (1480, 1300, 64, 64), "back": (1560, 1300, 300, 180),
}
PEN = (35, 64, 122)


def letter():
    """The same letter the player reads full screen (UI/Office/OfficeIntro.cs, BuildLetter)."""
    _, _, w, h = AREAS["letter"]
    ink, d = plate(w, h)
    d.text((82, 46), "Congrats on the office!", PEN, font("Yellowtail-Regular.ttf", 74))
    typed, bold, r = font("CourierPrime-Regular.ttf", 25), font("CourierPrime-Bold.ttf", 56), Random(1231)
    y = 160

    def line(text, x=84):
        cx = x
        for c in text:
            d.text((cx, y+r.uniform(-.7, .7)), c, (*INK, r.randint(205, 255)), typed)
            cx += 15
    def paragraph(text):
        nonlocal y
        row = ""
        for word in text.split():
            if len(row)+len(word) > 48:
                line(row)
                y += 29
                row = ""
            row += word+" "
        line(row)
        y += 44
    line("1 January 1960", w-84-15*14)
    y += 46
    paragraph("Dear Sir,")
    paragraph("Further to the instrument you executed in the small hours of this morning, in the presence of a witness, I enclose your "
              "copy. It is a LIEN upon everything you now own, and upon everything the record company you have undertaken to form "
              "shall ever own, securing the sum of")
    d.text((w/2, y+20), "$20,000.00", INK, bold, anchor="mm")
    y += 66
    paragraph("together with interest at the rate agreed, due and payable in full on the first day of January, 1961. The instrument "
              "does not admit of early payment. Application for an extension may be made at a sitting in the last two weeks of "
              "December, when my client will hear you.")
    paragraph("My client asks me to say that he very much enjoyed your company.")
    paragraph("Yours faithfully,")
    d.line([(92+i*3.6, y+18+math.sin(i*.9)*18*math.sin(i*.11+.3)-i*.15) for i in range(72)], PEN, 4, "curve")
    y += 56
    line("Counsel, for the holder")
    page = printed(stock(w, h, (232, 224, 203), 101, .15), ink, 102)
    # Two folds from the envelope: a soft shadow beside a rubbed ridge.
    shade = Image.new("L", (w, h), 0)
    s = ImageDraw.Draw(shade)
    for fold in (h/3, 2*h/3):
        s.line((0, fold, w, fold+2), fill=70, width=5)
    shade = shade.filter(ImageFilter.GaussianBlur(3))
    return Image.composite(Image.new("RGB", (w, h), (120, 104, 78)), page, shade)


def envelope():
    _, _, w, h = AREAS["envelope"]
    ink, d = plate(w, h)
    f = font("CourierPrime-Regular.ttf", 28)
    d.text((300, 160), "The Label Man", INK, f)
    d.text((300, 196), "Second floor, front", INK, f)
    d.text((40, 28), "ATTORNEY AT LAW", INK, font("Bevan-Regular.ttf", 24))
    d.text((300, 268), "BY HAND", (150, 38, 28), font("LibreFranklin.ttf", 38, 800))
    d.rectangle((288, 262, 492, 316), outline=(150, 38, 28), width=4)
    return printed(stock(w, h, (221, 208, 178), 111, .2), ink, 112)


def wall_calendar():
    """December 1959, nobody having turned it over: the last month there is on the pad."""
    _, _, w, h = AREAS["wall_calendar"]
    ink, d = plate(w, h)
    d.rectangle((26, 24, w-26, 330), fill=(74, 98, 100))
    d.polygon([(26, 330), (26, 236), (150, 150), (262, 226), (366, 118), (w-26, 250), (w-26, 330)], fill=(48, 62, 58))
    d.polygon([(312, 166), (366, 118), (430, 164), (392, 160), (368, 178), (344, 158)], fill=(226, 218, 196))
    d.ellipse((420, 52, 476, 108), fill=(222, 178, 96))
    d.rectangle((26, 296, w-26, 330), fill=(96, 118, 116))
    headline(d, 26, 340, w-52, ("SEASON'S GREETINGS FROM YOUR PRINTER",), "LibreFranklin.ttf", 24, weight=700)
    headline(d, 26, 376, w-52, ("DECEMBER 1959",), "Bevan-Regular.ttf", 46, (150, 38, 28))
    small, number = font("LibreFranklin.ttf", 19, 700), font("LibreFranklin.ttf", 32, 650)
    cell = (w-60)/7
    for i, name in enumerate("SMTWTFS"):
        d.text((30+cell*(i+.5), 456), name, INK, small, anchor="mm")
    for day in range(1, 32):    # the first fell on a Tuesday
        column, row = (day+1) % 7, (day+1)//7
        at = (30+cell*(column+.5), 508+row*58)
        d.text(at, str(day), (150, 38, 28) if column == 0 or day == 25 else INK, number, anchor="mm")
        if day < 31:
            d.line((at[0]-20, at[1]+16, at[0]+20, at[1]-16), (*PEN, 200), 3)
    x, y = 30+cell*4.5, 508+4*58
    d.ellipse((x-31, y-27, x+31, y+26), outline=(170, 40, 30), width=5)
    return printed(stock(w, h, (218, 206, 176), 121, .4), ink, 122)


def door_card():
    _, _, w, h = AREAS["door_card"]
    ink, d = plate(w, h)
    d.rectangle((14, 14, w-14, h-14), outline=INK, width=4)
    headline(d, 30, 30, w-60, ("OFFICE TO LET",), "AlfaSlabOne-Regular.ttf", 58)
    headline(d, 30, 122, w-60, ("One room, furnished. Heat included.", "See superintendent, ground floor."), "Gelasio.ttf", 27, leading=1.3)
    hand = Image.new("RGBA", (420, 130), (0, 0, 0, 0))
    ImageDraw.Draw(hand).text((20, 0), "TAKEN!", (166, 36, 26), font("Yellowtail-Regular.ttf", 100))
    ink.alpha_composite(hand.rotate(7, expand=True, resample=Image.BICUBIC), (70, 140))
    return printed(stock(w, h, (214, 200, 164), 131, .5), ink, 132)


def whiskey():
    _, _, w, h = AREAS["whiskey"]
    ink, d = plate(w, h)
    d.rectangle((14, 14, w-14, h-14), outline=(120, 84, 34), width=6)
    d.rectangle((26, 26, w-26, h-26), outline=INK, width=2)
    headline(d, 40, 52, w-80, ("OLD LEVEE",), "AbrilFatface-Regular.ttf", 74)
    d.rectangle((40, 158, w-40, 206), fill=(138, 34, 26))
    headline(d, 50, 164, w-100, ("STRAIGHT BOURBON",), "LibreFranklin.ttf", 30, (232, 220, 190), 800)
    headline(d, 40, 226, w-80, ("WHISKEY",), "Bevan-Regular.ttf", 50)
    headline(d, 40, 306, w-80, ("86 PROOF   ·   FOUR YEARS OLD",), "LibreFranklin.ttf", 19, weight=700)
    headline(d, 40, 336, w-80, ("FOUR-FIFTHS QUART",), "LibreFranklin.ttf", 17, weight=600)
    return printed(stock(w, h, (222, 204, 158), 141, .4), ink, 142)


def aspirin():
    _, _, w, h = AREAS["aspirin"]
    ink, d = plate(w, h)
    d.rectangle((0, 0, w, h), fill=(196, 160, 66))
    d.rectangle((0, 62, w, 136), fill=(134, 32, 26))
    headline(d, 14, 74, w-28, ("ASPIRIN",), "LibreFranklin.ttf", 50, (238, 228, 200), 850)
    headline(d, 14, 24, w-28, ("QUICK RELIEF",), "LibreFranklin.ttf", 22, weight=800)
    headline(d, 14, 150, w-28, ("12 TABLETS   5 GR.",), "LibreFranklin.ttf", 20, weight=700)
    return printed(stock(w, h, (244, 236, 214), 151, .3), ink, 152, 1)


def desk_calendar(piece, lines):
    """The desk calendar's three cards, lettered as UIManager letters them once the desk is his."""
    _, _, w, h = AREAS[piece]
    ink, d = plate(w, h)
    for text, size, dy, weight in lines:
        d.text((w/2, h/2+dy), text, (168, 50, 42, 230), font("LibreFranklin.ttf", size, weight), anchor="mm")
    return printed(stock(w, h, (208, 188, 148), 160+len(piece), .05), ink, 163)


def matchbook():
    _, _, w, h = AREAS["matchbook"]
    ink, d = plate(w, h)
    d.rectangle((0, 0, w, h), fill=(128, 30, 26))
    headline(d, 20, 40, w-40, ("GOOD", "LUCK"), "Limelight-Regular.ttf", 76, (232, 206, 140))
    headline(d, 20, 208, w-40, ("CLOSE COVER", "BEFORE STRIKING"), "LibreFranklin.ttf", 22, (232, 206, 140), 700, 1.25)
    return printed(stock(w, h, (240, 228, 198), 171, .2), ink, 172, 1)


def index_card():
    _, _, w, h = AREAS["index_card"]
    ink, d = plate(w, h)
    d.line((0, 40, w, 40), (178, 70, 58), 2)
    for y in range(64, h, 24):
        d.line((0, y, w, y), (110, 134, 156, 170), 1)
    for i, text in enumerate(("Songs to find", "A singer to find", "A drummer. Sober.")):
        d.text((16, (6, 44, 92)[i]), text, PEN, font("Yellowtail-Regular.ttf", 33))
    return printed(stock(w, h, (226, 214, 184), 181, .3), ink, 182)


def carton():
    _, _, w, h = AREAS["carton"]
    ink, d = plate(w, h)
    grease = (38, 32, 30, 235)
    r = Random(8)
    for i, text in enumerate(("RECORDS", "do not sit on")):
        layer = Image.new("RGBA", (w, 150), (0, 0, 0, 0))
        ImageDraw.Draw(layer).text((40+i*70, 0), text, grease, font("Yellowtail-Regular.ttf", 96 if i == 0 else 66))
        ink.alpha_composite(layer.rotate(r.uniform(2, 5), resample=Image.BICUBIC), (0, 40+i*150))
    return printed(stock(w, h, (158, 122, 78), 191, .3), ink, 192, .8)


def party_hat():
    """Wrapped round the cone: diamonds in foil colours, and the wish that went with it."""
    _, _, w, h = AREAS["party_hat"]
    base = Image.new("RGB", (w, h), (30, 74, 92))
    d = ImageDraw.Draw(base)
    step = w/12
    for i in range(-1, 13):
        for j in range(6):
            x, y = (i+(j % 2)/2)*step, j*70+20
            d.polygon([(x, y-33), (x+step*.40, y), (x, y+33), (x-step*.40, y)], fill=((198, 158, 62), (158, 40, 48))[(i+j) % 2])
    d.rectangle((0, h-104, w, h-22), fill=(228, 214, 176))
    f = font("LibreFranklin.ttf", 44, 850)
    for x in (w*.25, w*.75):
        d.text((x, h-63), "HAPPY NEW YEAR", (158, 40, 48), f, anchor="mm")
    return printed(base, plate(w, h)[0], 202)


def back():
    _, _, w, h = AREAS["back"]
    return stock(w, h, (221, 208, 178), 211, .2)


if __name__ == "__main__":
    pieces = {name: globals()[name] for name in AREAS if name in globals()}
    pieces["month"] = lambda: desk_calendar("month", (("JAN", 98, 0, 700),))
    pieces["day"] = lambda: desk_calendar("day", (("1", 145, -6, 700), ("NEW YEAR'S DAY", 27, 88, 600)))
    pieces["year"] = lambda: desk_calendar("year", (("1960", 78, 0, 700),))
    pieces["ink"] = lambda: Image.new("RGB", (64, 64), (34, 30, 26))
    atlas = Image.new("RGB", (SIZE, TALL), (170, 150, 112))
    for name, (x, y, w, h) in AREAS.items():
        piece = pieces[name]()
        atlas.paste(piece.resize((w+8, h+8)), (x-4, y-4))      # bleed for the mipmaps
        atlas.paste(piece, (x, y))
    atlas.save(out / "intro_prints.png")
