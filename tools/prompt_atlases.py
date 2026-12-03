# SPDX-License-Identifier: GPL-3.0-or-later
"""Prepare local XC:DE 2.0.0 prompt and graphics overrides."""
import argparse
import hashlib
import math
import os
import re
import struct
import tempfile
import zlib
from functools import lru_cache
from pathlib import Path


BUILD_ID = bytes.fromhex("BB7B2F62784F5FAA1282AA5F5C61EF168763DCD7")
PLAIN = {"minus": 2, "plus": 3, "x": 4, "y": 5, "a": 6, "b": 7, "lstick": 8,
         "rstick": 9, "move": 10, "look": 11, "l": 12, "r": 13, "zl": 14, "zr": 15,
         "up": 18, "down": 19, "left": 20, "right": 21}
GLOW = {"minus": 3, "plus": 4, "x": 5, "y": 6, "a": 7, "b": 8, "lstick": 9,
        "rstick": 10, "move": 11, "look": 12, "l": 13, "r": 14, "zl": 15, "zr": 16,
        "zl_alt": 19, "zr_alt": 20, "up": 24, "down": 25, "left": 26, "right": 27}
ATLASES = {
    "icon_button.wilay": (512, 256, 4, PLAIN),
    "icon_button_deco.wilay": (512, 256, 4, PLAIN),
    "icon_button_hud.wilay": (384, 192, 4, PLAIN),
    "button.wilay": (512, 256, 4, GLOW),
    "font_icon.wilay": (192, 280, 10, PLAIN),
}
TITLE_BUTTON = "mnu001_btn.wilay"
UPGRADE = "dlc/0100ff500e34b001/romfs"
GRAPHICS = "monolib/shader/lib_nx.ini"
STYLES = {"keyboard", "xbox", "playstation"}
KEYS = {"a": "E", "b": "SPACE", "x": "4", "y": "1", "l": "F", "r": "G",
        "zl": "Q", "zr": "R", "plus": "TAB", "lstick": "M", "rstick": "CTRL",
        "move": "@keys:WASD", "look": "@keys:IJKL", "up": "@wheelup", "down": "@wheeldown"}
BUTTONS = {"a", "b", "x", "y", "l", "r", "zl", "zr", "plus", "minus", "lstick", "rstick"}
ALIASES = {"confirm": "a", "back": "b"}
PAD_SOURCE = ("south", "east", "west", "north", "left_shoulder", "right_shoulder",
              "left_trigger", "right_trigger", "start", "back", "left_stick", "right_stick")
PAD_POP = ("b", "a", "y", "x", "l", "r", "zl", "zr", "plus", "minus", "lstick", "rstick")
PAD_LABELS = {
    "xbox": ("A", "B", "X", "Y", "LB", "RB", "LT", "RT", "@menu", "@view", "LS", "RS"),
    "playstation": ("@cross", "@circle", "@square", "@triangle", "L1", "R1", "L2", "R2",
                    "@menu", "@create", "L3", "R3"),
}
# Rounded stroke lettering on a 4 by 6 grid. Each path is a series of x/y pairs.
LETTERING = {
    "A": "062046 1333", "B": "06003041423303 03334445361606",
    "C": "4130100105103645", "D": "06003041453606", "E": "40000646 0343",
    "F": "400006 0343", "G": "41301001051036454323", "H": "0006 4046 0343",
    "I": "0040 2026 0646", "J": "0040 4045351505", "K": "0006 400346",
    "L": "000646", "M": "0600224046", "N": "06004640", "O": "103041453616050110",
    "P": "06003041423303", "Q": "103041453616050110 2446", "R": "06003041423303 2346",
    "S": "413010010213334435260605", "T": "0040 2026", "U": "000515354540",
    "V": "002640", "W": "0016243640", "X": "0046 4006", "Y": "002340 2326",
    "Z": "00400646", "0": "103041453616050110", "1": "012026 0646",
    "2": "01103041420646", "3": "0110304142334345361605", "4": "300444 4046",
    "5": "400003234445361605", "6": "4130100105103645443303", "7": "004016",
    "8": "1030414233030210 033344453616050403", "9": "433313020110304145361605",
    "+": "0343 2125", "-": "0343", ".": "2626", "/": "0640", "?": "01103041422224 2626",
}


