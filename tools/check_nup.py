# SPDX-License-Identifier: GPL-3.0-or-later
"""Check the retail NUP and the three content roles required by the Windows baseline."""

import argparse
import hashlib
import os
import struct
from pathlib import Path


PROGRAM = 0x0400FF500E34A001
BASE_PROGRAMS = {0x0100FF500E34A000, 0x0400FF500E34A000}
UPGRADE = 0x0100FF500E34B001
MAIN_BUILD = "bb7b2f62784f5faa1282aa5f5c61ef168763dcd7"
# SHA-256 prefixes recorded in Duck912/xcde-ns2-recomp docs/TARGET.md.
MODULES = {
    "main": "cae58fa98679",
    "sdk": "f306d21b0507",
    "subsdk0": "ab06fd16da99",
    "subsdk1": "517e7eb922bb",
    "subsdk2": "409ed2912dda",
    "subsdk3": "976e2076159e",
    "rtld": "87c39fd59d4d",
}
MIB = 1 << 20


class Nup:
    def __init__(self, stream):
        self.stream = stream
        self.size = os.fstat(stream.fileno()).st_size
        header = stream.read(0x80)
        if len(header) != 0x80 or header[:4] != b"NUP\x01":
            raise ValueError("Expected a decrypted NUP v1 container.")
        header_size, version, offset, size = struct.unpack_from("<HHQQ", header, 4)
        self.blob, declared_size, count, flags = struct.unpack_from("<QQII", header, 0x38)
        if (header_size < 0x80 or version != 1 or flags or offset != header_size
                or not 0x30 <= size <= 128 * MIB or self.blob % 16
                or not offset + size <= self.blob <= self.size or declared_size != self.size):
            raise ValueError("Invalid NUP header or table of contents size.")
        stream.seek(offset)
        self.toc = stream.read(size)
        if len(self.toc) != size or hashlib.sha256(self.toc).digest() != header[0x18:0x38]:
            raise ValueError("NUP table of contents checksum mismatch.")
        magic, self.count, self.dirs, self.files, self.pool, self.pool_size = struct.unpack_from(
            "<4sIQQQQ", self.toc
        )
        self.dir_start = 0x30 + 0x40 * self.count
        self.file_start = self.dir_start + 0x18 * self.dirs
        self.child_start = self.file_start + 0x50 * self.files
        if (magic != b"TOC\x01" or self.count != count or not count
                or not self.child_start <= self.pool <= size - self.pool_size
                or (self.pool - self.child_start) % 4):
            raise ValueError("Invalid NUP table of contents layout.")

    def packages(self):
        for index in range(self.count):
            offset = 0x30 + 0x40 * index
            title, _, exefs, romfs, version, kind = struct.unpack_from("<QIIIIB", self.toc, offset)
            yield index, title, kind, version, exefs, romfs

    def children(self, index):
        if not 0 <= index < self.dirs:
            raise ValueError("Missing or invalid NUP directory reference.")
        first, count = struct.unpack_from("<II", self.toc, self.dir_start + 0x18 * index + 8)
        start = self.child_start + 4 * first
        end = start + 4 * count
        if end > self.pool:
            raise ValueError("NUP directory extends past the children table.")
        children = {}
        for (node,) in struct.iter_unpack("<I", memoryview(self.toc)[start:end]):
            if node < self.dirs:
                record = self.dir_start + 0x18 * node
                directory = True
            elif node < self.dirs + self.files:
                record = self.file_start + 0x50 * (node - self.dirs)
                directory = False
            else:
                raise ValueError("NUP directory contains an invalid child index.")
            offset, size = struct.unpack_from("<II", self.toc, record)
            if offset + size > self.pool_size:
                raise ValueError("NUP node name extends past the string pool.")
            name = self.toc[self.pool + offset:self.pool + offset + size].decode("utf-8")
            if name in children:
                raise ValueError("NUP directory contains duplicate entries.")
            children[name] = (directory, record)
        return children

    def payload(self, entry, limit):
        if entry is None or entry[0]:
            raise ValueError("Required NUP file is missing.")
        record = entry[1]
        size, offset, stored = struct.unpack_from("<QQQ", self.toc, record + 8)
        codec, flags = struct.unpack_from("<BB", self.toc, record + 0x40)
        if (not 0 < size <= limit or not 0 < stored <= limit or offset < self.blob
                or offset % 16 or offset + stored > self.size or flags):
            raise ValueError("Invalid extent for a required NUP file.")
        self.stream.seek(offset)
        data = self.stream.read(stored)
        if len(data) != stored:
            raise ValueError("Truncated NUP file payload.")
        if codec == 1:
            try:
                import zstandard
            except ImportError as error:
                raise ValueError("Use the baseline's bundled Python to read a compressed NUP.") from error
            try:
                if zstandard.frame_content_size(data) != size:
                    raise ValueError("Unexpected NUP Zstandard frame size.")
                data = zstandard.ZstdDecompressor().decompress(data, allow_extra_data=False)
            except zstandard.ZstdError as error:
                raise ValueError("Invalid NUP Zstandard frame.") from error
        elif codec != 0:
            raise ValueError(f"Unsupported NUP codec {codec}.")
        if len(data) != size or hashlib.sha256(data).digest() != self.toc[record + 0x20:record + 0x40]:
            raise ValueError("NUP file payload checksum mismatch.")
        return data


