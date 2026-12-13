#!/usr/bin/env python3
"""Cross-platform helper for the ZVec.NET prebuilt native pipeline.

Standard library only (Python 3.8+). Used by
``build/ci/fetch-prebuilt-natives.ps1`` and
``build/ci/fetch-prebuilt-natives.sh`` so both scripts share identical
archive-path normalization and binary validation logic.

Subcommands
-----------
plan       Validate ``zvec-prebuilt.json`` and print the selected RIDs as TSV.
extract    Extract exactly one member (``zvec_c_api.{dll,so,dylib}``) from a
           ``.zip`` / ``.tar.gz`` archive, normalizing ``\\`` vs ``/``.
validate   Verify file magic, CPU machine, dynamic dependencies (PE imports /
           ELF ``DT_NEEDED`` / Mach-O ``LC_LOAD_DYLIB``), and ELF ``PT_LOAD``
           alignment.
licenses   List (and optionally extract) NOTICE / LICENSE files in an archive.

Exit codes: 0 = success, 1 = check failed, 2 = usage/manifest error.
"""

from __future__ import annotations

import argparse
import json
import os
import struct
import sys
import tarfile
import zipfile

FORBIDDEN_DEPENDENCIES = (
    "zvec.dll",
    "zvec_core.dll",
    "zvec_ailego.dll",
    "libzvec.so",
    "libzvec_core.so",
    "libzvec_ailego.so",
    "libzvec.dylib",
    "libzvec_core.dylib",
    "libzvec_ailego.dylib",
)

PE_MACHINES = {0x014C: "i386", 0x01C4: "arm", 0x8664: "x64", 0xAA64: "arm64"}
ELF_MACHINES = {3: "i386", 8: "mips", 40: "arm", 62: "x64", 183: "arm64", 243: "riscv64"}
MACHO_CPUS = {
    7: "i386",
    12: "arm",
    0x01000007: "x64",
    0x0100000C: "arm64",
}


def fail(message: str, code: int = 1) -> "NoReturn":  # noqa: F821 - typing only
    print(f"ERROR: {message}", file=sys.stderr)
    raise SystemExit(code)


def warn(message: str) -> None:
    print(f"WARNING: {message}", file=sys.stderr)


# ---------------------------------------------------------------------------
# format-specific parsers
# ---------------------------------------------------------------------------


def parse_pe(data: bytes) -> dict:
    if len(data) < 0x40 or data[:2] != b"MZ":
        raise ValueError("not a PE image (missing MZ header)")
    e_lfanew = struct.unpack_from("<I", data, 0x3C)[0]
    if data[e_lfanew : e_lfanew + 4] != b"PE\0\0":
        raise ValueError("not a PE image (missing PE signature)")
    coff = e_lfanew + 4
    machine, nsections = struct.unpack_from("<HH", data, coff)
    size_optional = struct.unpack_from("<H", data, coff + 16)[0]
    optional = coff + 20
    magic = struct.unpack_from("<H", data, optional)[0]
    if magic == 0x10B:
        pe32_plus = False
        num_dirs_off, dirs_off = optional + 92, optional + 96
    elif magic == 0x20B:
        pe32_plus = True
        num_dirs_off, dirs_off = optional + 108, optional + 112
    else:
        raise ValueError(f"unknown PE optional header magic 0x{magic:04x}")
    size_of_headers = struct.unpack_from("<I", data, optional + 60)[0]
    num_dirs = struct.unpack_from("<I", data, num_dirs_off)[0]

    sections = []
    sec_off = optional + size_optional
    for index in range(nsections):
        base = sec_off + index * 40
        name = data[base : base + 8].rstrip(b"\0").decode("latin-1")
        vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", data, base + 8)
        sections.append(
            {
                "name": name,
                "vsize": vsize,
                "va": va,
                "rawsize": rawsize,
                "rawptr": rawptr,
            }
        )

    def rva_to_offset(rva: int) -> int:
        if rva < size_of_headers:
            return rva
        for section in sections:
            span = max(section["vsize"], section["rawsize"])
            if section["va"] <= rva < section["va"] + span:
                delta = rva - section["va"]
                if delta < section["rawsize"]:
                    return section["rawptr"] + delta
        raise ValueError(f"RVA 0x{rva:x} is not mapped by any section")

    imports = []
    if num_dirs > 1:
        import_rva, import_size = struct.unpack_from("<II", data, dirs_off + 8)
        if import_rva and import_size:
            offset = rva_to_offset(import_rva)
            while True:
                descriptor = data[offset : offset + 20]
                if len(descriptor) < 20:
                    break
                fields = struct.unpack("<IIIII", descriptor)
                if not any(fields):
                    break
                name_rva = fields[3]
                if name_rva:
                    name_off = rva_to_offset(name_rva)
                    end = data.index(b"\0", name_off)
                    imports.append(data[name_off:end].decode("latin-1"))
                offset += 20

    return {
        "format": "PE32+" if pe32_plus else "PE32",
        "machine": PE_MACHINES.get(machine, f"0x{machine:04x}"),
        "dependencies": imports,
        "dependency_kind": "PE import",
    }


