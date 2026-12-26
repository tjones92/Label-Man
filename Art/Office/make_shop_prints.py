"""Set the printed matter for the Tier 1 storefront: show bills, album covers, carton labels, the gold-leaf window
lettering, and the signs and lit shop windows across the street.

Usage, from the repo root: python Art/Office/make_shop_prints.py   (needs Pillow and numpy)
build_storefront.py packs the PNGs from Art/Office/prints into the model.
"""
from random import Random
import math

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

from make_prints import INK, font, halftone, headline, out, plate, printed, stock

SLAB, FAT, BEVAN, SCRIPT, SANS = ("AlfaSlabOne-Regular.ttf", "AbrilFatface-Regular.ttf", "Bevan-Regular.ttf",
                                  "Yellowtail-Regular.ttf", "LibreFranklin.ttf")


def publicity(w, h, players, seed, singer=False):
    """A posed promotional photograph in greys: a lit backdrop with a group in stage suits, or a woman in an evening gown."""
    r = Random(seed)
    s = 2
    img = Image.new("L", (w*s, h*s), 150)
    d = ImageDraw.Draw(img)
    for i in range(h*s):
        d.line((0, i, w*s, i), fill=int(176-70*i/(h*s)))
    d.ellipse((w*s*.12, -h*s*.25, w*s*.88, h*s*.95), fill=196)
    img = img.filter(ImageFilter.GaussianBlur(w*s*.09))
    d = ImageDraw.Draw(img)
    unit = min(w*s/(players*1.06+.5), h*s/2.0)
    # The back row stands between the front row's shoulders.
    order = sorted(range(players), key=lambda i: i % 2 == 0)
    for i in order:
        cx = w*s*(.5+(i-(players-1)/2)*(.86/max(players, 1.6)))
        front = i % 2 == 0
        k = unit*(1.0 if front else .93)
        top = h*s*(.24 if front else .13) + r.uniform(-.02, .02)*h*s
        suit = 46 if (i+seed) % 3 else 70
        shoulder = top+k*.60
        d.polygon([(cx-k*.60, h*s), (cx-k*.56, shoulder+k*.20), (cx-k*.40, shoulder+k*.05), (cx-k*.14, shoulder-k*.06),
                   (cx+k*.14, shoulder-k*.06), (cx+k*.40, shoulder+k*.05), (cx+k*.56, shoulder+k*.20), (cx+k*.60, h*s)], fill=suit)
        d.polygon([(cx-k*.13, shoulder-k*.05), (cx+k*.13, shoulder-k*.05), (cx, shoulder+k*.52)], fill=226)      # shirt front
        d.polygon([(cx-k*.045, shoulder+k*.03), (cx+k*.045, shoulder+k*.03), (cx+k*.03, shoulder+k*.44), (cx-k*.03, shoulder+k*.44)], fill=34)
        for side in (-1, 1):                                                                                       # satin lapels
            d.polygon([(cx+side*k*.14, shoulder-k*.05), (cx+side*k*.27, shoulder+k*.20), (cx+side*k*.02, shoulder+k*.55)], fill=suit+20)
        skin = r.choice((206, 188, 150, 122))
        if singer:
            d.ellipse((cx-k*.33, top-k*.16, cx+k*.33, top+k*.60), fill=24)                                        # a set bouffant
            d.polygon([(cx-k*.62, h*s), (cx-k*.47, shoulder+k*.12), (cx-k*.12, shoulder-k*.04), (cx+k*.12, shoulder-k*.04),
                       (cx+k*.47, shoulder+k*.12), (cx+k*.62, h*s)], fill=skin-14)
            d.polygon([(cx-k*.50, h*s), (cx-k*.40, shoulder+k*.36), (cx, shoulder+k*.50), (cx+k*.40, shoulder+k*.36), (cx+k*.50, h*s)], fill=suit)
            for bead in range(9):
                a = math.pi*(.12+.76*bead/8)
                d.ellipse((cx+k*.17*math.cos(a)-k*.02, shoulder+k*.11*math.sin(a)-k*.02, cx+k*.17*math.cos(a)+k*.02, shoulder+k*.11*math.sin(a)+k*.02), fill=240)
        d.rectangle((cx-k*.10, top+k*.36, cx+k*.10, shoulder), fill=skin-34)
        d.ellipse((cx-k*.215, top, cx+k*.215, top+k*.54), fill=skin)
        shade = Image.new("L", img.size, 0)
        ImageDraw.Draw(shade).ellipse((cx+k*.05, top+k*.03, cx+k*.30, top+k*.52), fill=74)
        face = Image.new("L", img.size, 0)
        ImageDraw.Draw(face).ellipse((cx-k*.215, top, cx+k*.215, top+k*.54), fill=255)
        shade = ImageChops.multiply(shade.filter(ImageFilter.GaussianBlur(k*.05)), face)
        img = ImageChops.subtract(img, shade)
        d = ImageDraw.Draw(img)
        d.pieslice((cx-k*.235, top-k*.07, cx+k*.235, top+k*.40), 176, 364, fill=26)                                # hair
        d.polygon([(cx-k*.17, top+k*.17), (cx+k*.20, top+k*.13), (cx+k*.17, top+k*.05), (cx-k*.13, top+k*.05)], fill=26)
        for side in (-1, 1):
            ex = cx+side*k*.088
            d.ellipse((ex-k*.030, top+k*.245, ex+k*.030, top+k*.283), fill=30)
            d.line((ex-k*.05, top+k*.215, ex+k*.05, top+k*.208), fill=48, width=max(1, int(k*.018)))
        d.line((cx+k*.012, top+k*.27, cx+k*.026, top+k*.35), fill=skin-60, width=max(1, int(k*.016)))
        d.chord((cx-k*.085, top+k*.355, cx+k*.085, top+k*.445), 8, 172, fill=242)                                  # a smile
    return img.resize((w, h), Image.LANCZOS)


