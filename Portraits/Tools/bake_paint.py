"""Register the painted gouache plates to the portrait head.

Each painted face is warped into neutral head space (millimeters from the eye
line, the UV2 of portrait_head.gd). The paint becomes a tone-free chart and the
painting's own proportions become a displacement map. Two older sitters give the
change of shape and the creases of age. Collars, jackets and hair are fitted into
the same space. plates.py lists the sources. Needs numpy, scipy and Pillow:

    python Portraits/Tools/bake_paint.py            everything
    python Portraits/Tools/bake_paint.py faces      or hair, or outfits
"""
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy.interpolate import RBFInterpolator
from plates import CREAM_COLLAR, ELDERS, FACES, HAIRS, OUTFITS, PIGMENTS

ROOT = Path(__file__).resolve().parents[1] / "Paint"
PROOF = Path(__file__).resolve().parents[2] / "tmp"
LUMA = np.array([0.299, 0.587, 0.114])

# Chart windows in millimeters: left, right, bottom, top, pixels per millimeter.
FACE = (-100, 100, -130, 125, 3.0)
BUST = (-190, 190, -262, -30, 2.5)
HAIR = (-145, 145, -115, 165, 2.5)
SHAPE_STEP = 2.5
SHAPE_RANGE = 64.0
JAW_RANGE = 24.0
# Log brightness stored in the crease chart runs from minus to plus this.
CREASE_RANGE = 0.8

# Neutral head landmarks. Paired entries are written for the left of the picture.
JAW = [(-66.5, -48), (-62, -62), (-55.5, -81), (-45, -95), (-30, -106.5), (-15, -112)]
PAIRED = [(-43, -1), (-20.5, -4), (-32, 2.2), (-32, -5.8),      # eye outer, inner, top, bottom
          (-14, 13), (-36, 21), (-56, 12),                      # brow inner, peak, outer
          (-18.5, -41), (-24, -72.5),                           # nostril, mouth corner
          (-80, 6.5), (-85.5, -8), (-74, -48.5), (-72.5, 3)]    # ear top, outer, lobe, root
CENTRAL = [(0, 108.5), (0, -5), (0, -49), (0, -63.5), (0, -72), (0, -87), (0, -113.5)]
SILHOUETTE = [(100, 37.5), (92, 49), (80, 58.75), (65, 65.25), (45, 69.75), (25, 72)]
# Eyes, nostrils, bridge, nose tip and lips hold a painting in place. Crowns, ears
# and jaws vary too much between sitters, and a grin moves the mouth corners.
ANCHORS = list(range(8)) + [14, 15, 27, 28, 30]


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


def cut_out(rgb):
    """Coverage of a sitter painted on plain white board."""
    rim = np.concatenate([rgb[:4].reshape(-1, 3), rgb[-4:].reshape(-1, 3), rgb[:, :4].reshape(-1, 3), rgb[:, -4:].reshape(-1, 3)])
    apart = np.abs(rgb - np.percentile(rim, 80, axis=0)).max(-1)
    alpha = smoothstep(0.05, 0.16, apart)
    # Only board that reaches the edge is empty. Teeth and highlights are paint.
    board, _ = ndi.label(alpha < 0.5)
    edge = np.unique(np.concatenate([board[0], board[-1], board[:, 0], board[:, -1]]))
    outside = ndi.binary_dilation(np.isin(board, edge[edge > 0]), iterations=3)
    return np.where(outside, alpha, 1.0)


def load(sheet, box, shrink=1.0):
    image = Image.open(ROOT / "Source" / sheet)
    opaque = image.mode == "RGB"
    image = image.convert("RGBA").crop(box)
    if shrink != 1.0:
        image = image.resize((round(image.width * shrink), round(image.height * shrink)), Image.LANCZOS)
    image = np.asarray(image, np.float32) / 255
    alpha = cut_out(image[..., :3]) if opaque else image[..., 3].copy()
    solid = ndi.binary_erosion(alpha > 0.93, iterations=2)
    alpha[:, [0, -1]] = 0
    alpha[-1] = 0
    return np.dstack([extend(image[..., :3], solid), alpha])


def local(points, face, shrink):
    return [((x - face["box"][0]) * shrink, (y - face["box"][1]) * shrink) for x, y in points]


