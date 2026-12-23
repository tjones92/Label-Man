"""Register the painted gouache plates to the portrait head.

Each painted face is warped into neutral head space (millimeters from the eye
line, the UV2 of portrait_head.gd). The paint becomes a tone-free chart and the
painting's own proportions become a displacement map. Collars and hair are
fitted into the same space. Needs numpy, scipy and Pillow:

    python Portraits/Tools/bake_paint.py
"""
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy.interpolate import RBFInterpolator

ROOT = Path(__file__).resolve().parents[1] / "Paint"
CELL = 512
LUMA = np.array([0.299, 0.587, 0.114])

# Chart windows in millimeters: left, right, bottom, top, pixels per millimeter.
FACE = (-100, 100, -130, 125, 3.0)
BUST = (-190, 190, -262, -30, 2.5)
HAIR = (-120, 120, -60, 160, 2.5)
SHAPE_STEP = 2.5
SHAPE_RANGE = 64.0
JAW_RANGE = 24.0

# Neutral head landmarks. Paired entries are written for the left of the picture.
JAW = [(-66.5, -48), (-62, -62), (-55.5, -81), (-45, -95), (-30, -106.5), (-15, -112)]
PAIRED = [(-43, -1), (-20.5, -4), (-32, 2.2), (-32, -5.8),      # eye outer, inner, top, bottom
          (-14, 13), (-36, 21), (-56, 12),                      # brow inner, peak, outer
          (-18.5, -41), (-24, -72.5),                           # nostril, mouth corner
          (-80, 6.5), (-85.5, -8), (-74, -48.5), (-72.5, 3)]    # ear top, outer, lobe, root
CENTRAL = [(0, 108.5), (0, -5), (0, -49), (0, -63.5), (0, -72), (0, -87), (0, -113.5)]
SILHOUETTE = [(100, 37.5), (92, 49), (80, 58.75), (65, 65.25), (45, 69.75), (25, 72)]