def ini_sections(path):
    sections = {}
    current = None
    if not path.is_file():
        return sections
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        line = line.strip()
        if line.startswith("[") and line.endswith("]"):
            current = sections.setdefault(line[1:-1].casefold(), {})
        elif current is not None and "=" in line and not line.startswith(("#", ";")):
            key, value = line.rsplit("=", 1)
            current[key.strip().casefold()] = value.split("#", 1)[0].split(";", 1)[0].strip().casefold()
    return sections


def labels_for(style, config):
    if style == "keyboard":
        if not any(name.startswith("bindings.") for name in config):
            return KEYS
        mapping = {}
        switch = config.get("switch", {})
        bindings = dict(config.get("bindings.all", {}))
        bindings.update(config.get("bindings.menu", {}))
        aliases = {"return": "ENTER", "escape": "ESC", "backspace": "BACK", "left ctrl": "CTRL",
                   "right ctrl": "CTRL", "left shift": "SHIFT", "right shift": "SHIFT",
                   "mouse1": "@mouse1", "mouse2": "@mouse2", "mouse3": "@mouse3",
                   "wheelup": "@wheelup", "wheeldown": "@wheeldown",
                   "up": "@up", "down": "@down", "left": "@left", "right": "@right"}
        movement = {}
        for key, action in bindings.items():
            if any(marker in action for marker in ("@", " ", "+")):
                continue
            default = ALIASES.get(action, action[4:] if action.startswith("btn_") else "")
            target = switch.get(action, default)
            if target in BUTTONS or target in {"up", "down", "left", "right"}:
                mapping.setdefault(target, aliases.get(key, key.upper()))
            if len(key) == 1 and key.isascii() and key.isalnum():
                movement.setdefault(target, key.upper())
        for name, stick in (("move", "ls"), ("look", "rs")):
            keys = [movement.get(stick + "_" + direction, "") for direction in ("up", "left", "down", "right")]
            if all(keys):
                mapping[name] = "@keys:" + "".join(keys)
        return mapping
    positions = PAD_POP
    if config.get("pad", {}).get("label_abxy") in {"1", "true", "yes", "on"}:
        positions = ("a", "b", "x", "y") + positions[4:]
    remaps = config.get("padmap", {})
    assigned = [remaps.get(source, "default") for source in PAD_SOURCE]
    mapping = {}
    # Prefer an exact remap over a chord, then the normal physical layout.
    for mode in ("explicit", "chord", "default"):
        for target, mapped, label in zip(positions, assigned, PAD_LABELS[style]):
            chosen = ((mapped,) if mapped in BUTTONS else ()) if mode == "explicit" else (
                mapped.split("+") if mode == "chord" and "+" in mapped else
                (target,) if mode == "default" and mapped == "default" else ())
            for button in chosen:
                if button in BUTTONS:
                    mapping.setdefault(button, label)
    mapping.update(move="@stickl", look="@stickr", up="@up", down="@down", left="@left", right="@right")
    return mapping


def unpack_layout(path):
    data = path.read_bytes()
    wrapper = b""
    if data.startswith(b"xbc1"):
        wrapper = data[:48]
        version, unpacked, packed = struct.unpack_from("<III", data, 4)
        if version != 1 or unpacked > 32 * 1024 * 1024 or packed > len(data) - 48:
            raise ValueError(f"Unsupported compressed layout {path.name}")
        data = zlib.decompress(data[48:48 + packed])
        if len(data) != unpacked:
            raise ValueError(f"Wrong decompressed size for {path.name}")
    if not data.startswith(b"LAHD") or len(data) < 0x1000:
        raise ValueError(f"Unsupported atlas {path.name}")
    table = struct.unpack_from("<I", data, 36)[0]
    relative, count = struct.unpack_from("<II", data, table)
    if count != 1:
        raise ValueError(f"Expected a single texture in {path.name}")
    _, offset, size = struct.unpack_from("<III", data, table + relative)
    start = table + offset
    end = start + size
    if start >= end or end > len(data) or data[end - 4:end] != b"LBIM":
        raise ValueError(f"Missing texture footer in {path.name}")
    _, _, width, height, depth, dims, fmt, levels, _ = struct.unpack_from("<9I", data, end - 40)
    if (depth, dims) != (1, 1) or fmt not in {68, 77} or not (1 <= levels <= 12):
        raise ValueError(f"Unsupported texture geometry in {path.name}")
    return bytearray(data), wrapper, start, end - 40, width, height, fmt, levels