def landmarks(face, alpha, shrink):
    side_l, side_r, center, jaw_l, jaw_r = (local(face[k], face, shrink) for k in ("left", "right", "center", "jaw_l", "jaw_r"))
    mesh, plate = [], []
    for (x, y), l, r in zip(PAIRED, side_l, side_r):
        mesh += [(x, y), (-x, y)]
        plate += [l, r]
    mesh += CENTRAL
    plate += center
    for (x, y), l, r in zip(JAW, jaw_l, jaw_r):
        mesh += [(x, y), (-x, y)]
        plate += [l, r]
    crown = center[0][1]
    # Some plates tilt, so follow each side down to its own ear.
    for y, half in SILHOUETTE:
        for side, end in ((-1, 0), (1, -1)):
            ear = (side_l if side < 0 else side_r)[-1][1]
            row = crown + (108.5 - y) / (108.5 - 3) * (ear - crown)
            inside = np.where(alpha[int(round(row))] > 0.5)[0]
            mesh.append((side * half, y))
            plate.append((inside[end] + (side > 0), row))
    return np.array(mesh, float), np.array(plate, float)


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
    Image.fromarray(image.squeeze()).save(ROOT / name, optimize=True)


def encode(rgb, value, chroma_ramp):
    """Value plus the red and blue left over once the local color is removed."""
    own = chroma_ramp[np.clip((value * 127).astype(int), 0, 127)]
    luma = rgb @ LUMA
    rest = rgb - luma[..., None] - own
    return [value, rest[..., 0] * 1.5 + 0.5, rest[..., 2] * 1.5 + 0.5]


def bake_face(face, name=None):
    gx, gy = grid(FACE)
    sx, sy = grid((FACE[0], FACE[1], FACE[2], FACE[3], 1 / SHAPE_STEP))
    shrink = face.get("shrink", 1.0)
    plate = load(face["sheet"], face["box"], shrink)
    mesh, target = landmarks(face, plate[..., 3], shrink)
    warp = RBFInterpolator(mesh, target, kernel="thin_plate_spline", smoothing=1.0)
    coarse = warp(np.stack([sx.ravel(), sy.ravel()], -1)).reshape(*sx.shape, 2)
    rows = (FACE[3] - gy) / SHAPE_STEP - 0.5
    cols = (gx - FACE[0]) / SHAPE_STEP - 0.5
    px, py = (ndi.map_coordinates(coarse[..., c], [rows, cols], order=3, mode="nearest") for c in range(2))
    rgb = sample(plate[..., :3], px, py)
    outline = sample(plate[..., 3:], px, py)[..., 0]
    far = {"left": -1, "right": 1}.get(face.get("far"))
    if far:
        # The far ear is foreshortened or hidden, so the near one stands in for
        # it. The light falls from the left of the picture.
        where = smoothstep(62, 69, gx * far)[..., None]
        rgb = rgb * (1 - where) + (rgb[:, ::-1] * 0.82 ** far).clip(0, 1) * where
        outline = np.where(gx * far > 40, outline[:, ::-1], outline)

    scale, offset = similarity(mesh[ANCHORS], target[ANCHORS])
    own = (coarse[..., 0] + 1j * coarse[..., 1] - offset) / scale
    shift = np.stack([own.real - sx, -own.imag - sy], -1)
    # A slightly turned sitter would push swapped features off axis. Keep his
    # proportions, and only a trace of the lopsidedness.
    level = np.stack([(shift[..., 0] - shift[:, ::-1, 0]) / 2, (shift[..., 1] + shift[:, ::-1, 1]) / 2], -1)
    shift = level if far else 0.85 * level + 0.15 * shift

    luma = rgb @ LUMA
    face_area = (abs(gx) < 52) & (gy > -100) & (gy < 66)
    reference = np.median(luma[face_area])
    value = luma / reference * 0.5
    # Fit local color on bare skin, away from the lips, blush and brows.
    bare = face_area & ~((abs(gx) < 34) & (gy < -56) & (gy > -92)) & ~((gy > -10) & (gy < 30))
    ramp = median_ramp(value[bare], rgb[bare])

    # Brows, facial hair and stubble take the hair pigment.
    saturation = (rgb.max(-1) - rgb.min(-1)) / np.maximum(rgb.max(-1), 0.01)
    dark = smoothstep(0.38, 0.24, value)
    browline = np.interp(abs(gx), [0, 14, 36, 56, 66], [2, 5, 11, 5, 2])
    brow = smoothstep(browline - 2, browline + 2, gy) * smoothstep(38, 32, gy) * smoothstep(66, 60, abs(gx)) * smoothstep(5, 9, abs(gx))
    scalp_edge = np.interp(abs(gx), [0, 40, 56, 62, 74], [84, 72, 52, -10, -34])
    gray = smoothstep(0.76, 0.60, saturation)
    scalp = smoothstep(scalp_edge - 6, scalp_edge + 4, gy) * smoothstep(0.50, 0.33, value) * gray * (abs(gx) < 74) * smoothstep(74, 69, abs(gx) * (gy < 8))
    hair = np.clip(np.maximum(dark * brow, scalp), 0, 1)
    chart = np.dstack(encode(rgb, value, ramp) + [ndi.gaussian_filter(hair, 0.7)])
    if name:
        save(name, [chart])

    # Signed distance to the jaw, positive on the face side.
    curve = [(-90, 40), (-90, -66), (-69, -66)] + JAW + [(0, -113.5)] + [(-x, y) for x, y in JAW[::-1]] + [(69, -66), (90, -66), (90, 40)]
    big = Image.new("L", (sx.shape[1] * 8, sx.shape[0] * 8), 0)
    to = lambda p: ((p[0] - FACE[0]) / SHAPE_STEP * 8, (FACE[3] - p[1]) / SHAPE_STEP * 8)
    ImageDraw.Draw(big).polygon([to(p) for p in curve + [(100, 125), (-100, 125)]], fill=255)
    inside = np.asarray(big) > 0
    distance = (ndi.distance_transform_edt(inside) - ndi.distance_transform_edt(~inside)) * SHAPE_STEP / 8
    jaw = ndi.zoom(distance, 1 / 8, order=1, grid_mode=True, mode="nearest")
    # The painted outline gives rounder ears and crowns than the mesh can.
    outline = outline > 0.5
    distance = (ndi.distance_transform_edt(outline) - ndi.distance_transform_edt(~outline)) / FACE[4]
    distance = ndi.gaussian_filter(distance, 1.5)
    contour = ndi.map_coordinates(distance, [(FACE[3] - sy) * FACE[4] - 0.5, (sx - FACE[0]) * FACE[4] - 0.5], order=1, mode="nearest")
    print(f"{name or face['sheet']}: skin value {reference:.3f}, largest offset {abs(shift).max():.1f} mm, scale {abs(scale):.3f} px/mm", flush=True)
    return dict(shift=shift, edges=np.dstack([jaw, contour]) / JAW_RANGE + 0.5, value=value.astype(np.float32),
                hair=hair.astype(np.float32), chart=chart.astype(np.float32), rgb=rgb.astype(np.float32), reference=reference, ramp=ramp, scale=scale, offset=offset)