# The same landmarks in source pixels: left and right in PAIRED order, then
# CENTRAL order, then the jaw from each ear toward the chin.
FACES = [
    dict(sheet="rock-and-roll-men", cell=0,
         left=[(201, 192.5), (260.5, 192), (230, 181.5), (230, 198), (265.5, 162.5), (223.8, 147.5), (190, 171), (250.5, 231), (230, 273.8), (152.5, 206), (138, 235), (162.5, 289), (161, 212.5)],
         right=[(362.5, 198.8), (310, 193), (331.3, 184.5), (331.3, 200), (307, 162.5), (350, 151), (373, 175), (322, 230), (342, 276), (396, 208.8), (407.5, 235), (386, 292), (385.5, 215)],
         center=[(270, 51.7), (283, 187.5), (284.5, 238.8), (285.5, 260.5), (285.5, 273.8), (285.5, 292), (285, 366.8)],
         jaw_l=[(171.3, 283.8), (177.5, 310), (188.8, 330), (205, 346), (227.5, 357.5), (255, 365)],
         jaw_r=[(381, 286), (376, 305), (367.5, 325), (352.5, 344), (327.5, 360), (305, 365.8)],
         neck=[(177, 347), (184, 397), (203, 437), (224, 476), (247, 513), (276, 558), (305, 558), (329, 510), (345, 463), (363, 410), (367, 350)]),
    dict(sheet="rock-and-roll-men", cell=1,
         left=[(693.3, 200.8), (745, 195.5), (720.8, 186.5), (720.8, 201.3), (750.8, 166.3), (714.5, 162.5), (681.5, 186.3), (747, 242.5), (732, 287.5), (645.8, 214.3), (631.5, 240), (665.8, 295.5), (660, 220)],
         right=[(842, 194.5), (789, 191.8), (812.5, 180.8), (812.5, 195.5), (782, 163.8), (828.3, 156.3), (850.8, 180), (798.3, 238.8), (815.8, 282), (882, 200), (896.5, 230), (869.5, 284.3), (868.3, 212.5)],
         center=[(763.8, 54.5), (765, 187.5), (775, 253.8), (775, 273), (775, 283), (775, 295), (772, 361.3)],
         jaw_l=[(678.3, 290), (683.3, 305), (693.3, 327.5), (709.5, 342.5), (732, 353.8), (752, 360)],
         jaw_r=[(862, 281.3), (859, 300), (850.8, 321.3), (834.5, 338.8), (812, 353.8), (792, 360.8)],
         neck=[(680, 353), (688, 397), (708, 434), (734, 479), (755, 516), (779, 558), (810, 558), (829, 516), (842, 474), (853.6, 432), (859, 395), (859, 358)]),
    dict(sheet="rock-and-roll-men", cell=2,
         left=[(1184.5, 213), (1235.3, 203.5), (1210.8, 196.3), (1210.8, 211.3), (1237.5, 176), (1202, 167.5), (1171.5, 200), (1232, 242.5), (1219, 287), (1140.8, 231.3), (1131.3, 252.5), (1163.3, 311.8), (1155.8, 235)],
         right=[(1339, 193.8), (1281.3, 197), (1305.8, 184.5), (1305.8, 199.3), (1270, 170), (1314.5, 153), (1343.3, 178.8), (1296.5, 236.3), (1319.5, 273), (1384.5, 202), (1400, 230), (1375.8, 286.5), (1370.8, 211.3)],
         center=[(1260.8, 57.5), (1254.5, 192.5), (1268.3, 253.8), (1268.3, 265.8), (1269.5, 278.8), (1273.3, 303), (1269.5, 368)],
         jaw_l=[(1172, 298.8), (1180.8, 321.3), (1194.5, 341.3), (1213.3, 353.8), (1234.5, 362.5), (1252, 367.5)],
         jaw_r=[(1369.5, 283.8), (1367, 302.5), (1358.3, 320), (1342, 337.5), (1319.5, 353.8), (1294.5, 364.5)],
         neck=[(1185.6, 362), (1191, 388), (1208, 428), (1234.5, 472.6), (1261, 520), (1282, 558), (1316, 558), (1329, 525), (1345, 483), (1361, 430), (1367, 399), (1367.7, 357)]),
    dict(sheet="teen-pop-men", cell=0,
         left=[(199.3, 206.3), (258.8, 205.5), (228, 192.5), (228, 210), (263, 172.5), (219.3, 154.3), (184.3, 182.5), (253.5, 247.5), (234.3, 290), (149.3, 211.3), (136.3, 237.5), (164.3, 302.5), (156.8, 215)],
         right=[(369.3, 200), (312.5, 203.8), (338, 189.5), (338, 207), (307.5, 172.5), (350.5, 151.8), (378.8, 176.3), (328.8, 245), (350, 283.8), (409.3, 211.5), (419.3, 230), (398, 300.8), (401, 215)],
         center=[(279.3, 43.8), (283, 190), (291.8, 257), (293, 271.3), (293, 288.8), (294.3, 310.8), (290.5, 379.5)],
         jaw_l=[(171.3, 300), (175.5, 317.5), (186.8, 342.5), (208, 359.5), (235.5, 371.3), (263, 377.5)],
         jaw_r=[(392.3, 298.8), (389.3, 315), (374.3, 342.5), (353, 360), (328, 372.5), (308, 378.3)],
         neck=[(181.6, 383), (185, 409.5), (203.7, 433), (240.5, 454), (272, 470), (287, 486), (301, 470), (335, 446), (359, 422.6), (367, 409.5), (368, 383)]),
    dict(sheet="teen-pop-men", cell=1,
         left=[(690.8, 201.3), (750, 197.5), (721.3, 187.5), (721.3, 205), (755, 165), (715, 151), (681.3, 177.5), (748, 247.5), (725, 289.5), (641.3, 214.3), (627.5, 242.5), (665, 305.5), (650, 218.8)],
         right=[(860, 193), (799.5, 196.3), (825, 183.8), (825, 200), (795.5, 163.8), (840, 148.3), (866.3, 173.8), (810, 245), (830, 285), (897.5, 211.3), (910, 232.5), (880, 301.8), (891.3, 213)],
         center=[(767.5, 44.3), (772.5, 187.5), (781.3, 257), (780, 273), (780, 291.3), (780, 318.8), (776.3, 376.3)],
         jaw_l=[(673.8, 300), (677.5, 315), (688.8, 338.8), (711.3, 356.3), (735, 367.5), (756.3, 373.8)],
         jaw_r=[(871.8, 297.5), (870, 315), (857.5, 337.5), (837.5, 355), (815, 367.5), (795, 374.5)],
         neck=[(685.7, 385), (687, 408), (702.5, 435), (728, 456), (759, 471.6), (779, 495), (799, 474), (828, 450.5), (849, 421.6), (854, 387.4)]),
    dict(sheet="teen-pop-men", cell=2,
         left=[(1180.5, 199.5), (1240.3, 196.3), (1212.3, 185.8), (1212.3, 203), (1246.5, 166.3), (1203.5, 152), (1169.3, 178.8), (1237.3, 245), (1221, 290.5), (1134.8, 215.5), (1122.3, 242.5), (1156, 305.8), (1144, 218.8)],
         right=[(1357.3, 194.5), (1293.5, 194.5), (1319, 183.8), (1319, 198.8), (1285.5, 165), (1336, 147.5), (1363, 173.8), (1303.5, 241.3), (1321.8, 285), (1394.8, 211.5), (1408, 235), (1378, 302.8), (1388.5, 213)],
         center=[(1262.3, 42.5), (1266, 187.5), (1269.8, 255), (1272.3, 274.5), (1272.3, 286.3), (1272.3, 303.3), (1268.5, 372.5)],
         jaw_l=[(1163.5, 300), (1167.8, 317.5), (1177.3, 338.8), (1199.8, 355.8), (1226, 366.3), (1248.5, 371.3)],
         jaw_r=[(1373.5, 299.5), (1369.8, 318.8), (1357.3, 340), (1336, 355.8), (1311, 366.3), (1288.5, 371.8)],
         neck=[(1174, 385), (1176, 419), (1193.5, 456), (1222, 471.6), (1254, 487), (1276, 514), (1301, 493), (1333, 466), (1351, 440), (1358, 408), (1358, 387)]),
]