def parse_elf(data: bytes) -> dict:
    if data[:4] != b"\x7fELF":
        raise ValueError("not an ELF image (missing magic)")
    ei_class, ei_data = data[4], data[5]
    if ei_class not in (1, 2) or ei_data not in (1, 2):
        raise ValueError("invalid ELF class/endianness")
    endian = "<" if ei_data == 1 else ">"
    is64 = ei_class == 2
    e_type, e_machine = struct.unpack_from(endian + "HH", data, 16)
    if is64:
        e_phoff = struct.unpack_from(endian + "Q", data, 32)[0]
        e_phentsize, e_phnum = struct.unpack_from(endian + "HH", data, 54)
    else:
        e_phoff = struct.unpack_from(endian + "I", data, 28)[0]
        e_phentsize, e_phnum = struct.unpack_from(endian + "HH", data, 42)
    if e_phentsize == 0 or e_phnum == 0:
        raise ValueError("ELF image has no program headers")

    phdrs = []
    for index in range(e_phnum):
        base = e_phoff + index * e_phentsize
        if is64:
            p_type, _flags, p_offset, p_vaddr, _paddr, p_filesz, _memsz, p_align = (
                struct.unpack_from(endian + "IIQQQQQQ", data, base)
            )
        else:
            (
                p_type,
                p_offset,
                p_vaddr,
                _paddr,
                p_filesz,
                _memsz,
                _flags,
                p_align,
            ) = struct.unpack_from(endian + "IIIIIIII", data, base)
        phdrs.append(
            {
                "type": p_type,
                "offset": p_offset,
                "vaddr": p_vaddr,
                "filesz": p_filesz,
                "align": p_align,
            }
        )

    loads = [ph for ph in phdrs if ph["type"] == 1]  # PT_LOAD
    dynamic = next((ph for ph in phdrs if ph["type"] == 2), None)  # PT_DYNAMIC
    needed = []
    if dynamic is not None:
        ent_size = 16 if is64 else 8
        ent_fmt = endian + ("qQ" if is64 else "iI")
        tags = []
        offset = dynamic["offset"]
        end = dynamic["offset"] + dynamic["filesz"]
        while offset + ent_size <= end:
            tag, value = struct.unpack_from(ent_fmt, data, offset)
            tags.append((tag, value))
            if tag == 0:  # DT_NULL
                break
            offset += ent_size
        strtab_vaddr = next((value for tag, value in tags if tag == 5), None)
        strsz = next((value for tag, value in tags if tag == 10), None)
        needed_indexes = [value for tag, value in tags if tag == 1]
        if strtab_vaddr is not None and needed_indexes:
            strtab_off = None
            for segment in loads:
                if segment["vaddr"] <= strtab_vaddr < segment["vaddr"] + segment["filesz"]:
                    strtab_off = segment["offset"] + (strtab_vaddr - segment["vaddr"])
                    break
            if strtab_off is None:
                raise ValueError("cannot map ELF DT_STRTAB virtual address to a file offset")
            limit = strtab_off + strsz if strsz else len(data)
            for index in needed_indexes:
                start = strtab_off + index
                if start >= len(data):
                    break
                stop = data.find(b"\0", start, limit)
                if stop < 0:
                    stop = data.find(b"\0", start)
                needed.append(data[start:stop].decode("utf-8", "replace"))

    return {
        "format": "ELF64" if is64 else "ELF32",
        "machine": ELF_MACHINES.get(e_machine, f"0x{e_machine:04x}"),
        "elf_type": e_type,
        "dependencies": needed,
        "dependency_kind": "ELF DT_NEEDED",
        "load_alignments": [segment["align"] for segment in loads],
    }