def bake_age(young, old):
    """What time does to a face: older sitter minus the average young one.

    One sitter also brings his own features, and each sheet its own idea of where a
    mouth belongs. Eye sockets, teeth and chin stay put in life, so those levels
    are pinned and only the sag between them is kept. Each sex then keeps half of
    its own difference and shares half."""
    sx, sy = grid((FACE[0], FACE[1], FACE[2], FACE[3], 1 / SHAPE_STEP))
    gx, gy = grid(FACE)
    ax, a = abs(sx), abs(gx)
    spots = lambda field, points: np.array([[ndi.map_coordinates(field[..., c], [[(FACE[3] - y) / SHAPE_STEP - 0.5], [(x - FACE[0]) / SHAPE_STEP - 0.5]], order=1)[0]
                                             for c in range(2)] for x, y in points])
    bones = np.array([(20.5, -4), (43, -1), (72.5, 3), (66.5, -48), (62, -62)], float)
    shifts, creases = [], []
    for sex, elder in zip(("man", "woman"), old):
        # A smile lifts the cheeks and lips, so compare closed mouths only.
        peers = [skin for face, skin in zip(FACES, young) if face["sex"] == sex and not face.get("turned") and not face.get("grin")]
        shift = elder["shift"] - np.mean([p["shift"] for p in peers], axis=0)
        shift = np.stack([(shift[..., 0] - shift[:, ::-1, 0]) / 2, (shift[..., 1] + shift[:, ::-1, 1]) / 2], -1)
        moved = spots(shift, bones)
        wide = np.sum(moved[:, 0] * bones[:, 0]) / np.sum(bones[:, 0] ** 2)
        teeth, chin = spots(shift, [(0, -72), (0, -113.5)])[:, 1]
        level = np.interp(sy, [-113.5, -72, -2.5], [chin, teeth, moved[:2, 1].mean()])
        shifts.append(shift - np.stack([wide * sx, level], -1))

        log = lambda skin: np.log(np.maximum(skin["value"], 0.05))
        before = np.mean([log(p) for p in peers], axis=0)
        after = log(elder)
        broad = lambda v: ndi.gaussian_filter(v, 7 * FACE[4])
        fine = (after - broad(after)) - (before - broad(before))
        planes = broad(after) - broad(before)
        planes = (planes + planes[:, ::-1]) / 2
        planes -= np.median(planes[(a < 55) & (gy > -100) & (gy < 60)])
        # Leave out what belongs to the sitter: eyes, brows, nostrils and lips.
        keep = 1 - np.exp(-(((a - 31.5) / 14.5) ** 2 + ((gy + 2.5) / 6.0) ** 2) ** 2)
        brow = np.maximum(elder["hair"], np.max([p["hair"] for p in peers], axis=0))
        keep *= 1 - ndi.gaussian_filter(ndi.maximum_filter(brow, 7), 3).clip(0, 1)
        keep *= 1 - np.exp(-(((a - 9) / 10) ** 2 + ((gy + 44) / 6.5) ** 2) ** 2)
        keep *= 1 - np.exp(-((a / 25) ** 2 + ((gy + 74) / 11.5) ** 2) ** 3)
        jaw = (elder["edges"][..., 0] - 0.5) * JAW_RANGE
        jaw = ndi.map_coordinates(jaw, [(FACE[3] - gy) / SHAPE_STEP - 0.5, (gx - FACE[0]) / SHAPE_STEP - 0.5], order=1, mode="nearest")
        keep *= smoothstep(68, 60, a) * smoothstep(80, 62, gy) * smoothstep(1.5, 7, jaw)
        creases.append(np.clip((fine + 0.55 * planes) * keep, -CREASE_RANGE, CREASE_RANGE))
    shared = (shifts[0] + shifts[1]) / 2
    # The skull keeps its shape, and the painters disagree about ears.
    # Below the eyes keep to the middle. The shader lets the jowls down.
    free = smoothstep(58, 34, sy) * smoothstep(74, 60, ax)
    free *= 1 - smoothstep(-18, -40, sy) * smoothstep(30, 48, ax)
    shifts = [(0.5 * s + 0.5 * shared) * free[..., None] for s in shifts]
    save("creases.png", [c / CREASE_RANGE * 0.5 + 0.5 for c in creases] + [np.full_like(gx, 0.5)])
    for sex, s in zip(("man", "woman"), shifts):
        named = dict(brow=(36, 21), brow_tail=(52, 14), lid=(32, 2), nose=(0, -49), nostril=(18.5, -41), lip_top=(0, -63.5), lip_line=(0, -72),
                     lip_low=(0, -87), corner=(24, -72.5), cheek=(46, -40), jowl=(48, -88), chin=(0, -112))
        moved = np.round(spots(s, named.values()), 1)
        print(f"age, {sex}, millimeters out and up:", ", ".join(f"{n} {x:+.1f} {y:+.1f}" for n, (x, y) in zip(named, moved)))
    return [np.dstack([s / SHAPE_RANGE + 0.5, np.full((*sx.shape, 2), 0.5)]) for s in shifts]