# The cream collar of the second plate, in pixels of its own cell.
CREAM_COLLAR = [
    [(168, 352), (143, 378), (118, 415), (100, 455), (73, 491), (128, 472), (156, 456), (178, 466), (188, 496), (223, 531),
     (243, 560), (272, 560), (243, 516), (222, 479), (196, 434), (176, 397)],
    [(347, 354), (373, 385), (393, 420), (418, 460), (441, 491), (393, 471), (368, 459), (350, 486), (326, 513), (313, 560),
     (294, 560), (317, 516), (330, 474), (342, 432), (347, 395)],
]

# sheet, column, top, bottom, hairline (mm above the eyes), length of the
# sideburns (mm, negative is below the eyes), then a width factor for the sides.
HAIRS = [
    ("rock-and-roll-men", 0, 590, 985, 60, -24, 0.60),   # Pompadour
    ("rock-and-roll-men", 1, 590, 985, 58, -14, 0.62),   # Quiff
    ("rock-and-roll-men", 2, 590, 985, 58, -10, 0.62),   # Curly pompadour
    ("teen-pop-men", 0, 604, 980, 56, -8, 0.60),         # Swept part
    ("teen-pop-men", 1, 604, 980, 46, -8, 0.62),         # Brushed fringe
    ("teen-pop-men", 2, 598, 975, 58, -8, 0.60),         # Curls
    ("formal-stage", 0, 30, 390, 56, -6, 0.58),          # Side part
    ("formal-stage", 1, 10, 380, 60, -10, 0.60),         # Waves
    ("roots-stage", 2, 25, 385, 62, -12, 0.60),          # Brushback
    ("vocal-stage", 0, 12, 370, 62, -8, 0.60),           # Close curls
    ("vocal-stage", 1, 0, 385, 60, -12, 0.60),           # Marcel wave
    ("vocal-stage", 2, 8, 360, 62, -6, 0.60),            # Flat-top
    ("casual-stage", 0, 10, 440, 50, -8, 0.62),          # Windswept
    ("casual-stage", 1, 20, 385, 62, -20, 0.58),         # Slick back
]
# Hair pigments, sampled from the sheets: black, umber, chestnut, sand, silver.
HAIR_GLOSS = [0.46, 0.90, 1.0, 1.0, 1.0]
HAIR_PIGMENTS = [("rock-and-roll-men", 0), ("teen-pop-men", 0), ("teen-pop-men", 1),
                 ("casual-stage", 0), ("formal-stage", 1)]