def parse_macho_thin(data: bytes, base: int = 0) -> dict:
    magic = data[base : base + 4]
    if magic == b"\xfe\xed\xfa\xce":
        endian, is64 = ">", False
    elif magic == b"\xce\xfa\xed\xfe":
        endian, is64 = "<", False
    elif magic == b"\xfe\xed\xfa\xcf":
        endian, is64 = ">", True
    elif magic == b"\xcf\xfa\xed\xfe":
        endian, is64 = "<", True
    else:
        raise ValueError(f"unsupported Mach-O magic {magic.hex()}")

    cputype, _cpusubtype = struct.unpack_from(endian + "ii", data, base + 4)
    ncmds = struct.unpack_from(endian + "I", data, base + 16)[0]
    offset = base + (32 if is64 else 28)
    load_dylibs = []
    dylib_id = None
    for _ in range(ncmds):
        cmd, cmdsize = struct.unpack_from(endian + "II", data, offset)
        if cmdsize < 8:
            raise ValueError("invalid Mach-O load command size")
        if cmd in (0xC, 0x80000018, 0x8000001F, 0x80000023):  # LOAD/WEAK/REEXPORT/UPWARD
            name_off = struct.unpack_from(endian + "I", data, offset + 8)[0]
            start = offset + name_off
            stop = data.find(b"\0", start, offset + cmdsize)
            load_dylibs.append(data[start:stop].decode("utf-8", "replace"))
        elif cmd == 0xD:  # LC_ID_DYLIB
            name_off = struct.unpack_from(endian + "I", data, offset + 8)[0]
            start = offset + name_off
            stop = data.find(b"\0", start, offset + cmdsize)
            dylib_id = data[start:stop].decode("utf-8", "replace")
        offset += cmdsize

    return {
        "format": "Mach-O 64-bit" if is64 else "Mach-O 32-bit",
        "machine": MACHO_CPUS.get(cputype, f"0x{cputype:08x}"),
        "dependencies": load_dylibs,
        "dependency_kind": "Mach-O LC_LOAD_DYLIB",
        "dylib_id": dylib_id,
    }


def parse_macho(data: bytes) -> dict:
    magic = struct.unpack_from(">I", data, 0)[0]
    if magic in (0xCAFEBABE, 0xCAFEBABF):
        count = struct.unpack_from(">I", data, 4)[0]
        slices = []
        aggregate = []
        for index in range(count):
            # fat_arch / fat_arch_64
            if magic == 0xCAFEBABE:
                _cputype, _sub, off, size, _align = struct.unpack_from(">iiIII", data, 8 + index * 20)
            else:
                _cputype, _sub, off, size, _align, _res = struct.unpack_from(
                    ">iiQQII", data, 8 + index * 32
                )
            info = parse_macho_thin(data[off : off + size])
            slices.append(info)
            aggregate.extend(info["dependencies"])
        result = slices[0]
        result["format"] = f"Mach-O universal ({count} slices)"
        result["dependencies"] = aggregate
        result["slices"] = slices
        return result
    return parse_macho_thin(data)


def detect_format(data: bytes) -> str:
    if data[:2] == b"MZ":
        return "pe"
    if data[:4] == b"\x7fELF":
        return "elf"
    if data[:4] in (b"\xfe\xed\xfa\xce", b"\xce\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xcf\xfa\xed\xfe"):
        return "macho"
    if struct.unpack_from(">I", data, 0)[0] in (0xCAFEBABE, 0xCAFEBABF):
        return "macho"
    return "unknown"


def parse_binary(data: bytes) -> dict:
    kind = detect_format(data)
    if kind == "pe":
        return parse_pe(data)
    if kind == "elf":
        return parse_elf(data)
    if kind == "macho":
        return parse_macho(data)
    raise ValueError("unrecognized binary format (expected PE, ELF, or Mach-O)")


# ---------------------------------------------------------------------------
# archive access
# ---------------------------------------------------------------------------


def normalize_member(name: str) -> str:
    normalized = name.replace("\\", "/")
    while normalized.startswith("./"):
        normalized = normalized[2:]
    return normalized.lstrip("/")


def open_archive(path: str):
    lowered = path.lower()
    if lowered.endswith(".zip"):
        return "zip", zipfile.ZipFile(path, "r")
    if lowered.endswith((".tar.gz", ".tgz")):
        return "tar", tarfile.open(path, "r:gz")
    raise ValueError(f"unsupported archive extension: {path}")