def bake_mustache(skins):
    """Lift the one painted moustache off its lip, so that any man can wear it."""
    gx, gy = grid(FACE)
    worn = next(k for k, face in enumerate(FACES) if face.get("mustache"))
    donor = next(k for k, face in enumerate(FACES) if face["sex"] == "man" and face.get("ramp") == "dark")
    chart, bare = skins[worn]["chart"].copy(), skins[donor]["chart"]
    area = smoothstep(-49, -53, gy) * smoothstep(-77, -73, gy) * smoothstep(41, 35, abs(gx))
    top = np.interp(abs(gx), [0, 8, 16, 24, 31], [-55.5, -55.0, -57.0, -61.0, -67.5])
    # Stay off the lips, which start higher in the middle.
    area *= smoothstep(-1.0, 1.5, gy - np.interp(abs(gx), [0, 5, 12, 24, 34], [-63, -62, -65, -72.5, -77]))
    # Bristles over a soft shadow, clear of the nostrils and the cheek folds.
    grown = area * smoothstep(1.5, -1.5, gy - top) * smoothstep(33, 28, abs(gx))
    whiskers = grown * (0.45 + 0.55 * smoothstep(0.56, 0.36, chart[..., 0]))
    save("mustache.png", [np.round(chart[..., 0] * 255) / 255, whiskers, np.zeros_like(gx)])
    # Shave the lip with the closest painting's skin, at this painting's light.
    light = lambda c: ndi.gaussian_filter(c * (1 - area), 6 * FACE[4]) / np.maximum(ndi.gaussian_filter(1 - area, 6 * FACE[4]), 1e-3)
    shaved = bare[..., :3] + np.stack([light(chart[..., c]) - light(bare[..., c]) for c in range(3)], -1)
    chart[..., :3] += (shaved - chart[..., :3]) * area[..., None]
    save(f"face_{worn:02d}.png", [chart])


def bake_skin_ramps(skins):
    values = (np.arange(128) + 0.5) / 128 * 2
    ramps = {}
    for face, skin in zip(FACES, skins):
        ramps.setdefault(face.get("ramp"), []).append(skin["ramp"])
    fair, tan, brown, dark = (np.mean(ramps[k], axis=0) for k in ("fair", "tan", "brown", "dark"))
    def row(ramp, reference, chroma=1.0):
        return np.clip((values * reference)[:, None] + ramp * chroma, 0, 1)
    rows = [row(fair, 0.70, 0.74), row(fair, 0.64, 0.88), row(tan, 0.575), row((brown + tan) / 2, 0.505),
            row(brown, 0.43), row(dark, 0.36, 0.92), row(dark, 0.285, 0.76)]
    save("skin_ramps.png", [np.stack(rows)])