_sheets = {}


def sheet(name):
    if name not in _sheets:
        _sheets[name] = np.asarray(Image.open(ROOT / "Source" / f"{name}.png").convert("RGBA"), np.float32) / 255
    return _sheets[name]


def grid(window):
    x0, x1, y0, y1, s = window
    xs = x0 + (np.arange(round((x1 - x0) * s)) + 0.5) / s
    ys = y1 - (np.arange(round((y1 - y0) * s)) + 0.5) / s
    return np.meshgrid(xs, ys)


def sample(image, px, py):
    return np.stack([ndi.map_coordinates(image[..., c], [py - 0.5, px - 0.5], order=3, mode="nearest", prefilter=True)
                     for c in range(image.shape[2])], -1).clip(0, 1)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def extend(image, solid):
    """Carry the nearest solid paint outward so no backdrop bleeds in."""
    index = ndi.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    return image[index[0], index[1]]


def cell_of(name, column):
    image = sheet(name)[:, column * CELL:(column + 1) * CELL]
    solid = ndi.binary_erosion(image[..., 3] > 0.93, iterations=2)
    alpha = image[..., 3].copy()
    alpha[:, [0, -1]] = 0
    return np.dstack([extend(image[..., :3], solid), alpha])


def landmarks(face, alpha):
    offset = face["cell"] * CELL
    mesh, plate = [], []
    for (x, y), l, r in zip(PAIRED, face["left"], face["right"]):
        mesh += [(x, y), (-x, y)]
        plate += [l, r]
    mesh += CENTRAL
    plate += face["center"]
    for (x, y), l, r in zip(JAW, face["jaw_l"], face["jaw_r"]):
        mesh += [(x, y), (-x, y)]
        plate += [l, r]
    crown = face["center"][0][1]
    # Some plates tilt, so follow each side down to its own ear.
    for y, half in SILHOUETTE:
        for side, end in ((-1, 0), (1, -1)):
            ear = face["left" if side < 0 else "right"][-1][1]
            row = crown + (108.5 - y) / (108.5 - 3) * (ear - crown)
            inside = np.where(alpha[int(round(row))] > 0.5)[0]
            mesh.append((side * half, y))
            plate.append((inside[end] + (side > 0) + offset, row))
    return np.array(mesh, float), np.array(plate, float) - (offset, 0)


def similarity(mesh, plate):
    """Upright scale, roll and offset that take millimeters to plate pixels."""
    flipped = mesh * (1, -1)
    a, b = flipped - flipped.mean(0), plate - plate.mean(0)
    scale = complex(*(np.sum(a * b), np.sum(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]))) / np.sum(a * a)
    offset = complex(*plate.mean(0)) - scale * complex(*flipped.mean(0))
    return scale, offset


def median_ramp(value, rgb, bins=128):
    """Median paint color against value, smoothed and carried past both ends."""
    index = np.clip((value * bins).astype(int), 0, bins - 1)
    ramp, weight = np.zeros((bins, 3)), np.zeros(bins)
    for i in range(bins):
        pick = index == i
        if pick.sum() > 25:
            ramp[i], weight[i] = np.median(rgb[pick], axis=0), 1
    known = np.where(weight > 0)[0]
    chroma = ramp - (ramp @ LUMA)[:, None]
    full = np.stack([np.interp(np.arange(bins), known, chroma[known, c]) for c in range(3)], -1)
    return ndi.gaussian_filter1d(full, 4, axis=0, mode="nearest")


def save(name, channels):
    image = np.clip(np.round(np.dstack(channels) * 255), 0, 255).astype(np.uint8)
    Image.fromarray(image).save(ROOT / name, optimize=True)