def archive_members(path: str):
    kind, archive = open_archive(path)
    try:
        if kind == "zip":
            for info in archive.infolist():
                if not info.is_dir():
                    yield normalize_member(info.filename), info
        else:
            for member in archive.getmembers():
                if member.isfile():
                    yield normalize_member(member.name), member
    finally:
        archive.close()


def read_member(path: str, member) -> bytes:
    kind, archive = open_archive(path)
    try:
        if kind == "zip":
            return archive.read(member)
        handle = archive.extractfile(member)
        if handle is None:
            raise ValueError(f"cannot read archive member {member.name}")
        return handle.read()
    finally:
        archive.close()


def find_member(path: str, extract_path: str):
    wanted = normalize_member(extract_path)
    members = list(archive_members(path))
    exact = [item for item in members if item[0] == wanted]
    if exact:
        return exact[0]
    suffix = "/" + wanted
    candidates = [item for item in members if item[0].endswith(suffix)]
    if len(candidates) == 1:
        return candidates[0]
    if len(candidates) > 1:
        names = ", ".join(item[0] for item in candidates)
        raise ValueError(f"ambiguous archive member for '{wanted}': {names}")
    available = ", ".join(item[0] for item in members if "zvec_c_api" in item[0]) or "<none>"
    raise ValueError(
        f"archive member '{wanted}' not found; zvec_c_api candidates: {available}"
    )


def archive_kind(path: str) -> str:
    lowered = path.lower()
    if lowered.endswith(".zip"):
        return "zip"
    if lowered.endswith((".tar.gz", ".tgz")):
        return "tar.gz"
    raise ValueError(f"unsupported archive extension: {path}")


# ---------------------------------------------------------------------------
# manifest
# ---------------------------------------------------------------------------


def expect_format(rid: str) -> str:
    if rid.startswith("win"):
        return "pe"
    if rid.startswith(("linux", "android")):
        return "elf"
    if rid.startswith(("osx", "ios")):
        return "macho"
    return "unknown"


def expect_machine(rid: str) -> str:
    if rid.endswith(("-x64", "-amd64")):
        return "x64"
    if rid.endswith("-arm64"):
        return "arm64"
    return "unknown"


def load_manifest(path: str) -> dict:
    try:
        with open(path, "r", encoding="utf-8-sig") as handle:
            manifest = json.load(handle)
    except OSError as exc:
        fail(f"cannot read manifest {path}: {exc}", 2)
    except json.JSONDecodeError as exc:
        fail(f"invalid JSON in manifest {path}: {exc}", 2)

    for key in ("zvecVersion", "releaseTag", "releaseBaseUrl", "cacheVersion", "rids", "archives"):
        if key not in manifest:
            fail(f"manifest missing required key '{key}'", 2)

    seen = set()
    for entry in manifest["rids"]:
        for key in ("rid", "asset", "extractPath", "sha256"):
            if key not in entry:
                fail(f"manifest RID entry missing '{key}': {entry}", 2)
        rid = entry["rid"]
        if rid in seen:
            fail(f"duplicate RID in manifest: {rid}", 2)
        seen.add(rid)
        sha = entry["sha256"].lower()
        if len(sha) != 64 or any(char not in "0123456789abcdef" for char in sha):
            fail(f"RID {rid} has malformed sha256: {entry['sha256']}", 2)
        asset = entry["asset"]
        archive = manifest["archives"].get(asset)
        if archive is None:
            fail(f"RID {rid} references unknown archive {asset}", 2)
        if archive.get("sha256", "").lower() != sha:
            fail(f"RID {rid} sha256 disagrees with archives['{asset}'].sha256", 2)
    if "android-x64" in seen:
        fail("android-x64 must not appear in the prebuilt manifest (it is source-built)", 2)
    declared = manifest.get("prebuiltRidCount")
    if declared is not None and declared != len(manifest["rids"]):
        fail(
            f"prebuiltRidCount is {declared} but manifest lists {len(manifest['rids'])} RIDs",
            2,
        )
    return manifest


def split_list(value: str):
    return [item.strip() for item in (value or "").replace(" ", ",").split(",") if item.strip()]


# ---------------------------------------------------------------------------
# subcommands
# ---------------------------------------------------------------------------


def cmd_info(args) -> int:
    manifest = load_manifest(args.manifest)
    print(manifest["zvecVersion"])
    print(manifest["releaseBaseUrl"])
    print(manifest["cacheVersion"])
    return 0


