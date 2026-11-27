# SPDX-License-Identifier: GPL-3.0-or-later
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from tools import local_data


class LocalDataTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)
        self.run = self.root / "run"
        self.run.mkdir()

    def test_backup_and_restore_preserve_both_versions(self):
        save = self.run / "save"
        save.mkdir()
        file = save / "save.bin"
        file.write_bytes(b"first")
        local_data.snapshot(self.run)
        backups = self.run / local_data.DATA / "save-backups"
        original, = backups.iterdir()
        file.write_bytes(b"second")
        local_data.restore(self.run, original.name)
        self.assertEqual(file.read_bytes(), b"first")
        rollback, = list(backups.glob("*_before-restore"))
        self.assertEqual((rollback / "save.bin").read_bytes(), b"second")

    def test_archive_shader_only(self):
        shader = self.run / "user" / "cache" / "shader" / "0400ff500e34a001"
        shader.mkdir(parents=True)
        (shader / "pipeline.bin").write_bytes(b"cache")
        local_data.archive_cache(self.run)
        self.assertFalse(shader.exists())
        archived, = list((self.run / local_data.DATA / "cache-backups").glob("*/pipeline.bin"))
        self.assertEqual(archived.read_bytes(), b"cache")

    def test_mod_import_checks_stock_base_and_retains_removed_mod(self):
        pack = self.root / "pack"
        (pack / "romfs").mkdir(parents=True)
        (pack / "romfs" / "texture.bin").write_bytes(b"new")
        with self.assertRaisesRegex(ValueError, "No matching base"):
            local_data.import_mod(self.run, "Visual", pack, "Fixture")
        (self.run / "romfs").mkdir()
        stock = self.run / "romfs" / "texture.bin"
        stock.write_bytes(b"stock")
        local_data.import_mod(self.run, "Visual", pack, "Fixture")
        self.assertEqual(stock.read_bytes(), b"stock")
        local_data.retire_mod(self.run, "Visual", "Fixture")
        archive, = list((self.run / local_data.DATA / "removed-mods").glob("*/romfs/texture.bin"))
        self.assertEqual(archive.read_bytes(), b"new")

    def test_import_cheat_build_match(self):
        wrong = self.root / ("0" * 16 + ".txt")
        wrong.write_text("[No op]\n40000000 00000000 00000000\n", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "named for this build"):
            local_data.import_cheats(self.run, "QA", wrong, "No op")
        right = wrong.rename(self.root / (local_data.BUILD[:16] + ".txt"))
        local_data.import_cheats(self.run, "QA", right, "No op")
        stored = local_data.mod_dir(self.run, "QA") / "No op" / "cheats" / right.name
        self.assertEqual(local_data.titles(stored), ["No op"])

    def test_managed_names_cannot_escape_profile(self):
        for name in ("../elsewhere", "NUL", "COM1.name", "bad,", "trim."):
            with self.subTest(name=name), self.assertRaises(ValueError):
                local_data.identifier(name)
