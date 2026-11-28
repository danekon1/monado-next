# SPDX-License-Identifier: GPL-3.0-or-later
"""Manage save snapshots, shader cache archives and per-profile content."""

import argparse
import json
import os
import re
import shutil
import stat
import sys
import tempfile
from datetime import datetime, timezone
from pathlib import Path

DATA = "monado-data"
BUILD = "BB7B2F62784F5FAA1282AA5F5C61EF168763DCD7"
REPARSE = getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400)


def identifier(value):
    if (not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9 _.-]{0,63}", value)
            or value.endswith((" ", "."))
            or value.split(".")[0].rstrip().upper() in
            {"CON", "NUL", "PRN", "AUX", *(f"COM{i}" for i in range(10)), *(f"LPT{i}" for i in range(10))}):
        raise ValueError("Use up to 64 letters, numbers, spaces, dots, hyphens or underscores.")
    return value


def reject_link(path):
    try:
        attributes = path.lstat()
    except FileNotFoundError:
        return
    if stat.S_ISLNK(attributes.st_mode) or getattr(attributes, "st_file_attributes", 0) & REPARSE:
        raise ValueError(f"Reparse point in managed content: {path.name}")


def files(root):
    reject_link(root)
    if not root.is_dir():
        return
    for base, dirs, names in os.walk(root):
        parent = Path(base)
        for name in dirs + names:
            reject_link(parent / name)
        for name in names:
            path = parent / name
            if not path.is_file():
                raise ValueError(f"Expected a regular file: {path.name}")
            yield path


def stamp():
    return datetime.now(timezone.utc).astimezone().strftime("%Y-%m-%d_%H-%M-%S_%f")


def copy_snapshot(source, destination):
    destination.parent.mkdir(parents=True, exist_ok=True)
    list(files(source))
    with tempfile.TemporaryDirectory(dir=destination.parent, prefix=".staging-") as temp:
        staged = Path(temp) / "content"
        shutil.copytree(source, staged)
        staged.rename(destination)


def snapshot(run, label="manual"):
    source = run / "save"
    if not any(files(source)):
        return "There are no save files to back up yet."
    destination = run / DATA / "save-backups" / (stamp() + "_" + identifier(label))
    copy_snapshot(source, destination)
    return f"Save backup created: {destination.name}"


def restore(run, name):
    root = run / DATA / "save-backups" / identifier(name)
    live = run / "save"
    if not any(files(root)):
        raise ValueError("The backup has no save files.")
    reject_link(live)
    with tempfile.TemporaryDirectory(dir=run, prefix=".restore-") as temp:
        staged = Path(temp) / "save"
        copy_snapshot(root, staged)
        previous = live.exists()
        rollback = run / DATA / "save-backups" / (stamp() + "_before-restore")
        if previous:
            list(files(live))
            live.rename(rollback)
        try:
            staged.rename(live)
        except OSError:
            if previous:
                rollback.rename(live)
            raise
    return "Save restored. The prior save was kept as a backup." if previous else "Save restored."


def archive_cache(run):
    source = run / "user" / "cache" / "shader" / "0400ff500e34a001"
    reject_link(source)
    if not source.is_dir():
        return "No Vulkan shader cache has been generated yet."
    dest = run / DATA / "cache-backups" / stamp()
    dest.parent.mkdir(parents=True, exist_ok=True)
    source.rename(dest)
    return f"Shader cache archived as {dest.name}. Vulkan will rebuild it on the next run."


def mod_dir(run, profile):
    if profile.lower() == "vanilla":
        raise ValueError("Choose a custom profile to manage mods and cheats.")
    result = run / DATA / "profiles" / identifier(profile) / "mods"
    for folder in (result.parent.parent, result.parent, result):
        reject_link(folder)
    result.mkdir(parents=True, exist_ok=True)
    return result


def titles(path):
    reject_link(path)
    if path.stat().st_size > 1024 * 1024:
        raise ValueError("Cheat text exceeds 1 MiB.")
    names = re.findall(r"^\[([^\]\r\n\t]{1,120})\]\s*$", path.read_text(encoding="utf-8-sig"), re.M)
    if not names or len(names) != len(set(names)) or any(n != n.strip() for n in names):
        raise ValueError("The cheat file needs unique [Name] sections.")
    return names


def import_cheats(run, profile, source, name):
    if (source.suffix.lower() != ".txt" or not 16 <= len(source.stem) <= len(BUILD)
            or not BUILD.startswith(source.stem.upper())):
        raise ValueError("Use a cheat text file named for this build: " + BUILD[:16] + ".txt")
    titles(source)
    target = mod_dir(run, profile) / identifier(name)
    with tempfile.TemporaryDirectory(dir=target.parent, prefix=".import-") as temp:
        staged = Path(temp) / "content"
        (staged / "cheats").mkdir(parents=True)
        shutil.copyfile(source, staged / "cheats" / source.name)
        staged.rename(target)
    return f"Imported {target.name}. Start with this profile and open F1 → Cheats."


def import_mod(run, profile, source, name):
    reject_link(source)
    if {path.name.lower() for path in source.iterdir()} != {"romfs"}:
        raise ValueError("Select a mod folder containing a single romfs folder.")
    romfs = source / "romfs"
    paths = [path.relative_to(romfs) for path in files(romfs)]
    if not paths:
        raise ValueError("The RomFS folder has no files.")
    for relative in paths:
        if not (run / "romfs" / relative).is_file():
            raise ValueError(f"No matching base RomFS path: {relative.as_posix()}")
    dest = mod_dir(run, profile) / identifier(name)
    copy_snapshot(source, dest)
    return f"Imported {name} ({len(paths)} loose file replacements)."


def retire_mod(run, profile, name):
    src = mod_dir(run, profile) / identifier(name)
    list(files(src))
    dest = run / DATA / "removed-mods" / (stamp() + "_" + identifier(name))
    dest.parent.mkdir(parents=True, exist_ok=True)
    src.rename(dest)
    return f"Moved {name} out of the active profile."


def cli():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("install", type=Path)
    verbs = parser.add_subparsers(dest="action", required=True)
    verbs.add_parser("backup").add_argument("--label", default="manual")
    verbs.add_parser("restore").add_argument("name")
    verbs.add_parser("archive-cache")
    for verb in ("import-romfs", "import-cheats", "remove-mod"):
        command = verbs.add_parser(verb)
        command.add_argument("profile")
        command.add_argument("name")
        if verb != "remove-mod":
            command.add_argument("source", type=Path)
    args = parser.parse_args()
    run = args.install.resolve(strict=True)
    reject_link(run / DATA)
    actions = {
        "backup": lambda: snapshot(run, args.label),
        "restore": lambda: restore(run, args.name),
        "archive-cache": lambda: archive_cache(run),
        "import-romfs": lambda: import_mod(run, args.profile, args.source, args.name),
        "import-cheats": lambda: import_cheats(run, args.profile, args.source, args.name),
        "remove-mod": lambda: retire_mod(run, args.profile, args.name),
    }
    print(actions[args.action]())


if __name__ == "__main__":
    try:
        cli()
    except (OSError, ValueError) as error:
        sys.exit(str(error))