def encode(rgb, value, chroma_ramp):
    """Value plus the red and blue left over once the local color is removed."""
    own = chroma_ramp[np.clip((value * 127).astype(int), 0, 127)]
    luma = rgb @ LUMA
    rest = rgb - luma[..., None] - own
    return [value, rest[..., 0] * 1.5 + 0.5, rest[..., 2] * 1.5 + 0.5]


def bake_face(k):
    face = FACES[k]
    gx, gy = grid(FACE)
    step = (FACE[0], FACE[1], FACE[2], FACE[3], 1 / SHAPE_STEP)
    sx, sy = grid(step)
    plate = cell_of(face["sheet"], face["cell"])
    mesh, target = landmarks(face, plate[..., 3])
    warp = RBFInterpolator(mesh, target, kernel="thin_plate_spline", smoothing=1.0)
    coarse = warp(np.stack([sx.ravel(), sy.ravel()], -1)).reshape(*sx.shape, 2)
    rows = (FACE[3] - gy) / SHAPE_STEP - 0.5
    cols = (gx - FACE[0]) / SHAPE_STEP - 0.5
    px, py = (ndi.map_coordinates(coarse[..., c], [rows, cols], order=3, mode="nearest") for c in range(2))
    rgb = sample(plate[..., :3], px, py)
    scale, offset = similarity(mesh, target)
    own = (coarse[..., 0] + 1j * coarse[..., 1] - offset) / scale
    shift = np.stack([own.real - sx, -own.imag - sy], -1)

    luma = rgb @ LUMA
    face_area = (abs(gx) < 52) & (gy > -100) & (gy < 66)
    reference = np.median(luma[face_area])
    value = luma / reference * 0.5
    # Fit local color on bare skin, away from the lips, blush and brows.
    bare = face_area & ~((abs(gx) < 34) & (gy < -56) & (gy > -92)) & ~((gy > -10) & (gy < 30))
    ramp = median_ramp(value[bare], rgb[bare])
    skin = dict(reference=reference, ramp=ramp, scale=scale, offset=offset, plate=plate)

    # Brows, facial hair and stubble take the hair pigment.
    saturation = (rgb.max(-1) - rgb.min(-1)) / np.maximum(rgb.max(-1), 0.01)
    dark = smoothstep(0.38, 0.24, value) 
    browline = np.interp(abs(gx), [0, 14, 36, 56, 66], [2, 5, 11, 5, 2])
    brow = smoothstep(browline - 2, browline + 2, gy) * smoothstep(38, 32, gy) * smoothstep(66, 60, abs(gx)) * smoothstep(5, 9, abs(gx))
    lip = smoothstep(-52, -55, gy) * smoothstep(-75, -71, gy) * smoothstep(38, 33, abs(gx)) if k == 0 else 0
    scalp_edge = np.interp(abs(gx), [0, 40, 56, 62, 74], [84, 72, 52, -10, -34])
    gray = smoothstep(0.76, 0.60, saturation)
    scalp = smoothstep(scalp_edge - 6, scalp_edge + 4, gy) * smoothstep(0.50, 0.33, value) * gray * (abs(gx) < 74) * smoothstep(74, 69, abs(gx) * (gy < 8))
    hair = np.clip(np.maximum(dark * np.maximum(brow, lip), scalp), 0, 1)
    save(f"face_{k}.png", encode(rgb, value, ramp) + [ndi.gaussian_filter(hair, 0.7)])

    # Signed distance to the jaw, positive on the face side.
    curve = [(-90, 40), (-90, -66), (-69, -66)] + JAW + [(0, -113.5)] + [(-x, y) for x, y in JAW[::-1]] + [(69, -66), (90, -66), (90, 40)]
    big = Image.new("L", (sx.shape[1] * 8, sx.shape[0] * 8), 0)
    to = lambda p: ((p[0] - FACE[0]) / SHAPE_STEP * 8, (FACE[3] - p[1]) / SHAPE_STEP * 8)
    ImageDraw.Draw(big).polygon([to(p) for p in curve + [(100, 125), (-100, 125)]], fill=255)
    inside = np.asarray(big) > 0
    distance = (ndi.distance_transform_edt(inside) - ndi.distance_transform_edt(~inside)) * SHAPE_STEP / 8
    jaw = ndi.zoom(distance, 1 / 8, order=1, grid_mode=True, mode="nearest")
    # The painted outline gives rounder ears and crowns than the mesh can.
    outline = sample(plate[..., 3:], px, py)[..., 0] > 0.5
    distance = (ndi.distance_transform_edt(outline) - ndi.distance_transform_edt(~outline)) / FACE[4]
    distance = ndi.gaussian_filter(distance, 1.5)
    contour = ndi.map_coordinates(distance, [(FACE[3] - sy) * FACE[4] - 0.5, (sx - FACE[0]) * FACE[4] - 0.5], order=1, mode="nearest")
    shape = np.dstack([shift / SHAPE_RANGE + 0.5, jaw / JAW_RANGE + 0.5, contour / JAW_RANGE + 0.5])
    print(f"face {k}: skin value {reference:.3f}, largest offset {abs(shift).max():.1f} mm, scale {abs(scale):.3f} px/mm")
    skin["shape"] = shape
    return skin