def photo_plate(ink, grey, xy, tone=INK, cell=4):
    dots = ImageChops.invert(halftone(grey, cell))
    layer = Image.new("RGBA", grey.size, (*tone, 0))
    layer.putalpha(dots)
    ink.alpha_composite(layer, xy)


def handbills():
    w, h = 400, 592
    red, blue, black, green = (152, 38, 28), (30, 58, 104), (34, 29, 27), (28, 78, 62)
    bills = (
        ((216, 150, 140), black, "TEEN DANCE PARTY", ("THE", "CARAVELLES"), 4, "SAT. NIGHT 9 P.M.", "ARMORY HALL", black),
        ((226, 188, 74), black, "ONE NIGHT ONLY", ("RUBY LANE",), 1, "FRI. MAY 13", "WITH THE TRAVIS BAND", red),
        ((228, 218, 194), red, "BIG HOLIDAY REVUE", ("THE FIVE", "CRESTS"), 5, "SUNDAY 8 P.M.", "ADMISSION $1.25", black),
        ((222, 220, 210), blue, "DINING & DANCING", ("JIMMY VALE",), 1, "EVERY THURSDAY", "AND HIS ORCHESTRA", red),
        ((198, 166, 112), black, "RHYTHM & BLUES", ("THE NIGHT", "OWLS"), 3, "SATURDAY JUNE 4", "TWO SHOWS NIGHTLY", red),
        ((152, 182, 188), black, "RECORD HOP", ("THE DELMARS",), 3, "FRIDAY 7:30", "SHOES OFF IN THE GYM", red))
    atlas = Image.new("RGB", (w*3, h*2), (200, 186, 156))
    for i, (paper, ink_tone, kicker, act, players, when, foot, second) in enumerate(bills):
        ink, d = plate(w, h)
        y = headline(d, 22, 16, w-44, (kicker,), SANS, 36, ink_tone, 800)
        d.line((22, y+6, w-22, y+6), ink_tone, 4)
        y = headline(d, 18, y+12, w-36, act, SLAB if i % 2 == 0 else BEVAN, 76 if len(act) == 2 else 82, second)
        ph = 262 if len(act) == 2 else 312
        d.rectangle((26, y+14, w-26, y+22+ph), fill=(*ink_tone, 255))
        photo = publicity(w-60, ph, players, 11+i, act[0] == "RUBY LANE")
        blank = ImageDraw.Draw(ink)
        blank.rectangle((30, y+18, w-30, y+18+ph), fill=(0, 0, 0, 0))
        photo_plate(ink, photo, (30, int(y+18)), ink_tone)
        y += ph+30
        y = headline(d, 20, y, w-40, (when,), SLAB, 54, ink_tone)
        headline(d, 26, y+4, w-52, (foot,), SANS, 26, second, 750)
        sheet = printed(stock(w, h, paper, 200+i, .6), ink, 220+i)
        # Folded once for the envelope, and it shows.
        fold = ImageDraw.Draw(sheet, "RGBA")
        fold.line((0, h//2+i, w, h//2-i), fill=(90, 70, 50, 70), width=2)
        fold.line((0, h//2+i+2, w, h//2-i+2), fill=(255, 246, 220, 70), width=1)
        atlas.paste(sheet, (i % 3*w, i//3*h))
    atlas.save(out / "handbills.png")


def album_covers():
    n = 256
    covers = (
        ("Moonlight", "at the Piano", (32, 52, 92), (232, 210, 150), "moon"), ("TWIST", "PARTY", (206, 70, 40), (248, 226, 160), "bars"),
        ("Strings", "for Lovers", (150, 44, 60), (242, 214, 196), "face"), ("JAZZ", "ON THE RIVER", (222, 178, 62), (32, 30, 34), "circles"),
        ("The Four", "Aces High", (52, 104, 96), (240, 226, 190), "group"), ("GOSPEL", "TRAIN", (88, 62, 106), (244, 214, 120), "rays"),
        ("Country", "Favorites", (176, 128, 74), (60, 34, 22), "sun"), ("DRUMS", "IN HI-FI", (232, 224, 202), (190, 48, 34), "circles"),
        ("After", "Hours", (24, 28, 36), (222, 120, 66), "face"), ("SURF", "BEAT", (72, 142, 170), (250, 240, 210), "bars"),
        ("Hymns", "We Love", (210, 200, 176), (62, 74, 104), "rays"), ("MAMBO", "MADNESS", (228, 118, 54), (52, 24, 40), "bars"),
        ("Ruby Lane", "Sings", (196, 96, 112), (255, 236, 214), "face"), ("ORGAN", "MOODS", (92, 82, 52), (236, 206, 128), "moon"),
        ("Polka", "Holiday", (112, 150, 88), (252, 238, 196), "sun"), ("BLUES", "AT MIDNIGHT", (20, 36, 72), (150, 184, 214), "circles"))
    sheet = Image.new("RGB", (n*4, n*4))
    for i, (one, two, ground, ink, art) in enumerate(covers):
        r = Random(400+i)
        c = Image.new("RGB", (n*2, n*2), ground)
        d = ImageDraw.Draw(c)
        m = n*2
        soft = tuple(int(g*.6+k*.4) for g, k in zip(ground, ink))
        if art == "moon":
            d.ellipse((m*.56, m*.30, m*.90, m*.64), fill=ink)
            for k in range(9):
                d.rectangle((k*m/9+4, m*.80, (k+1)*m/9-4, m), fill=(236, 232, 220))
            for k in (0, 1, 3, 4, 5, 7):
                d.rectangle(((k+.72)*m/9, m*.80, (k+1.28)*m/9, m*.92), fill=(20, 20, 24))
        elif art == "bars":
            for k in range(7):
                a = r.uniform(.2, .55)
                d.polygon([(k*m/7, m), (k*m/7+m*.05, m*(1-a)), ((k+1)*m/7, m*(1-a-.04)), ((k+1)*m/7+m*.02, m)], fill=ink if k % 2 else soft)
        elif art == "circles":
            for k in range(6):
                x, y, rad = r.uniform(.1, .95)*m, r.uniform(.42, .95)*m, r.uniform(.07, .2)*m
                d.ellipse((x-rad, y-rad, x+rad, y+rad), fill=(ink, soft)[k % 2])
        elif art == "rays":
            for k in range(0, 22, 2):
                a, b = math.pi+k*math.pi/22, math.pi+(k+1)*math.pi/22
                d.polygon([(m*.5, m*1.02), (m*.5+m*math.cos(a), m*1.02+m*.66*math.sin(a)), (m*.5+m*math.cos(b), m*1.02+m*.66*math.sin(b))], fill=soft)
        elif art == "sun":
            d.ellipse((m*.3, m*.42, m*.7, m*.82), fill=ink)
            d.polygon([(0, m), (0, m*.80), (m*.3, m*.72), (m*.62, m*.83), (m, m*.70), (m, m)], fill=soft)
        else:
            photo = publicity(m, int(m*.62), 1 if art == "face" else 4, 60+i, art == "face" and i != 8)
            tint = np.asarray(photo, dtype=float)[..., None]/255
            tint = np.array(ground)*.35*(1-tint) + (np.array(ink)*.75+60)*tint
            c.paste(Image.fromarray(np.clip(tint, 0, 255).astype("uint8")), (0, int(m*.38)))
        script = one[1:].islower()
        headline(d, 24, 16, m-48, (one,), SCRIPT if script else SLAB, 92, ink)
        headline(d, 24, 104 if script else 112, m-48, (two,), SCRIPT if script else SANS, 66 if script else 52, ink, None if script else 850)
        d.text((m-16, m-34), "MONO", ink, font(SANS, 22, 700), anchor="ra")
        a = np.asarray(c.resize((n, n), Image.LANCZOS), dtype=float)
        y, x = np.mgrid[0:n, 0:n]
        ring = np.exp(-((np.hypot(x-n/2, y-n/2)-n*.46)/2.4)**2)*np.random.default_rng(i).random((n, n))   # ring wear
        a = a*(1-.16*ring[..., None]) + 34*ring[..., None]
        sheet.paste(Image.fromarray(np.clip(a, 0, 255).astype("uint8")), (i % 4*n, i//4*n))
    sheet.save(out / "album_covers.png")


def carton_labels():
    w, h = 384, 224
    atlas = Image.new("RGB", (w*2, h*3))
    for i, (lines, foot) in enumerate(((("45s", "PROMOS"), "D.J. COPIES - NOT FOR SALE"), (("RECORD", "SINGLES"), "100 COUNT - 7 INCH"),
                                       (("RETURNS",), "HOLD FOR CREDIT"), (("L.P.s", "MONO"), "25 COUNT - 12 INCH"),
                                       (("OUT-", "BOUND"), "RAILWAY EXPRESS"), (("SLEEVES",), "PLAIN KRAFT - 500"))):
        ink, d = plate(w, h)
        d.rectangle((9, 9, w-10, h-10), outline=INK, width=4)
        headline(d, 22, 20 if len(lines) == 2 else 54, w-44, lines, SANS, 82, INK, 800, .92)
        d.text((w/2, h-42), foot, (140, 38, 30), font(SANS, 19, 700), anchor="ma")
        atlas.paste(printed(stock(w, h, (214, 198, 160), 300+i, .4), ink, 310+i), (i % 2*w, i//2*h))
    atlas.save(out / "carton_labels.png")


def window_lettering():
    """Gold leaf with a black outline and drop shade, painted on the inside of the glass, so it reads backwards from the desk."""
    w, h = 1792, 512
    s = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(s)
    for i, (text, size) in enumerate((("RECORD PRODUCTIONS", 116), ("ARTIST MANAGEMENT", 116), ("INDEPENDENT MUSIC RELEASES", 104))):
        f = font(SANS, size, 800)
        y = 34+i*158
        wide = d.textlength(text, f)
        d.text(((w-wide)/2, y), text, 255, f)
        if i == 0:
            for x in ((w-wide)/2-62, (w+wide)/2+62):
                d.ellipse((x-15, y+58, x+15, y+88), fill=255)
    outline = s.filter(ImageFilter.MaxFilter(13))
    drop = ImageChops.offset(outline, 7, 8)
    r = np.random.default_rng(91)
    y, x = np.mgrid[0:h, 0:w]
    leaf = .86 + .16*np.sin(y/19+.6*np.sin(x/90)) + .10*(r.random((h//4, w//4)).repeat(4, 0).repeat(4, 1)-.5)
    face, edge, shade = (np.asarray(m, dtype=float)/255 for m in (s.filter(ImageFilter.GaussianBlur(.8)), outline.filter(ImageFilter.GaussianBlur(.8)), drop))
    rgb = np.array([24, 22, 20])*(1-face[..., None]) + np.array([214, 160, 62])*leaf[..., None]*face[..., None]
    alpha = np.maximum(np.maximum(edge, face), shade*.80)
    rgba = np.dstack((np.clip(rgb, 0, 255), alpha*255)).astype("uint8")
    Image.fromarray(rgba, "RGBA").transpose(Image.FLIP_LEFT_RIGHT).save(out / "window_lettering.png")


def shop_signs():
    w, h = 1024, 128
    signs = (("Benton's", SCRIPT, 116, (62, 112, 104), (244, 234, 206), "LUNCHEONETTE"), ("MARTIN & SONS", BEVAN, 88, (46, 52, 48), (226, 190, 104), "HARDWARE"),
             ("Lorraine", SCRIPT, 116, (186, 120, 112), (252, 244, 224), "SMART DRESSES"), ("PHARMACY", FAT, 104, (150, 42, 34), (250, 238, 210), "PRESCRIPTIONS"),
             ("RADIO & TELEVISION", SANS, 80, (214, 200, 160), (40, 62, 92), "SALES - SERVICE"), ("Star Cleaners", SCRIPT, 104, (46, 74, 112), (246, 234, 200), "ONE HOUR"),
             ("BAXTER SHOES", SLAB, 84, (226, 214, 184), (120, 38, 30), "FOR THE FAMILY"), ("ROYAL BAKERY", FAT, 92, (92, 60, 40), (240, 212, 150), "BREAD - CAKES"))
    sheet = Image.new("RGB", (w, h*8))
    for i, (name, face, size, ground, ink, tail) in enumerate(signs):
        r = np.random.default_rng(500+i)
        c = Image.new("RGB", (w, h), ground)
        d = ImageDraw.Draw(c)
        d.rectangle((8, 8, w-9, h-9), outline=tuple(int(a*.55+b*.45) for a, b in zip(ground, ink)), width=3)
        f, small = font(face, size, 800 if face == SANS else None), font(SANS, 30, 700)
        total = d.textlength(name, f) + 46 + d.textlength(tail, small)
        while total > w-80:
            f = font(face, f.size-2, 800 if face == SANS else None)
            total = d.textlength(name, f) + 46 + d.textlength(tail, small)
        x = (w-total)/2
        d.text((x+3, h/2+4), name, tuple(int(g*.45) for g in ground), f, anchor="lm")
        d.text((x, h/2), name, ink, f, anchor="lm")
        d.text((x+d.textlength(name, f)+46, h/2+4), tail, ink, small, anchor="lm")
        streak = np.asarray(Image.fromarray((r.random((3, 160))*255).astype("uint8")).resize((w, h), Image.BICUBIC), dtype=float)/255
        a = np.asarray(c, dtype=float)*(.88+.18*streak)[..., None]
        sheet.paste(Image.fromarray(np.clip(a, 0, 255).astype("uint8")), (0, i*h))
    sheet.save(out / "shop_signs.png")


def shop_windows():
    """What shows in the plate glass across the street. Seen from sixty feet off, so light and shape matter and detail does not."""
    w, h = 512, 384
    sheet = Image.new("RGB", (w*4, h*2))

    def base(i, top, bottom, floor):
        img = Image.new("RGB", (w, h))
        d = ImageDraw.Draw(img)
        for y in range(h):
            t = y/h
            d.line((0, y, w, y), fill=tuple(int(a*(1-t)+b*t) for a, b in zip(top, bottom)))
        d.rectangle((0, h*.80, w, h), fill=floor)
        return img, d, Random(700+i)

    scenes = []
    img, d, r = base(0, (120, 86, 52), (92, 64, 44), (84, 52, 38))                       # luncheonette
    d.rectangle((20, 60, 250, 150), fill=(38, 52, 44))
    for k in range(5):
        d.line((34, 76+k*15, 34+r.randint(110, 190), 76+k*15), fill=(214, 206, 180), width=4)
    for k in range(6):
        d.rectangle((282+k*36, 92, 306+k*36, 150), fill=r.choice(((186, 60, 40), (220, 190, 110), (80, 120, 110), (230, 224, 200))))
    d.rectangle((0, 214, w, 308), fill=(166, 52, 40)); d.rectangle((0, 204, w, 220), fill=(226, 220, 204))
    for k in range(7):
        x = 40+k*72
        d.ellipse((x-22, 246, x+22, 262), fill=(204, 62, 46)); d.rectangle((x-4, 260, x+4, 330), fill=(196, 196, 190))
    for k in range(3):
        x = 96+k*160
        d.line((x, 0, x, 40), fill=(40, 34, 30), width=3); d.ellipse((x-26, 34, x+26, 62), fill=(255, 236, 178))
    for k, x in enumerate((150, 330)):
        d.ellipse((x-16, 138, x+16, 174), fill=(196, 150, 118)); d.rounded_rectangle((x-32, 172, x+32, 246), 14, fill=((232, 230, 222), (76, 92, 116))[k])
    scenes.append(img)
    img, d, r = base(1, (96, 82, 58), (74, 62, 46), (70, 56, 42))                         # hardware
    for row in range(4):
        d.rectangle((0, 84+row*62, w, 91+row*62), fill=(128, 96, 60))
        x = 6
        while x < w-20:
            ww, hh = r.randint(16, 44), r.randint(20, 50)
            d.rectangle((x, 84+row*62-hh, x+ww, 84+row*62), fill=r.choice(((178, 62, 40), (196, 188, 168), (70, 96, 78), (208, 170, 70), (92, 104, 116), (142, 96, 56))))
            x += ww+r.randint(3, 10)
    for k in range(5):
        x = 60+k*96
        d.line((x, 282, x+20, 372), fill=(176, 142, 92), width=7); d.polygon([(x-10, 270), (x+16, 262), (x+18, 296), (x-6, 300)], fill=(150, 156, 156))
    scenes.append(img)
    img, d, r = base(2, (226, 206, 182), (196, 170, 150), (150, 118, 98))                  # dress shop
    for k in range(18):
        d.rectangle((k*30, 0, k*30+13, h*.8), fill=(210, 186, 164))
    for k, tone in enumerate(((170, 48, 58), (54, 92, 122), (228, 190, 92), (62, 58, 66))):
        x = 74+k*122
        d.ellipse((x-12, 88, x+12, 120), fill=(222, 196, 170)); d.rectangle((x-5, 118, x+5, 134), fill=(222, 196, 170))
        d.polygon([(x-27, 134), (x+27, 134), (x+15, 194), (x-15, 194)], fill=tone)
        d.polygon([(x-15, 194), (x+15, 194), (x+52, 296), (x-52, 296)], fill=tuple(int(c*.9) for c in tone))
        d.line((x, 296, x, 340), fill=(90, 80, 70), width=4); d.ellipse((x-24, 334, x+24, 346), fill=(90, 80, 70))
    scenes.append(img)
    img, d, r = base(3, (206, 200, 178), (168, 158, 138), (120, 104, 88))                   # pharmacy
    for row in range(4):
        d.rectangle((0, 100+row*50, w, 105+row*50), fill=(236, 232, 218))
        x = 5
        while x < w-10:
            ww, hh = r.randint(9, 20), r.randint(18, 36)
            d.rounded_rectangle((x, 100+row*50-hh, x+ww, 100+row*50), 3, fill=r.choice(((120, 74, 34), (238, 236, 226), (52, 98, 122), (188, 54, 44), (86, 128, 92), (226, 196, 120))))
            x += ww+3
    for x, tone in ((120, (196, 44, 40)), (392, (44, 128, 96))):
        d.ellipse((x-34, 272, x+34, 342), fill=tone); d.ellipse((x-22, 282, x-4, 302), fill=(255, 240, 224)); d.polygon([(x-10, 274), (x+10, 274), (x+4, 244), (x-4, 244)], fill=tone)
    scenes.append(img)
    img, d, r = base(4, (70, 78, 88), (56, 60, 66), (64, 52, 42))                            # radio and television
    for k in range(3):
        x, y = 44+k*158, 196-(k % 2)*26
        d.rectangle((x, y, x+128, y+116), fill=(112, 70, 40)); d.rounded_rectangle((x+10, y+12, x+94, y+82), 14, fill=(176, 206, 216))
        d.ellipse((x+34, y+28, x+66, y+66), fill=(96, 116, 128)); d.rectangle((x+102, y+16, x+120, y+80), fill=(206, 178, 118))
        d.line((x+20, y+116, x+12, y+150), fill=(80, 52, 32), width=5); d.line((x+108, y+116, x+116, y+150), fill=(80, 52, 32), width=5)
    for k in range(6):
        x = 34+k*80
        d.rounded_rectangle((x, 78, x+58, 118), 7, fill=r.choice(((196, 66, 48), (226, 214, 184), (72, 130, 124), (120, 78, 46)))); d.ellipse((x+34, 86, x+54, 108), fill=(240, 232, 206))
    d.rectangle((0, 118, w, 125), fill=(150, 112, 70))
    scenes.append(img)
    img, d, r = base(5, (188, 192, 186), (150, 150, 142), (112, 104, 94))                    # cleaners
    d.line((0, 82, w, 82), fill=(110, 112, 110), width=5)
    for k in range(20):
        x = k*26+4
        d.polygon([(x+3, 96), (x+21, 96), (x+25, 238+r.randint(-14, 26)), (x, 238+r.randint(-14, 26))],
                  fill=r.choice(((92, 94, 100), (150, 110, 80), (214, 210, 198), (72, 84, 112), (128, 56, 56), (186, 172, 142), (46, 46, 50))))
    d.rectangle((0, 262, w, 332), fill=(76, 108, 140)); d.rectangle((0, 254, w, 268), fill=(224, 218, 200))
    scenes.append(img)
    img, d, r = base(6, (208, 184, 142), (182, 150, 108), (120, 86, 58))                      # shoes
    for row in range(4):
        y = 128+row*62
        d.rectangle((14+row*2, y, w-14-row*2, y+7), fill=(244, 236, 214))
        for k in range(7):
            x, tone = 34+k*66, r.choice(((44, 32, 28), (128, 62, 36), (170, 36, 40), (226, 214, 190), (60, 66, 92)))
            d.polygon([(x, y), (x+2, y-22), (x+15, y-24), (x+24, y-11), (x+44, y-6), (x+46, y)], fill=tone)
    scenes.append(img)
    img, d, r = base(7, (236, 214, 172), (204, 172, 128), (138, 100, 70))                     # bakery
    for row in range(4):
        y = 120+row*64
        d.rectangle((10, y, w-10, y+6), fill=(246, 242, 230))
        for k in range(8):
            x = 40+k*60
            if row % 2:
                d.rounded_rectangle((x-24, y-23, x+24, y), 11, fill=r.choice(((176, 112, 58), (198, 138, 76), (150, 90, 48))))
            else:
                d.rectangle((x-20, y-28, x+20, y), fill=r.choice(((246, 232, 214), (232, 170, 168), (108, 62, 42)))); d.ellipse((x-5, y-36, x+5, y-26), fill=(190, 40, 44))
    scenes.append(img)
    for i, scene in enumerate(scenes):
        scene = scene.filter(ImageFilter.GaussianBlur(1.6))
        a = np.asarray(scene, dtype=float)
        y, x = np.mgrid[0:h, 0:w]
        # Lit from the ceiling and falling off toward the floor and sides.
        glow = 1.18 - .50*(y/h)**1.5 - .30*(np.abs(x/w-.5)*2)**3
        sheet.paste(Image.fromarray(np.clip(a*glow[..., None], 0, 255).astype("uint8")), (i % 4*w, i//4*h))
    sheet.save(out / "shop_windows.png")


def sash_windows():
    """Upstairs windows across the street: dark rooms behind shades, curtains and blinds, with the sky in the glass."""
    w, h = 128, 256
    sheet = Image.new("RGB", (w*8, h))
    for i in range(8):
        r = Random(900+i)
        img = Image.new("RGB", (w, h), (38, 42, 46))
        d = ImageDraw.Draw(img)
        for y in range(h):
            d.line((0, y, w, y), fill=tuple(int(c*(1.25-.6*y/h)) for c in (46, 50, 54)))
        if i % 4 in (0, 2):
            d.rectangle((0, 0, w, h*r.uniform(.22, .62)), fill=((202, 188, 150), (150, 158, 132))[i % 4 == 2])
        if i % 4 == 1:
            for side in (0, 1):
                for k in range(6):
                    x = k*8 if side == 0 else w-8-k*8
                    d.polygon([(x, 0), (x+7, 0), (x+7+(1-2*side)*-5, h), (x+(1-2*side)*-5, h)], fill=(214-k % 2*26, 206-k % 2*26, 186-k % 2*24))
        if i % 4 == 3:
            for y in range(0, int(h*r.uniform(.5, .95)), 9):
                d.rectangle((0, y, w, y+5), fill=(196, 192, 174))
        if i in (1, 6):
            d.rectangle((44, 214, 84, 250), fill=(150, 78, 48)); d.ellipse((30, 176, 98, 224), fill=(70, 100, 62))
        a = np.asarray(img.filter(ImageFilter.GaussianBlur(.8)), dtype=float)
        y, x = np.mgrid[0:h, 0:w]
        slant = x/w + .5*y/h
        glare = .34*np.exp(-((slant-.35-.06*(i % 3))/.13)**2) + .20*np.exp(-((slant-.95)/.06)**2) + .16*(1-y/h)
        a = a*(1-glare[..., None]) + np.array([176, 196, 208])*glare[..., None]
        sheet.paste(Image.fromarray(np.clip(a, 0, 255).astype("uint8")), (i*w, 0))
    sheet.save(out / "sash_windows.png")


if __name__ == "__main__":
    out.mkdir(exist_ok=True)
    for piece in (handbills, album_covers, carton_labels, window_lettering, shop_signs, shop_windows, sash_windows):
        piece()
