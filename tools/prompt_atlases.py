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
from pathlib import Path


BUILD_ID = bytes.fromhex("BB7B2F62784F5FAA1282AA5F5C61EF168763DCD7")
PLAIN = {"minus": 2, "plus": 3, "x": 4, "y": 5, "a": 6, "b": 7, "lstick": 8,
         "rstick": 9, "l": 12, "r": 13, "zl": 14, "zr": 15}
GLOW = {"minus": 3, "plus": 4, "x": 5, "y": 6, "a": 7, "b": 8, "lstick": 9,
        "rstick": 10, "l": 13, "r": 14, "zl": 15, "zr": 16, "zl_alt": 19, "zr_alt": 20}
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
        "zl": "Q", "zr": "R", "plus": "TAB", "lstick": "M", "rstick": "CTRL"}
BUTTONS = {"a", "b", "x", "y", "l", "r", "zl", "zr", "plus", "minus", "lstick", "rstick"}
ALIASES = {"confirm": "a", "back": "b"}
PAD_SOURCE = ("south", "east", "west", "north", "left_shoulder", "right_shoulder",
              "left_trigger", "right_trigger", "start", "back", "left_stick", "right_stick")
PAD_POP = ("b", "a", "y", "x", "l", "r", "zl", "zr", "plus", "minus", "lstick", "rstick")
PAD_LABELS = {
    "xbox": ("A", "B", "X", "Y", "LB", "RB", "LT", "RT", "MENU", "VIEW", "LS", "RS"),
    "playstation": ("@cross", "@circle", "@square", "@triangle", "L1", "R1", "L2", "R2",
                    "OPT", "CREATE", "L3", "R3"),
}
FONT = {
    "A": "0255755", "B": "0656566", "C": "0344443", "D": "0655556",
    "E": "0746747", "F": "0746744", "G": "0347543", "H": "0557555",
    "I": "0722227", "J": "0111152", "K": "0556655", "L": "0444447",
    "M": "0577555", "N": "0577755", "O": "0255552", "P": "0656444",
    "Q": "0255573", "R": "0656655", "S": "0342146", "T": "0722222",
    "U": "0555557", "V": "0555552", "W": "0555775", "X": "0552555",
    "Y": "0552222", "Z": "0712427", "0": "0255552", "1": "0262227",
    "2": "0612427", "3": "0612126", "4": "0557111", "5": "0746126",
    "6": "0346552", "7": "0712244", "8": "0252522", "9": "0253116",
    "+": "0027200", "-": "0007000", "?": "0612020",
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
                   "mouse1": "LMB", "mouse2": "MMB", "mouse3": "RMB"}
        for key, action in bindings.items():
            if any(marker in action for marker in ("@", " ", "+")):
                continue
            default = ALIASES.get(action, action[4:] if action.startswith("btn_") else "")
            target = switch.get(action, default)
            if target in BUTTONS and target not in mapping:
                mapping[target] = aliases.get(key, key.upper())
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


def glyph_pixel(x, y, label, wide):
    x, y = x - .5, y - .5
    if wide:
        ax, ay = max(abs(x) - .30, 0), max(abs(y) - .22, 0)
        distance = math.hypot(ax, ay)
        inside, edge = distance <= .11, distance >= .065
    else:
        distance = math.hypot(x, y)
        inside, edge = distance <= .39, distance >= .348
    if not inside:
        return 0
    if edge:
        return 255
    if label == "@cross":
        return 255 if max(abs(x), abs(y)) < .205 and min(abs(x-y), abs(x+y)) < .047 else 0
    if label == "@circle":
        return 255 if .145 < math.hypot(x, y) < .205 else 0
    if label == "@square":
        return 255 if .14 < max(abs(x), abs(y)) < .195 else 0
    if label == "@triangle":
        extent = (y + .213) * .59
        return 255 if 0 <= extent and y <= .173 and abs(x) <= extent and (
            y > .115 or abs(x) > extent - .064) else 0
    label = (label[:6] or "?").upper()
    units = len(label) * 4 - 1
    scale = min(.072, .65 / units)
    col, row = math.floor(x / scale + units / 2), math.floor(y / scale + 3.5)
    if row < 0 or row > 6 or col < 0 or col >= units or col % 4 == 3:
        return 0
    bits = int(FONT.get(label[col // 4], FONT["?"])[row])
    return 255 if bits & (1 << (2 - col % 4)) else 0


def icon(label, width, height):
    # Supersample the small marks so diagonals stay readable at HUD size.
    wide = len(label) > 1 and not label.startswith("@")
    return [round(sum(glyph_pixel((x + dx) / width, (y + dy - (height - width) / 2) / width, label, wide)
                      for dx, dy in ((.25, .25), (.25, .75), (.75, .25), (.75, .75))) / 4)
            for y in range(height) for x in range(width)]


def bc7(alpha):
    """BC7 mode 6, with white RGB endpoints and a linear alpha ramp."""
    weights = (0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64)
    indices = [min(range(16), key=lambda j: abs(weights[j] * 255 - a * 64)) for a in alpha]
    ends = (0, 127)
    if indices[0] >= 8:
        ends = ends[::-1]
        indices = [15 - i for i in indices]
    bits, shift = 64, 7
    for value, count in ([(127, 7)] * 6 + [(x, 7) for x in ends] + [(0, 1)] * 2 +
                         [(index, 3 if i == 0 else 4) for i, index in enumerate(indices)]):
        bits |= value << shift
        shift += count
    return bits.to_bytes(16, "little")


def bc3(alpha):
    order = (0, 2, 3, 4, 5, 6, 7, 1)
    bits = sum(order[round((255 - a) * 7 / 255)] << (3 * i) for i, a in enumerate(alpha))
    return b"\xff\x00" + bits.to_bytes(6, "little") + b"\xff\xff\xff\xff\x00\x00\x00\x00"


def replace_atlas(path, expected, bindings):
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
            pixels = icon(label, cell_w, cell_h)
            ox, oy = (index % columns) * (cell_w // 4), (index // columns) * (cell_h // 4)
            for by in range(cell_h // 4):
                for bx in range(cell_w // 4):
                    alpha = [pixels[(4 * by + y) * cell_w + 4 * bx + x] for y in range(4) for x in range(4)]
                    at = offset + block_offset(ox + bx, oy + by, stride, bh)
                    data[at:at + 16] = bc7(alpha) if fmt == 77 else bc3(alpha)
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
    key.update(repr((sorted(bindings.items()), sorted(changes.items()))).encode("utf-8"))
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
            replace_atlas(source / name, layouts[name], bindings))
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