def save_proof(skins):
    """Average the registered plates. A doubled eye or lip means a landmark is off."""
    tiles = []
    for sex in ("man", "woman"):
        stack = [s["rgb"] / s["reference"] * 0.5 for f, s in zip(FACES, skins) if f["sex"] == sex and not f.get("turned")]
        mean = np.mean(stack, axis=0)
        tiles += [mean] + [(s + mean) / 2 for s in stack]
    width = max(len(tiles) // 2, 1)
    sheet = np.ones((765 * 2, 600 * (width + 1), 3))
    for i, tile in enumerate(tiles):
        r, c = divmod(i, width + 1)
        sheet[r * 765:(r + 1) * 765, c * 600:(c + 1) * 600] = tile
    PROOF.mkdir(exist_ok=True)
    Image.fromarray((sheet.clip(0, 1) * 255).astype(np.uint8)).resize((300 * (width + 1), 765)).save(PROOF / "portrait-registration.png")


def inside_polygon(points, shape, feather):
    big = Image.new("L", (shape[1] * 4, shape[0] * 4), 0)
    ImageDraw.Draw(big).polygon([(x * 4, y * 4) for x, y in points], fill=255)
    mask = np.asarray(big.resize((shape[1], shape[0]), Image.LANCZOS), float) / 255
    return ndi.gaussian_filter(mask, feather)


def largest_piece(alpha):
    pieces, count = ndi.label(alpha > 0.06)
    if count < 2:
        return alpha
    sizes = ndi.sum_labels(np.ones_like(alpha), pieces, range(1, count + 1))
    return alpha * (pieces == 1 + int(np.argmax(sizes)))


def dry_edge(gx, gy, seed):
    """Loose brush marks that end a bust before the edge of the picture."""
    noise = ndi.gaussian_filter(np.random.default_rng(seed).random(gx.shape), (1.2, 9))
    noise = (noise - noise.mean()) / noise.std()
    floor = -249 + 26 * (abs(gx) / 165) ** 3 + 2.6 * noise
    return smoothstep(floor - 1.2, floor + 1.2, gy) * smoothstep(171, 168, abs(gx) + 2.6 * noise)


def throat(face):
    """The painted collar and neck, level, in the bust window."""
    gx, gy = grid(BUST)
    plate = load(face["sheet"], face["box"])
    mesh, target = landmarks(face, plate[..., 3], 1.0)
    turn, offset = similarity(mesh[ANCHORS], target[ANCHORS])
    # The brushwork around the jaw was tuned at the size of the first sheets.
    shrink = min(1.0, 1.45 / abs(turn))
    if shrink < 1:
        plate = load(face["sheet"], face["box"], shrink)
        turn, offset = turn * shrink, offset * shrink
    neck = local(face["neck"], face, shrink)
    jaw = np.array(local(face["jaw_l"] + [face["center"][-1]] + face["jaw_r"][::-1], face, shrink))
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
    under = sample(shade, inner, source + 0.5) * (0.62 + 0.38 * smoothstep(-46, 0, rows - line)[..., None])
    plate = texture
    plate[..., :3] += (under * 0.94 - texture[..., :3]) * smoothstep(0, -7, rows - line)[..., None]
    side = smoothstep(left - 1, left + 1, cols) * smoothstep(right + 1, right - 1, cols)
    collar = np.interp(cols, [left, right], [neck[0][1], neck[-1][1]])
    plate[..., 3] = np.where(rows < collar, side, plate[..., 3])
    top = collar.min() - 400
    skin_mask = inside_polygon([(left - 4, top)] + [(neck[0][0] - 4, neck[0][1])] + neck[1:-1] + [(neck[-1][0] + 4, neck[-1][1]), (right + 4, top)], (h, w), 0.8)

    # Level the shoulders, turning about the base of the throat.
    scale = abs(turn)
    base = turn * complex(0, 125) + offset
    # Bring a leaning neck under the head, and broaden a narrow vignette.
    lean = ((left + right) / 2 - base.real) / scale
    reach = np.where(abs(gx) > 62, 62 + (abs(gx) - 62) / face.get("broaden", 1.0), abs(gx)) * np.sign(gx)
    at = scale * (reach + 0.8 * lean - 1j * (gy + 125)) + base
    rgba = sample(np.dstack([plate, skin_mask]), at.real, at.imag)
    return rgba[..., :3], largest_piece(rgba[..., 3]), rgba[..., 4], at, (h, w)


def flesh_chart(rgb, skin_area, skin):
    value = np.clip(rgb @ LUMA / skin["reference"] * 0.5, 0, 1)
    flesh = np.dstack(encode(rgb, value, skin["ramp"]))
    # Forget the old collar's color where it spills onto the throat.
    spill = smoothstep(0.5, 4.5, ndi.distance_transform_edt(skin_area > 0.5) / BUST[4])
    flesh[..., 1:] = 0.5 + (flesh[..., 1:] - 0.5) * spill[..., None]
    return flesh


def bake_collar(k, outfit, skin):
    gx, gy = grid(BUST)
    face = FACES[outfit["face"]]
    rgb, alpha, skin_area, at, (h, w) = throat(face)
    alpha = alpha * dry_edge(gx, gy, k)
    luma = rgb @ LUMA
    flesh = flesh_chart(rgb, skin_area, skin)
    # Cream shirts keep their paint. The dyed cloth is stored as a ratio.
    cream = np.zeros_like(luma)
    ratio = rgb[..., 2] / np.maximum(rgb[..., 0], 0.01)
    if face.get("cream") == "outlined":
        cream = sum(inside_polygon(shape, (h, w), 0.8) for shape in CREAM_COLLAR)
        cream = ndi.map_coordinates(cream, [at.imag - 0.5, at.real - 0.5], order=1).clip(0, 1)
        # The outline is approximate, so let the light paint settle its edge.
        warm = smoothstep(0.36, 0.46, ratio)
        near = ndi.maximum_filter(cream, 51) * warm * smoothstep(0.33, 0.43, ndi.gaussian_filter(luma, 1.0))
        cream = ndi.gaussian_filter(np.maximum(ndi.minimum_filter(cream, 15), near), 0.8)
    elif face.get("cream") == "light":
        cream = smoothstep(0.42, 0.52, luma) * smoothstep(0.36, 0.46, ratio) * smoothstep(0.98, 0.86, ratio)
        cream = ndi.grey_closing(ndi.median_filter(cream, 7), 9)
        cream = ndi.gaussian_filter(ndi.grey_opening(cream, 11), 0.9)
        cream *= smoothstep(face["cream_reach"] + 3, face["cream_reach"] - 3, abs(gx))
    # No dye shows between the shirt and the neck.
    if cream.any():
        joined = ndi.binary_closing((cream > 0.5) | (skin_area > 0.5), structure=np.ones((1, round(14 * BUST[4])))) & (gy > -175)
        pieces, count = ndi.label((alpha > 0.1) & (skin_area < 0.5) & ~joined & (cream < 0.5))
        sizes = ndi.sum_labels(alpha, pieces, range(1, count + 1))
        loose = np.isin(pieces, 1 + np.where(sizes < 0.05 * sizes.max())[0]) & (abs(gx) < 100)
        cream = np.maximum(cream, ndi.gaussian_filter(((joined | loose) & (skin_area <= 0.5)).astype(float), 0.8))
    dyed = (alpha > 0.9) & (skin_area < 0.1) & (cream < 0.1)
    dye = np.median(rgb[dyed], axis=0)
    # Quiet the stray complementary flecks, which turn garish when re-dyed.
    shade = luma / (dye @ LUMA)
    cloth = shade[..., None] * (1 + 0.10 * (rgb / dye / np.maximum(shade[..., None], 0.05) - 1).clip(-0.5, 0.6))
    # White board shows through the torn edge. Paint over it with the cloth beside it.
    rim = ndi.distance_transform_edt(alpha > 0.5) < 14 * BUST[4]
    if cream.any():
        rim |= ndi.distance_transform_edt(cream < 0.5) < 4 * BUST[4]
    torn = rim & (ndi.gaussian_filter(shade, 1.0) > 1.3)
    whole = (alpha > 0.9) & (skin_area < 0.1) & ~ndi.binary_dilation(torn, iterations=2)
    cloth = np.where(ndi.binary_dilation(torn, iterations=2)[..., None], extend(cloth, whole), cloth)
    cloth = np.clip(cloth / 2.5, 0, 1)
    paint = cloth * (1 - cream[..., None]) + rgb * cream[..., None]
    paint = np.where(skin_area[..., None] > 0.5, flesh, paint)
    save(f"bust_{k:02d}.png", [paint, alpha])
    save(f"bust_{k:02d}_mask.png", [skin_area > 0.5, cream, np.zeros_like(cream)])
    print(f"outfit {k} {outfit['name']}: dye", "#%02x%02x%02x" % tuple((dye * 255).astype(int)), flush=True)


def bake_jacket(k, outfit, skin):
    """An empty jacket over a borrowed throat."""
    gx, gy = grid(BUST)
    rgb, alpha, skin_area, _, _ = throat(FACES[outfit["face"]])
    bare = skin_area > 0.9
    flesh = extend(flesh_chart(rgb, skin_area, skin), ndi.binary_erosion(bare, iterations=3))
    image = Image.open(ROOT / "Source" / outfit["jacket"])
    coat = load(outfit["jacket"], (0, 0, *image.size), 0.5)
    # Draw in the shoulders, which these vignettes paint narrow.
    reach = np.where(abs(gx) < 62, abs(gx) / 0.42, 62 / 0.42 + (abs(gx) - 62) / 0.36) * np.sign(gx)
    px, py = (outfit["axis"] + reach) / 2, (outfit["top"] - (gy + 100) / 0.42) / 2
    coat = sample(coat, px, py) * (py > 0)[..., None]
    opening = inside_polygon([(x / 2, y / 2) for x, y in outfit["opening"]], (image.height // 2, image.width // 2), 0.5)
    opening = np.where(py > 0, ndi.map_coordinates(opening, [py - 0.5, px - 0.5], order=1, mode="nearest"), 1.0)
    neck = smoothstep(64.5, 62.5, abs(gx))
    skin_area = np.where(coat[..., 3] > 0.5, opening, 1.0) * neck
    paint = np.where(skin_area[..., None] > 0.5, flesh, coat[..., :3])
    cover = np.maximum(largest_piece(coat[..., 3]) * dry_edge(gx, gy, k), neck * (skin_area > 0.5))
    save(f"bust_{k:02d}.png", [paint, cover])
    save(f"bust_{k:02d}_mask.png", [skin_area > 0.5, np.ones_like(gx), np.zeros_like(gx)])
    print(f"outfit {k} {outfit['name']}: keeps its paint", flush=True)


def hair_values(rgb, solid):
    luma = rgb @ LUMA
    low, high = np.percentile(luma[solid], (2, 99))
    return np.clip((luma - low) / (high - low), 0, 1), low, high


def trimmings(style, plate):
    """Hats, bands, bows and combs, which keep their own paint."""
    x0, y0 = style["box"][:2]
    mask = np.zeros(plate.shape[:2])
    if "outline" in style:
        mask = inside_polygon([(x - x0, y - y0) for x, y in style["outline"]], mask.shape, 0.6)
        if style["name"] == "Headband Bouffant":
            mask *= smoothstep(0.30, 0.38, ndi.gaussian_filter(plate[..., :3] @ LUMA, 1))
    elif "dyed" in style:
        r, g, b = np.moveaxis(ndi.gaussian_filter(plate[..., :3], (1, 1, 0)), -1, 0)
        if style["dyed"] == "teal":
            mask = (b > r * 0.92) & (g > r * 1.02) & (g > 0.16)
        else:
            mask = (r > 0.40) & (r - b > 0.45 * r) & (r > 0.40)
        if "within" in style:
            rows, cols = np.mgrid[0:mask.shape[0], 0:mask.shape[1]]
            wx0, wy0, wx1, wy1 = style["within"]
            mask &= (cols > wx0 - x0) & (cols < wx1 - x0) & (rows > wy0 - y0) & (rows < wy1 - y0)
        mask = ndi.binary_closing(ndi.binary_opening(mask, iterations=1), iterations=5)
        pieces, count = ndi.label(mask)
        sizes = ndi.sum_labels(mask, pieces, range(1, count + 1))
        mask = np.isin(pieces, 1 + np.where(sizes > 0.05 * sizes.max())[0])
        mask = ndi.gaussian_filter(ndi.binary_fill_holes(mask).astype(float), 0.7)
    return mask


def bake_hair(k):
    style = HAIRS[k]
    hairline, tip, sides = style["hairline"], style["tip"], style["sides"]
    gx, gy = grid(HAIR)
    noise = ndi.gaussian_filter(np.random.default_rng(1960).random(gx.shape), (7, 1.0))
    noise = (noise - noise.mean()) / noise.std()
    plate = load(style["sheet"], style["box"])
    solid = plate[..., 3] > 0.5
    if "opening" in style:
        left, right = (x - style["box"][0] for x in style["opening"])
        fringe = style["fringe"] - style["box"][1]
    else:
        # Lower edge of the hairline over the brow, then the opening at the temples.
        fringe = np.median([np.where(solid[:, c])[0].max() for c in range(190, 330) if solid[:, c].any()])
        opening = []
        for r in (int(fringe) + d for d in range(55, 110, 5)):
            clear = ~solid[r]
            left, right = 260, 260
            while left > 0 and clear[left]:
                left -= 1
            while right < clear.size - 1 and clear[right]:
                right += 1
            opening.append((left, right))
        left, right = np.median(opening, axis=0)
    scale = 118.0 / (right - left)
    # Tighten the sides against the temples, leaving the crown at full width.
    tight = sides + (1 - sides) * smoothstep(38, 92, gy)
    t = np.where(abs(gx) > 59, 59 + (abs(gx) - 59) / tight, abs(gx)) * np.sign(gx)
    held = trimmings(style, plate)
    # Press a towering style down until it fits the window.
    crown, limit = hairline + fringe * scale, HAIR[3] - 5
    tall = np.where(gy > 100, 100 + (gy - 100) * max(1.0, (crown - 100) / (limit - 100)), gy)
    px, py = t / scale + (left + right) / 2, fringe - (tall - hairline) / scale
    rgba = sample(np.dstack([plate, held]), px, py)
    within = (px > 0) & (px < plate.shape[1]) & (py > 0) & (py < plate.shape[0])
    rgb, alpha, held = rgba[..., :3], rgba[..., 3] * within, rgba[..., 4] * within
    if tip is not None:
        # Cut the sideburns with a dry brush and clear the back of the ears.
        cut = tip + 5 * noise + 0.5 * np.maximum(68 - abs(gx), 0)
        cut = np.where(abs(gx) > 72, np.maximum(cut, -6 + 2 * noise), cut)
        alpha = alpha * np.maximum(smoothstep(cut - 2, cut + 3, gy), held > 0.5)
        # Hair behind the temples fills any opening outside the forehead.
        half = gx.shape[1] // 2
        for flip in (1, -1):
            row = alpha[:, ::flip][:, half:]
            outside = np.maximum.accumulate(row[:, ::-1], axis=1)[:, ::-1]
            back = outside * smoothstep(60, 63.5, np.abs(gx)[:, half:] + noise[:, half:]) * smoothstep(-6, 2, gy[:, half:])
            added = np.clip(back - row, 0, 1)
            rgb[:, ::flip][:, half:] *= 1 - 0.38 * added[..., None]
            row += added
    # Drop loose specks, which would land on a cheek.
    pieces, count = ndi.label(alpha > 0.5)
    sizes = ndi.sum_labels(alpha, pieces, range(1, count + 1))
    kept = np.isin(pieces, 1 + np.where(sizes > 0.02 * sizes.max())[0])
    alpha = alpha * ndi.binary_dilation(kept, iterations=3)
    edge = 1 / HAIR[4]
    alpha *= smoothstep(HAIR[2] + edge, HAIR[2] + 4, gy) * smoothstep(HAIR[1] - edge, HAIR[1] - 4, abs(gx)) * smoothstep(HAIR[3] - edge, HAIR[3] - 3, gy)
    strands = (alpha > 0.5) & (held < 0.1)
    value, _, _ = hair_values(rgb, strands)
    chart = np.dstack(encode(rgb, value, median_ramp(value[strands], rgb[strands])))
    if held.max() > 0.5:
        chart = np.where(held[..., None] > 0.5, rgb, chart)
        save(f"hair_{k:02d}_mask.png", [held])
    save(f"hair_{k:02d}.png", [chart, alpha])
    covered = alpha > 0.5
    print(f"hair {k} {style['name']}: {scale:.3f} mm/px, x {gx[covered].min():.0f}..{gx[covered].max():.0f}, y {gy[covered].min():.0f}..{gy[covered].max():.0f}, trim {held.mean():.3f}", flush=True)


def bake_hair_ramps():
    values, rows = (np.arange(128) + 0.5) / 128, []
    for name, gloss in PIGMENTS:
        style = next(s for s in HAIRS if s["name"] == name)
        plate = load(style["sheet"], style["box"])
        solid = plate[..., 3] > 0.9
        value, low, high = hair_values(plate[..., :3], solid)
        rows.append(np.clip((low + values * (high - low) * gloss)[:, None] + gloss * median_ramp(value[solid], plate[..., :3][solid]), 0, 1))
    save("hair_ramps.png", [np.stack(rows)])


def bake_outfit(k, skin):
    (bake_jacket if "jacket" in OUTFITS[k] else bake_collar)(k, OUTFITS[k], skin)


if __name__ == "__main__":
    wanted = sys.argv[1:] or ["faces", "outfits", "hair"]
    with ProcessPoolExecutor(max_workers=2) as pool:
        jobs = [pool.submit(bake_hair, k) for k in range(len(HAIRS))] if "hair" in wanted else []
        if "faces" in wanted or "outfits" in wanted:
            named = [(face, f"face_{k:02d}.png") for k, face in enumerate(FACES)] + [(face, None) for face in ELDERS]
            painted = list(pool.map(bake_face, *zip(*named)))
            young, old = painted[:len(FACES)], painted[len(FACES):]
            if "outfits" in wanted:
                needs = ("reference", "ramp")
                jobs += [pool.submit(bake_outfit, k, {n: young[o["face"]][n] for n in needs}) for k, o in enumerate(OUTFITS)]
            # One strip of proportions in FACES order, then the change of age for each sex.
            strip = [np.dstack([skin["shift"] / SHAPE_RANGE + 0.5, skin["edges"]]) for skin in young]
            save("shapes.png", [np.hstack(strip + bake_age(young, old))])
            bake_mustache(young)
            bake_skin_ramps(young)
            save_proof(young)
        for job in jobs:
            job.result()
    if "hair" in wanted:
        bake_hair_ramps()