def bake_skin_ramps(skins):
    values = (np.arange(128) + 0.5) / 128 * 2
    def row(ramp, reference, lift=1.0, chroma=1.0):
        return np.clip((values * reference * lift)[:, None] + ramp * chroma, 0, 1)
    tan = (skins[1]["ramp"] + skins[2]["ramp"] + skins[5]["ramp"]) / 3
    rows = [row(skins[4]["ramp"], 0.70, 1.0, 0.74), row(skins[4]["ramp"], 0.64, 1.0, 0.88),
            row(tan, 0.575), row(skins[0]["ramp"] * 0.5 + tan * 0.5, 0.505),
            row(skins[0]["ramp"], 0.43), row(skins[3]["ramp"], 0.36, 1.0, 0.92),
            row(skins[3]["ramp"], 0.285, 1.0, 0.76)]
    save("skin_ramps.png", [np.stack(rows)])


def inside_polygon(points, shape, feather):
    big = Image.new("L", (shape[1] * 4, shape[0] * 4), 0)
    ImageDraw.Draw(big).polygon([(x * 4, y * 4) for x, y in points], fill=255)
    mask = np.asarray(big.resize((shape[1], shape[0]), Image.LANCZOS), float) / 255
    return ndi.gaussian_filter(mask, feather)


