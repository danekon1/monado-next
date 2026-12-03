# SPDX-License-Identifier: GPL-3.0-or-later
import struct
import sys
import tempfile
import unittest
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from prompt_atlases import (  # noqa: E402
    block_layout, block_offset, graphics_overrides, labels_for, patch_graphics, replace_atlas, unpack_layout,
)


class PromptAtlasTests(unittest.TestCase):
    def test_replacing_one_glyph_preserves_the_compressed_layout(self):
        stride, gob_height, size = block_layout(64, 32, 8)
        start = 0x1000
        raw = bytearray(start + size + 40)
        raw[:4] = b"LAHD"
        struct.pack_into("<I", raw, 36, 0x80)
        struct.pack_into("<II", raw, 0x80, 0x18, 1)
        struct.pack_into("<III", raw, 0x98, 0, start - 0x80, size + 40)
        struct.pack_into("<9I4s", raw, start + size, 0, 0, 64, 32, 1, 1, 77, 1, 0, b"LBIM")
        compressed = zlib.compress(raw)
        header = struct.pack("<4sIIII28s", b"xbc1", 1, len(raw), len(compressed), 42, b"example.wilay")

        with tempfile.TemporaryDirectory() as temp:
            source, output = Path(temp) / "source.wilay", Path(temp) / "output.wilay"
            source.write_bytes(header + compressed)
            output.write_bytes(replace_atlas(source, (64, 32, 8, 4, 8, {"a": 6}), {"a": "@circle"}, "playstation"))
            patched, wrapper, data_start, stop, width, height, fmt, levels = unpack_layout(output)
        self.assertEqual(wrapper[16:], header[16:])
        self.assertEqual((data_start, stop, width, height, fmt, levels), (start, start + size, 64, 32, 77, 1))
        changed = {i for i in range(0, size, 16) if raw[start + i:start + i + 16] != patched[start + i:start + i + 16]}
        self.assertEqual(changed, {block_offset(x, y, stride, gob_height) for x in (12, 13) for y in (0, 1)})

    def test_native_glyphs_follow_controller_position_and_remaps(self):
        self.assertEqual(labels_for("playstation", {})["a"], "@circle")
        self.assertEqual(labels_for("xbox", {"pad": {"label_abxy": "1"}})["a"], "A")
        self.assertEqual(labels_for("playstation", {"padmap": {"right_shoulder": "a"}})["a"], "R1")

    def test_graphics_patch_changes_only_selected_game_keys(self):
        self.assertEqual(graphics_overrides({}), {})
        with tempfile.TemporaryDirectory() as temp:
            config = Path(temp) / "lib_nx.ini"
            config.write_bytes(
                b"red_Auto=on\r\nred_AtMinX=0.82\r\nred_AtMinY=0.82\r\nblur2=on\r\nblur2Str=10.0\r\n"
                b"shadowHalf=off\r\nssr = on\r\nssrIntensity=1.0\r\n"
            )
            changes = graphics_overrides({
                "scene_resolution": "full", "motion_blur": "off", "effects_quality": "reduced",
            })
            self.assertEqual(patch_graphics(config, changes),
                             b"red_Auto=off\r\nred_AtMinX=0.82\r\nred_AtMinY=0.82\r\nblur2=off\r\nblur2Str=10.0\r\n"
                             b"shadowHalf=on\r\nssr = off\r\nssrIntensity=1.0\r\n")