def cmd_plan(args) -> int:
    manifest = load_manifest(args.manifest)
    by_rid = {entry["rid"]: entry for entry in manifest["rids"]}
    requested = split_list(args.rids)
    if not requested or requested == ["all"]:
        requested = [entry["rid"] for entry in manifest["rids"]]
    soft = set(split_list(args.soft_rids))

    if "android-x64" in soft:
        fail("android-x64 cannot be a soft RID (it is HARD and source-built)", 2)
    unknown = [rid for rid in requested if rid not in by_rid]
    if unknown:
        fail(
            "unknown RID(s): "
            + ", ".join(unknown)
            + ". Prebuilt RIDs: "
            + ", ".join(by_rid),
            2,
        )
    unknown_soft = [rid for rid in soft if rid not in by_rid]
    if unknown_soft:
        fail("unknown soft RID(s): " + ", ".join(unknown_soft), 2)

    lines = []
    for rid in requested:
        entry = by_rid[rid]
        lines.append(
            "\t".join(
                [
                    rid,
                    entry["asset"],
                    entry["sha256"].lower(),
                    normalize_member(entry["extractPath"]),
                    "1" if rid in soft else "0",
                    expect_format(rid),
                    expect_machine(rid),
                ]
            )
        )
    print("\n".join(lines))
    return 0


def cmd_extract(args) -> int:
    try:
        member = find_member(args.archive, args.extract_path)
        data = read_member(args.archive, member[1])
    except (OSError, ValueError, zipfile.BadZipFile, tarfile.TarError) as exc:
        fail(f"{args.archive}: {exc}")
    if not data:
        fail(f"{args.archive}: member '{member[0]}' is empty")
    dest_dir = os.path.abspath(args.dest_dir)
    os.makedirs(dest_dir, exist_ok=True)
    name = args.dest_name or os.path.basename(normalize_member(args.extract_path))
    dest = os.path.join(dest_dir, name)
    temporary = dest + ".tmp"
    with open(temporary, "wb") as handle:
        handle.write(data)
    os.replace(temporary, dest)
    print(f"extracted {archive_kind(args.archive)} member '{member[0]}' -> {dest} ({len(data)} bytes)")
    return 0


def dependency_is_forbidden(name: str, forbidden) -> bool:
    base = os.path.basename(name.replace("\\", "/")).lower()
    for blocked in forbidden:
        blocked = blocked.lower()
        if base == blocked or base.startswith(blocked + "."):
            return True
    return False


def cmd_validate(args) -> int:
    path = os.path.abspath(args.file)
    if not os.path.isfile(path):
        fail(f"binary not found: {path}")
    size = os.path.getsize(path)
    if size == 0:
        fail(f"binary is empty: {path}")
    with open(path, "rb") as handle:
        data = handle.read()

    failures = []
    try:
        info = parse_binary(data)
    except (ValueError, struct.error, IndexError) as exc:
        print(f"binary: {path} ({size:,} bytes)")
        print(f"RESULT: FAIL — cannot parse binary: {exc}")
        return 1

    detected = detect_format(data)
    print(f"binary: {path} ({size:,} bytes)")
    print(f"format: {info['format']} machine={info['machine']}")
    if info.get("dylib_id"):
        print(f"dylib-id: {info['dylib_id']}")

    if args.expect_format and args.expect_format != "unknown" and detected != args.expect_format:
        failures.append(
            f"format mismatch: expected {args.expect_format} for RID {args.rid}, found {detected}"
        )
    if args.expect_machine and args.expect_machine != "unknown":
        if info["machine"] != args.expect_machine:
            failures.append(
                f"machine mismatch: expected {args.expect_machine}, found {info['machine']}"
            )

    dependencies = info.get("dependencies", [])
    print(f"{info['dependency_kind']} ({len(dependencies)}):")
    for name in dependencies:
        print(f"  {name}")
    if not dependencies:
        print("  <none>")

    forbidden = args.forbidden or list(FORBIDDEN_DEPENDENCIES)
    blocked = [name for name in dependencies if dependency_is_forbidden(name, forbidden)]
    if blocked:
        failures.append("forbidden zvec dependency: " + ", ".join(blocked))
    else:
        print("dependency-check: PASS (no forbidden zvec / zvec_core / zvec_ailego dependencies)")

    if detected == "pe":
        crt = [name for name in dependencies if name.lower() in ("vcruntime140.dll", "msvcp140.dll", "vcruntime140_1.dll")]
        if crt:
            print(f"crt-imports: dynamic CRT present: {', '.join(crt)} (static CRT preferred)")
        else:
            print("crt-imports: none (static CRT)")

    if detected == "elf" and args.min_load_align:
        alignments = info.get("load_alignments", [])
        if not alignments:
            failures.append("no ELF PT_LOAD segments found")
        else:
            minimum = min(alignments)
            print(
                "elf-pt-load-align: "
                + ", ".join(str(value) for value in alignments)
                + f" (min={minimum})"
            )
            if minimum < args.min_load_align:
                failures.append(
                    f"ELF PT_LOAD alignment {minimum} < required {args.min_load_align}"
                )

    if failures:
        for failure in failures:
            print(f"FAILURE: {failure}")
        print("RESULT: FAIL")
        return 1
    print("RESULT: PASS")
    return 0