def inspect(path):
    with path.open("rb") as stream:
        nup = Nup(stream)
        packages = list(nup.packages())
        roles = {}
        expected = {
            "Switch 2 program": lambda title, kind: title == PROGRAM and kind in (0, 1),
            "Original game RomFS": lambda title, kind: title in BASE_PROGRAMS and kind in (0, 1),
            "Switch 2 upgrade": lambda title, kind: title == UPGRADE and kind == 2,
        }
        for role, matches in expected.items():
            candidates = [p for p in packages if matches(p[1], p[2])]
            if len(candidates) != 1:
                raise ValueError(f"Expected one {role} package, found {len(candidates)}.")
            roles[role] = candidates[0]

        _, _, _, _, exefs, _ = roles["Switch 2 program"]
        _, _, _, _, _, original_romfs = roles["Original game RomFS"]
        _, _, _, _, _, upgrade_romfs = roles["Switch 2 upgrade"]
        modules = nup.children(exefs)
        for module, sha_prefix in MODULES.items():
            try:
                data = nup.payload(modules.get(module), 64 * MIB)
                if len(data) < 0x100 or data[:4] != b"NSO0":
                    raise ValueError("Invalid NSO header.")
                if module == "main" and data[0x40:0x54].hex() != MAIN_BUILD:
                    raise ValueError(f"Unsupported build {data[0x40:0x54].hex()}. Expected Switch 2 Edition 2.0.0.")
                if not hashlib.sha256(data).hexdigest().startswith(sha_prefix):
                    raise ValueError("Module hash does not match the Windows baseline's reference.")
            except ValueError as error:
                raise ValueError(f"{module}: {error}") from error
        npdm = nup.payload(modules.get("main.npdm"), MIB)
        if npdm[:4] != b"META":
            raise ValueError("Missing or invalid Switch 2 NPDM.")
        original = nup.children(original_romfs)
        if not all(original.get(name, (False,))[0] for name in ("bdat", "menu")):
            raise ValueError("Original game RomFS is missing the bdat or menu directory.")
        upgrade = nup.children(upgrade_romfs)
        upgrade_version = nup.payload(upgrade.get("dlcver.bin"), 4096).strip(b"\0\r\n ")
        if upgrade_version != b"2.0.0":
            raise ValueError("Upgrade RomFS does not report version 2.0.0.")
        return roles


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("nup", type=Path, help="Path to the local .nup file")
    args = parser.parse_args()
    try:
        roles = inspect(args.nup)
    except (OSError, ValueError) as error:
        parser.exit(1, f"Preflight failed. {error}\n")
    print(f"Switch 2 Edition 2.0.0 verified. Main build {MAIN_BUILD.upper()}.")
    for role, (index, title, _, version, _, _) in roles.items():
        print(f"  [{index}] {role} ({title:016X}, content version {version})")
    if [package[0] for package in roles.values()] != [0, 1, 2]:
        parser.exit(2, "The Windows baseline needs explicit ExeFS, RomFS and upgrade folders for this package order.\n")
    print("The package order matches the Windows baseline. Full RomFS integrity has not been checked.")


if __name__ == "__main__":
    main()