def bake_bust(k, skin):
    gx, gy = grid(BUST)
    face = FACES[k]
    shift = face["cell"] * CELL
    plate = skin["plate"].copy()
    neck = [(x - shift, y) for x, y in face["neck"]]
    jaw = np.array(face["jaw_l"] + [face["center"][-1]] + face["jaw_r"][::-1]) - (shift, 0)
    left, right = neck[0][0], neck[-1][0]
    # Carry the shadow under the jaw up behind the chin and cheeks.
    h, w = plate.shape[:2]
    rows, cols = np.mgrid[0:h, 0:w].astype(float)
    line = np.interp(cols[0], jaw[:, 0], jaw[:, 1]) + 5
    shade = ndi.gaussian_filter(plate[..., :3], (1.5, 5, 0))
    fold = line + np.minimum(np.abs(line - rows) * 0.25, 5)
    above = rows < line
    source = np.where(above, fold, rows)
    inner = np.where(above, np.clip(cols, left + 5, right - 5), cols) + 0.5
    texture = sample(plate, inner, source + 0.5)
    under = sample(shade, inner, source + 0.5) * smoothstep(-46, 0, rows - line)[..., None] ** 0.35
    plate = texture
    plate[..., :3] += (under * 0.94 - texture[..., :3]) * smoothstep(0, -7, rows - line)[..., None]
    side = smoothstep(left - 1, left + 1, cols) * smoothstep(right + 1, right - 1, cols)
    collar = min(neck[0][1], neck[-1][1])
    plate[..., 3] = np.where(rows < collar, side, plate[..., 3])
    skin_mask = inside_polygon([(left - 4, 200)] + [(neck[0][0] - 4, neck[0][1])] + neck[1:-1] + [(neck[-1][0] + 4, neck[-1][1]), (right + 4, 200)], (h, w), 0.8)

    # Level the shoulders, turning about the base of the throat.
    scale = abs(skin["scale"])
    base = skin["scale"] * complex(0, 125) + skin["offset"]
    at = scale * (gx - 1j * (gy + 125)) + base
    rgba = sample(np.dstack([plate, skin_mask]), at.real, at.imag)
    rgb, alpha, skin_area = rgba[..., :3], rgba[..., 3], rgba[..., 4]
    alpha = largest_piece(alpha)
    luma = rgb @ LUMA
    value = np.clip(luma / skin["reference"] * 0.5, 0, 1)
    flesh = np.dstack(encode(rgb, value, skin["ramp"]))
    # Forget the old collar's color where it spills onto the throat.
    spill = smoothstep(0.5, 4.5, ndi.distance_transform_edt(skin_area > 0.5) / BUST[4])
    flesh[..., 1:] = 0.5 + (flesh[..., 1:] - 0.5) * spill[..., None]
    # Cream shirts keep their paint. The dyed cloth is stored as a ratio.
    cream = np.zeros_like(luma)
    if k == 1:
        cream = sum(inside_polygon(shape, (h, w), 0.8) for shape in CREAM_COLLAR)
        cream = ndi.map_coordinates(cream, [at.imag - 0.5, at.real - 0.5], order=1).clip(0, 1)
        # The outline is approximate, so let the light paint settle its edge.
        warm = smoothstep(0.36, 0.46, rgb[..., 2] / np.maximum(rgb[..., 0], 0.01))
        near = ndi.maximum_filter(cream, 51) * warm * smoothstep(0.33, 0.43, ndi.gaussian_filter(luma, 1.0))
        cream = ndi.gaussian_filter(np.maximum(ndi.minimum_filter(cream, 15), near), 0.8)
    elif k in (3, 4):
        ratio = rgb[..., 2] / np.maximum(rgb[..., 0], 0.01)
        cream = smoothstep(0.42, 0.52, luma) * smoothstep(0.36, 0.46, ratio) * smoothstep(0.98, 0.86, ratio)
        cream = ndi.grey_closing(ndi.median_filter(cream, 7), 9)
        cream = ndi.gaussian_filter(ndi.grey_opening(cream, 11), 0.9)
        cream *= smoothstep(86, 80, abs(gx)) if k == 3 else smoothstep(60, 54, abs(gx))
    dyed = (alpha > 0.9) & (skin_area < 0.1) & (cream < 0.1)
    dye = np.median(rgb[dyed], axis=0)
    # Quiet the stray complementary flecks, which turn garish when re-dyed.
    shade = luma / (dye @ LUMA)
    cloth = shade[..., None] * (1 + 0.10 * (rgb / dye / np.maximum(shade[..., None], 0.05) - 1).clip(-0.5, 0.6))
    cloth = np.clip(cloth / 2.5, 0, 1)
    paint = cloth * (1 - cream[..., None]) + rgb * cream[..., None]
    paint = np.where(skin_area[..., None] > 0.5, flesh, paint)
    save(f"bust_{k}.png", [paint, alpha])
    save(f"bust_{k}_mask.png", [skin_area > 0.5, cream, np.zeros_like(cream)])
    print(f"bust {k}: dye", "#%02x%02x%02x" % tuple((dye * 255).astype(int)))


def largest_piece(alpha):
    pieces, count = ndi.label(alpha > 0.06)
    if count < 2:
        return alpha
    sizes = ndi.sum_labels(np.ones_like(alpha), pieces, range(1, count + 1))
    return alpha * (pieces == 1 + int(np.argmax(sizes)))


def hair_values(rgb, solid):
    luma = rgb @ LUMA
    low, high = np.percentile(luma[solid], (2, 99))
    return np.clip((luma - low) / (high - low), 0, 1), low, high