LICENSE_NAMES = {
    "NOTICE",
    "NOTICE.TXT",
    "NOTICE.MD",
    "LICENSE",
    "LICENSE.TXT",
    "LICENSE.MD",
    "COPYING",
    "COPYING.TXT",
    "THIRD-PARTY-NOTICES",
    "THIRD-PARTY-NOTICES.TXT",
    "THIRD_PARTY_NOTICES",
    "THIRDPARTYNOTICES.TXT",
}


def cmd_licenses(args) -> int:
    found = []
    try:
        for name, member in archive_members(args.archive):
            base = os.path.basename(name).upper()
            if base in LICENSE_NAMES or base.startswith(("LICENSE", "NOTICE", "COPYING")):
                found.append((name, member))
    except (OSError, ValueError, zipfile.BadZipFile, tarfile.TarError) as exc:
        fail(f"{args.archive}: {exc}")

    if not found:
        print(f"licenses: none found in {os.path.basename(args.archive)}")
        return 0

    print(f"licenses: {len(found)} file(s) in {os.path.basename(args.archive)}")
    for name, _member in found:
        print(f"  {name}")
    if args.extract_to:
        os.makedirs(args.extract_to, exist_ok=True)
        used = set()
        for name, member in found:
            data = read_member(args.archive, member)
            base = os.path.basename(name)
            candidate = base
            counter = 1
            while candidate.lower() in used:
                counter += 1
                candidate = f"{base}.{counter}"
            used.add(candidate.lower())
            destination = os.path.join(args.extract_to, candidate)
            with open(destination, "wb") as handle:
                handle.write(data)
            print(f"  extracted -> {destination} ({len(data)} bytes)")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    subparsers = parser.add_subparsers(dest="command", required=True)

    plan = subparsers.add_parser("plan", help="resolve manifest RIDs for the fetch scripts")
    plan.add_argument("--manifest", required=True)
    plan.add_argument("--rids", default="all")
    plan.add_argument("--soft-rids", default="")
    plan.set_defaults(func=cmd_plan)

    info = subparsers.add_parser("info", help="print zvecVersion, releaseBaseUrl, cacheVersion")
    info.add_argument("--manifest", required=True)
    info.set_defaults(func=cmd_info)

    extract = subparsers.add_parser("extract", help="extract one member from an archive")
    extract.add_argument("--archive", required=True)
    extract.add_argument("--extract-path", required=True)
    extract.add_argument("--dest-dir", required=True)
    extract.add_argument("--dest-name", default=None)
    extract.set_defaults(func=cmd_extract)

    validate = subparsers.add_parser("validate", help="validate a native library")
    validate.add_argument("--rid", default="")
    validate.add_argument("--file", required=True)
    validate.add_argument("--expect-format", choices=["pe", "elf", "macho", "unknown"], default="unknown")
    validate.add_argument("--expect-machine", default="unknown")
    validate.add_argument("--min-load-align", type=int, default=0)
    validate.add_argument("--forbidden", nargs="*", default=None)
    validate.set_defaults(func=cmd_validate)

    licenses = subparsers.add_parser("licenses", help="list NOTICE/LICENSE members in an archive")
    licenses.add_argument("--archive", required=True)
    licenses.add_argument("--extract-to", default=None)
    licenses.set_defaults(func=cmd_licenses)

    return parser


def main(argv=None) -> int:
    # Force LF on every platform: the fetch scripts parse this output as TSV.
    try:
        sys.stdout.reconfigure(newline="\n")
    except AttributeError:  # pragma: no cover - Python < 3.7
        pass
    parser = build_parser()
    args = parser.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