def block_layout(width, height, max_gob_height):
    row_bytes = ((width + 3) // 4) * 16
    rows = (height + 3) // 4
    gob_height = 1
    while gob_height < max_gob_height and rows > gob_height * 8:
        gob_height *= 2
    stride = (row_bytes + 63) // 64
    size = ((rows + 8 * gob_height - 1) // (8 * gob_height)) * stride * gob_height * 512
    return stride, gob_height, size


def block_offset(x, y, stride, gob_height):
    xb = x * 16
    gob = (y // (8 * gob_height)) * stride * gob_height + (xb // 64) * gob_height + (y % (8 * gob_height)) // 8
    return gob * 512 + (xb % 64 // 32) * 256 + (y % 8 // 2) * 64 + (xb % 32 // 16) * 32 + (y % 2) * 16


FACE_COLORS = {
    "playstation": {"@cross": (113, 185, 255), "@circle": (255, 111, 127),
                    "@square": (244, 150, 224), "@triangle": (105, 238, 193)},
    "xbox": {"A": (143, 233, 106), "B": (255, 110, 112),
             "X": (112, 183, 255), "Y": (255, 217, 101)},
    "keyboard": {},
}
ACCENTS = {"playstation": (139, 175, 220), "xbox": (151, 197, 145), "keyboard": (119, 211, 238)}
INK = (248, 250, 255)
DIRECTIONS = {"@up": (0, -1), "@down": (0, 1), "@left": (-1, 0), "@right": (1, 0)}


def rounded_box(x, y, half_width, half_height, radius):
    dx = max(abs(x) - half_width + radius, 0)
    dy = max(abs(y) - half_height + radius, 0)
    return dx * dx + dy * dy <= radius * radius


def stroke(x, y, start, end, width):
    vx, vy = end[0] - start[0], end[1] - start[1]
    dx, dy = x - start[0], y - start[1]
    length = vx * vx + vy * vy
    t = max(0, min(1, (dx * vx + dy * vy) / length)) if length else 0
    return (dx - vx * t) ** 2 + (dy - vy * t) ** 2 <= width * width


@lru_cache(maxsize=128)
def letter_paths(label, width, height):
    label = label[:6].upper()
    advance = 6.2
    scale = min(height / 6, width / (len(label) * advance - 2.2))
    segments = []
    for i, char in enumerate(label):
        origin = (i - (len(label) - 1) / 2) * advance - 2
        for path in LETTERING.get(char, LETTERING["?"]).split():
            points = [((int(px) + origin) * scale, (int(py) - 3) * scale)
                      for px, py in zip(path[::2], path[1::2])]
            segments.extend(zip(points, points[1:]))
    return max(.017, scale * .58), segments


def lettering(x, y, label, width=.57, height=.32):
    if abs(x) > width / 2 + .04 or abs(y) > height / 2 + .04:
        return False
    weight, segments = letter_paths(label, width, height)
    return any(stroke(x, y, start, end, weight) for start, end in segments)


def shell(x, y, width, height, radius, accent):
    if not rounded_box(x, y, width, height, radius):
        return (5, 9, 17, 210) if rounded_box(x, y - .018, width + .026, height + .028, radius + .025) else (0, 0, 0, 0)
    if not rounded_box(x, y, width - .031, height - .031, radius - .021):
        return (*accent, 255)
    shade = round(30 - y * 18)
    return (shade - 8, shade - 3, shade + 7, 255)


def arrow(x, y, direction):
    dx, dy = direction
    forward = x * dx + y * dy
    across = x * dy - y * dx
    return -.15 <= forward <= .17 and abs(across) <= (.20 - forward) * .64


def glyph_pixel(x, y, label, style):
    accent = ACCENTS[style]
    if label.startswith("@keys:"):
        for key, (cx, cy) in zip(label[6:], ((0, -.143), (-.277, .143), (0, .143), (.277, .143))):
            px, py = x - cx, y - cy
            if abs(px) <= .138 and abs(py) <= .138:
                if lettering(px, py, key, .116, .122):
                    return (*INK, 255)
                return shell(px, py, .124, .124, .048, accent)
        return (0, 0, 0, 0)
    if label.startswith(("@mouse", "@wheel")):
        bg = shell(x, y, .27, .403, .208, accent)
        if rounded_box(x, y + .14, .196, .204, .15):
            if label == "@mouse1" and x < -.032 or label == "@mouse3" and x > .032:
                return (*accent, 255)
            if (label == "@mouse2" or label.startswith("@wheel")) and rounded_box(x, y + .17, .043, .091, .035):
                return (*INK, 255)
            if abs(x) < .017 or abs(y - .043) < .016:
                return (7, 12, 22, 255)
        if label.startswith("@wheel") and arrow(x * 2.1, (y - .17) * 2.1, DIRECTIONS["@" + label[6:]]):
            return (*accent, 255)
        return bg
    if label in DIRECTIONS:
        if style == "keyboard":
            return (*INK, 255) if arrow(x, y, DIRECTIONS[label]) else shell(x, y, .37, .32, .11, accent)
        dx, dy = DIRECTIONS[label]
        dpad = (rounded_box(x, y, .405, .15, .08) or rounded_box(x, y, .15, .405, .08))
        if not dpad:
            return (0, 0, 0, 0)
        if arrow((x - dx * .237) * 1.8, (y - dy * .237) * 1.8, (dx, dy)):
            return (*INK, 255)
        return (*(accent if x * dx + y * dy > .105 else (39, 49, 64)), 255)
    if label.startswith("@stick"):
        if lettering(x, y, label[-1], .24, .28):
            return (*INK, 255)
        if .260 <= math.hypot(x, y) <= .294:
            return (*accent, 255)
        return shell(x, y, .397, .397, .397, accent)
    if label in FACE_COLORS[style]:
        color = FACE_COLORS[style][label]
        if label == "@cross":
            mark = stroke(x, y, (-.143, -.143), (.143, .143), .038) or stroke(x, y, (-.143, .143), (.143, -.143), .038)
        elif label == "@circle":
            mark = .140 <= math.hypot(x, y) <= .222
        elif label == "@square":
            mark = rounded_box(x, y, .183, .183, .037) and not rounded_box(x, y, .111, .111, .015)
        elif label == "@triangle":
            top, left, right = (0, -.207), (-.194, .155), (.194, .155)
            mark = any(stroke(x, y, a, b, .037) for a, b in ((top, left), (top, right), (left, right)))
        else:
            mark = lettering(x, y, label, .39, .38)
        return (*color, 255) if mark else shell(x, y, .402, .402, .402, accent)
    if label in {"@menu", "@view", "@create"}:
        if label == "@menu":
            mark = abs(x) < .174 and min(abs(y - k) for k in (-.125, 0, .125)) < .027
        elif label == "@view":
            mark = any(.076 < max(abs(x - k), abs(y + k)) < .117 for k in (-.067, .067))
        else:
            mark = any(stroke(x, y, (k * .063, .045), (k * .164, -.15 + abs(k) * .063), .027)
                       for k in (-1, 0, 1))
        return (*INK, 255) if mark else shell(x, y, .413, .272, .125, accent)
    width = min(.415, .290 + .022 * (len(label) - 1)) if style == "keyboard" else .324
    if lettering(x, y, label, min(width * 1.42, .65), .30):
        return (*INK, 255)
    return shell(x, y, width, .305 if style == "keyboard" else .285, .095, accent)


@lru_cache(maxsize=128)
def icon(style, label, width, height):
    # Sample in pixel space, and blend edges with premultiplied coverage.
    scale = min(width, height)
    pixels = []
    for y in range(height):
        for x in range(width):
            samples = [glyph_pixel((x + dx - width / 2) / scale, (y + dy - height / 2) / scale, label, style)
                       for dx, dy in ((.25, .25), (.25, .75), (.75, .25), (.75, .75))]
            alpha = sum(p[3] for p in samples)
            rgb = tuple(round(sum(p[c] * p[3] for p in samples) / alpha) if alpha else 0 for c in range(3))
            pixels.append((*rgb, round(alpha / 4)))
    return pixels


def color_endpoints(pixels):
    visible = [p[:3] for p in pixels if p[3] > 0]
    if not visible:
        return (0, 0, 0), (0, 0, 0)
    brightness = lambda rgb: 3 * rgb[0] + 6 * rgb[1] + rgb[2]
    return min(visible, key=brightness), max(visible, key=brightness)


def color_indices(pixels, start, end, weights):
    ramp = [tuple((a * (64 - w) + b * w + 32) // 64 for a, b in zip(start, end)) for w in weights]
    return [min(range(4), key=lambda i: sum((p[c] - ramp[i][c]) ** 2 for c in range(3))) if p[3] else 0
            for p in pixels]


def bc7(pixels):
    """BC7 mode 5, which fits a separate ramp for color and alpha."""
    weights = (0, 21, 43, 64)
    start, end = color_endpoints(pixels)
    rgb = [tuple(c >> 1 for c in endpoint) for endpoint in (start, end)]
    expanded = [tuple(c << 1 | c >> 6 for c in endpoint) for endpoint in rgb]
    colors = color_indices(pixels, *expanded, weights)
    alpha = [min(p[3] for p in pixels), max(p[3] for p in pixels)]
    opacity = [min(range(4), key=lambda i: abs((p[3] - alpha[0]) * 64 - (alpha[1] - alpha[0]) * weights[i]))
               for p in pixels]
    for endpoints, indices in ((rgb, colors), (alpha, opacity)):
        if indices[0] >= 2:
            endpoints.reverse()
            indices[:] = [3 - i for i in indices]
    bits, shift = 32, 8
    fields = [(value, 7) for pair in zip(*rgb) for value in pair] + [(value, 8) for value in alpha]
    fields += [(index, 1 if i == 0 else 2) for indices in (colors, opacity) for i, index in enumerate(indices)]
    for value, count in fields:
        bits |= value << shift
        shift += count
    return bits.to_bytes(16, "little")


def bc3(pixels):
    start, end = color_endpoints(pixels)
    indices = color_indices(pixels, end, start, (0, 64, 21, 43))
    order = (0, 2, 3, 4, 5, 6, 7, 1)
    alpha = sum(order[round((255 - p[3]) * 7 / 255)] << (3 * i) for i, p in enumerate(pixels))
    color = sum(index << (2 * i) for i, index in enumerate(indices))
    def rgb565(rgb):
        r, g, b = rgb
        return (r >> 3) << 11 | (g >> 2) << 5 | (b >> 3)
    return b"\xff\x00" + alpha.to_bytes(6, "little") + struct.pack("<HHI", rgb565(end), rgb565(start), color)


def replace_atlas(path, expected, bindings, style):
    data, wrapper, start, stop, width, height, fmt, levels = unpack_layout(path)
    want_width, want_height, columns, rows, max_gob_height, cells = expected
    if (width, height) != (want_width, want_height):
        raise ValueError(f"Unexpected packed dimensions in {path.name}")
    offset = start
    for level in range(levels):
        w, h = max(1, width >> level), max(1, height >> level)
        stride, bh, size = block_layout(w, h, max_gob_height)
        cell_w, cell_h = w // columns, h // rows
        if min(cell_w, cell_h) < 4 or cell_w % 4 or cell_h % 4 or offset + size > stop:
            break
        for button, index in cells.items():
            label = bindings.get(button.removesuffix("_alt"))
            if not label:
                continue
            pixels = icon(style, label, cell_w, cell_h)
            ox, oy = (index % columns) * (cell_w // 4), (index // columns) * (cell_h // 4)
            for by in range(cell_h // 4):
                for bx in range(cell_w // 4):
                    block = [pixels[(4 * by + y) * cell_w + 4 * bx + x] for y in range(4) for x in range(4)]
                    at = offset + block_offset(ox + bx, oy + by, stride, bh)
                    data[at:at + 16] = bc7(block) if fmt == 77 else bc3(block)
        offset += size
    if not wrapper:
        return data
    compressed = zlib.compress(data)
    header = bytearray(wrapper)
    struct.pack_into("<I", header, 12, len(compressed))
    output = header + compressed
    output.extend(b"\0" * (-len(output) % 16))
    return output


def graphics_overrides(options):
    changes = {}
    resolution = options.get("scene_resolution", "dynamic")
    if resolution == "full":
        changes["red_Auto"] = "off"
    elif resolution == "high":
        changes.update({"red_AtMinX": "0.90", "red_AtMinY": "0.90"})
    if options.get("motion_blur") == "off":
        changes["blur2"] = "off"
    if options.get("effects_quality") == "reduced":
        changes.update({"shadowHalf": "on", "ssr": "off"})
    return changes


def patch_graphics(path, changes):
    data = path.read_bytes()
    for name, value in changes.items():
        pattern = rb"(?m)^(" + name.encode("ascii") + rb"\s*=[ \t]*)[^;#\r\n]+"
        data, count = re.subn(pattern, lambda match: match[1] + value.encode("ascii"), data)
        if count != 1:
            raise ValueError(f"Could not identify {name} in {path.name}")
    return data


def write_cached(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as pending:
        name = Path(pending.name)
        try:
            pending.write(data)
            pending.close()
            name.replace(path)
        finally:
            name.unlink(missing_ok=True)


def prepare(install, volume, requested=None):
    with (install / "exefs/main").open("rb") as exe:
        header = exe.read(0x54)
    if header[:4] != b"NSO0" or header[0x40:0x54] != BUILD_ID:
        raise ValueError("Unsupported XC:DE main build for button atlas replacement")
    controls = install / "controls.ini"
    ini = ini_sections(controls)
    style = requested or ini.get("prompts", {}).get("style", "auto")
    style = {"ps": "playstation", "ps4": "playstation", "ps5": "playstation",
             "dualsense": "playstation", "kbm": "keyboard"}.get(style, style)
    if style == "auto":
        last_device = install / "monado-data" / "prompt-device.txt"
        known = STYLES | {"switch"}
        previous = last_device.read_text(encoding="utf-8").strip() if last_device.is_file() else ""
        managed_pad = os.environ.get("RECOMPLAUNCHER_PAD", "").lower()
        if previous in known:
            style = previous
        else:
            style = managed_pad if managed_pad in known else "keyboard"
    bindings = labels_for(style, ini) if style in STYLES else {}
    changes = graphics_overrides(ini_sections(install / "nxrt.ini").get("nvnhle", {}))
    source = install / (UPGRADE if volume == "upgrade" else "romfs")
    if not source.is_dir():
        return None
    key = hashlib.sha256(Path(__file__).read_bytes())
    key.update(repr((style, sorted(bindings.items()), sorted(changes.items()))).encode("utf-8"))
    layouts = {}
    if bindings:
        for name, (w, h, rows, cells) in ATLASES.items():
            if volume == "upgrade" and name == "button.wilay":
                continue
            dimensions = (w * 2, h * 2) if volume == "upgrade" else (w, h)
            max_height = 8 if name == "font_icon.wilay" and volume == "base" else 16
            layouts[f"menu/image/{name}"] = (*dimensions, 8, rows, max_height, cells)
        layouts[f"menu/image/{TITLE_BUTTON}"] = (32, 32, 1, 1, 8, {"plus": 0})
    paths = list(layouts)
    if changes:
        paths.append(GRAPHICS)
    if not paths:
        return None
    for name in paths:
        key.update((source / name).read_bytes())
    destination = install / "monado-data" / "game-overrides" / volume / key.hexdigest()[:20]
    for name in paths:
        output = destination / name
        if output.is_file():
            continue
        data = patch_graphics(source / name, changes) if name == GRAPHICS else (
            replace_atlas(source / name, layouts[name], bindings, style))
        write_cached(output, data)
    return destination


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("install", type=Path)
    parser.add_argument("--volume", choices=("base", "upgrade"), required=True)
    parser.add_argument("--style", choices=sorted(STYLES | {"switch", "auto"}))
    args = parser.parse_args()
    try:
        result = prepare(args.install.resolve(), args.volume, args.style)
    except (OSError, ValueError, struct.error, zlib.error) as error:
        parser.exit(1, f"Could not prepare native button prompts: {error}\n")
    if result is not None:
        print(result)


if __name__ == "__main__":
    main()