def bake_hair(k):
    name, column, top, bottom, hairline, tip, sides = HAIRS[k]
    gx, gy = grid(HAIR)
    noise = ndi.gaussian_filter(np.random.default_rng(1960).random(gx.shape), (7, 1.0))
    noise = (noise - noise.mean()) / noise.std()
    plate = cell_of(name, column)
    plate[:top, :, 3] = 0
    plate[bottom:, :, 3] = 0
    solid = plate[..., 3] > 0.5
    # Lower edge of the hairline over the brow, then the opening at the temples.
    middle = slice(190, 330)
    fringe = np.median([np.where(solid[:, c])[0].max() for c in range(CELL)[middle] if solid[:, c].any()])
    rows = [int(fringe) + d for d in range(55, 110, 5)]
    opening = []
    for r in rows:
        clear = ~solid[r]
        left, right = 260, 260
        while left > 0 and clear[left]:
            left -= 1
        while right < CELL - 1 and clear[right]:
            right += 1
        opening.append((left, right))
    left, right = np.median(opening, axis=0)
    scale = 118.0 / (right - left)
    # Tighten the sides against the temples, leaving the crown at full width.
    tight = sides + (1 - sides) * smoothstep(38, 92, gy)
    t = np.where(abs(gx) > 59, 59 + (abs(gx) - 59) / tight, abs(gx)) * np.sign(gx)
    rgba = sample(plate, t / scale + (left + right) / 2, fringe - (gy - hairline) / scale)
    rgb, alpha = rgba[..., :3], rgba[..., 3]
    # Cut the sideburns with a dry brush and clear the back of the ears.
    cut = tip + 5 * noise + 0.5 * np.maximum(68 - abs(gx), 0)
    cut = np.where(abs(gx) > 72, np.maximum(cut, -6 + 2 * noise), cut)
    alpha = alpha * smoothstep(cut - 2, cut + 3, gy)
    # Hair behind the temples fills any opening outside the forehead.
    for flip in (1, -1):
        row = alpha[:, ::flip][:, gx.shape[1] // 2:]
        outside = np.maximum.accumulate(row[:, ::-1], axis=1)[:, ::-1]
        reach = np.abs(gx)[:, gx.shape[1] // 2:]
        back = outside * smoothstep(60, 63.5, reach + noise[:, gx.shape[1] // 2:]) * smoothstep(-6, 2, gy[:, gx.shape[1] // 2:])
        added = np.clip(back - row, 0, 1)
        rgb[:, ::flip][:, gx.shape[1] // 2:] *= 1 - 0.38 * added[..., None]
        row += added
    alpha *= smoothstep(-59, -56, gy) * smoothstep(120, 117, abs(gx)) * smoothstep(160, 157, gy)
    value, _, _ = hair_values(rgb, alpha > 0.5)
    ramp = median_ramp(value[alpha > 0.5], rgb[alpha > 0.5])
    save(f"hair_{k:02d}.png", encode(rgb, value, ramp) + [alpha])
    print(f"hair {k}: scale {scale:.3f} mm/px, fringe {fringe:.0f}, opening {left:.0f}-{right:.0f}, top {gy[alpha > 0.5].max():.0f} mm")


def bake_hair_ramps():
    tops = {(n, c): (a, b) for n, c, a, b, *_ in HAIRS}
    values, rows = (np.arange(128) + 0.5) / 128, []
    for (name, column), gloss in zip(HAIR_PIGMENTS, HAIR_GLOSS):
        plate = cell_of(name, column)
        top, bottom = tops[(name, column)]
        solid = np.zeros(plate.shape[:2], bool)
        solid[top:bottom] = plate[top:bottom, :, 3] > 0.9
        value, low, high = hair_values(plate[..., :3], solid)
        rows.append(np.clip((low + values * (high - low) * gloss)[:, None] + gloss * median_ramp(value[solid], plate[..., :3][solid]), 0, 1))
    save("hair_ramps.png", [np.stack(rows)])


def bake_person(k):
    skin = bake_face(k)
    bake_bust(k, skin)
    return skin


if __name__ == "__main__":
    with ProcessPoolExecutor(max_workers=2) as pool:
        hair = [pool.submit(bake_hair, k) for k in range(len(HAIRS))]
        painted = list(pool.map(bake_person, range(len(FACES))))
        for job in hair:
            job.result()
    # One strip of proportions, left to right in FACES order.
    save("shapes.png", [np.hstack([skin["shape"] for skin in painted])])
    bake_skin_ramps(painted)
    bake_hair_ramps()
