# SPDX-License-Identifier: GPL-3.0-or-later
import hashlib
import struct
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

# The portable upstream Python uses a ._pth file and omits the checkout from sys.path.
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from tools import check_nup


def fixture(*, order=(0, 1, 2), build=check_nup.MAIN_BUILD, compressed=False):
    main = bytearray(0x100)
    main[:4] = b"NSO0"
    main[0x40:0x54] = bytes.fromhex(build)
    modules = {name: bytes(main) for name in check_nup.MODULES}
    payloads = {**modules, "main.npdm": b"META", "dlcver.bin": b"2.0.0\0"}
    directories = [
        ("program", ["exefs"]), ("exefs", list(modules) + ["main.npdm"]),
        ("base", ["basefs"]), ("basefs", ["bdat", "menu"]), ("bdat", []), ("menu", []),
        ("upgrade", ["upgradefs"]), ("upgradefs", ["dlcver.bin"]),
    ]
    packages = [
        (check_nup.PROGRAM, 0, 1, 0xFFFFFFFF, 0, 0),
        (0x0400FF500E34A000, 2, 0xFFFFFFFF, 3, 0, 0),
        (check_nup.UPGRADE, 6, 0xFFFFFFFF, 7, 0, 2),
    ]
    pool = bytearray()

    def name_record(name):
        start = len(pool)
        pool.extend(name.encode())
        return start, len(pool) - start

    names = [name for name, _ in directories] + list(payloads)
    children = []
    dirs = bytearray()
    for name, entries in directories:
        dirs.extend(struct.pack("<IIIIQ", *name_record(name), len(children), len(entries), 0))
        children.extend(names.index(child) for child in entries)
    children = b"".join(struct.pack("<I", child) for child in children)
    file_names = {name: name_record(name) for name in payloads}
    pool_start = 0x30 + 0x40 * len(packages) + len(dirs) + 0x50 * len(payloads) + len(children)
    blob_start = (0x80 + pool_start + len(pool) + 15) & ~15
    blob = bytearray()
    files = bytearray()
    for name, payload in payloads.items():
        wire, codec = payload, 0
        if compressed and name == "main":
            import zstandard
            wire, codec = zstandard.ZstdCompressor().compress(payload), 1
        blob.extend(bytes((-len(blob)) % 16))
        files.extend(struct.pack("<IIQQQ32sB15x", *file_names[name], len(payload),
                                 blob_start + len(blob), len(wire), hashlib.sha256(payload).digest(), codec))
        blob.extend(wire)
    toc = bytearray(struct.pack("<4sIQQQQQ", b"TOC\x01", len(packages), len(directories), len(payloads),
                                pool_start, len(pool), 0))
    for index in order:
        toc.extend(struct.pack("<QIIIIB39x", *packages[index]))
    toc.extend(dirs + files + children + pool)
    header = struct.pack("<4sHHQQ32sQQII48x", b"NUP\x01", 0x80, 1, 0x80, len(toc),
                         hashlib.sha256(toc).digest(), blob_start, blob_start + len(blob), len(packages), 0)
    module_hashes = {name: hashlib.sha256(payload).hexdigest() for name, payload in modules.items()}
    data = bytearray(header + toc + bytes(blob_start - 0x80 - len(toc)) + blob)
    return data, module_hashes


class CheckNupTests(unittest.TestCase):
    def inspect_fixture(self, data, module_hashes):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "synthetic.nup"
            path.write_bytes(data)
            with patch.object(check_nup, "MODULES", module_hashes):
                return check_nup.inspect(path)

    def test_raw_and_reordered_packages(self):
        for order, expected in [((0, 1, 2), [0, 1, 2]), ((1, 2, 0), [2, 0, 1])]:
            with self.subTest(order=order):
                roles = self.inspect_fixture(*fixture(order=order))
                self.assertEqual([role[0] for role in roles.values()], expected)

    def test_compressed_main(self):
        try:
            import zstandard  # noqa: F401
        except ImportError:
            self.skipTest("zstandard is required for the compressed fixture")
        self.assertEqual(self.inspect_fixture(*fixture(compressed=True))["Switch 2 program"][0], 0)

    def test_wrong_build(self):
        with self.assertRaisesRegex(ValueError, "Unsupported build"):
            self.inspect_fixture(*fixture(build="01" * 20))

    def test_mutated_toc(self):
        data, hashes = fixture()
        data[0x90] ^= 1
        with self.assertRaisesRegex(ValueError, "contents checksum"):
            self.inspect_fixture(data, hashes)

    def test_mutated_payload(self):
        data, hashes = fixture()
        data[-1] ^= 1
        with self.assertRaisesRegex(ValueError, "payload checksum"):
            self.inspect_fixture(data, hashes)
