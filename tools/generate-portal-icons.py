#!/usr/bin/env python3
"""Refresh the small portal artwork pack from the pinned PKHeX source and sprite DLL.

Usage: python tools/generate-portal-icons.py /path/to/PKHeX
The matching upstream checkout is tag 25.12.21. No image rendering or Windows runtime needed.
"""
import base64
import json
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SPRITES = ROOT / "SysBot.Pokemon.WinForms/deps/PKHeX.Drawing.PokeSprite.dll"
OUTPUT = ROOT / "SysBot.Pokemon/Resources/PortalIcons/pkhex-25.12.21.json"
PNG = b"\x89PNG\r\n\x1a\n"


def sprite_resources(dll):
    # Read the CLR's embedded .resources v2 name table without deserializing
    # System.Drawing objects. PreserializedResourceReader stores PNG bytes intact.
    data = dll.read_bytes()
    start = data.index(b"\xce\xca\xef\xbe")

    def int32(pos):
        return struct.unpack_from("<i", data, pos)[0]

    def read7(pos):
        value, shift = 0, 0
        while True:
            byte = data[pos]
            pos += 1
            value |= (byte & 127) << shift
            if byte < 128:
                return value, pos
            shift += 7

    pos = start + 12 + int32(start + 8)
    assert int32(pos) == 2, "Expected resource format v2"
    count, type_count = int32(pos + 4), int32(pos + 8)
    pos += 12
    for _ in range(type_count):
        length, pos = read7(pos)
        pos += length
    pos += (-(pos - start)) % 8
    pos += count * 4  # hashes
    offsets = struct.unpack_from(f"<{count}i", data, pos)
    pos += count * 4
    payload_start = start + int32(pos)
    pos += 4
    entries = {}
    for offset in offsets:
        length, name_pos = read7(pos + offset)
        name = data[name_pos:name_pos + length].decode("utf-16le")
        entries[name] = payload_start + int32(name_pos + length)

    def read_png(name):
        # A resource type code, format byte and length precede the PNG.
        payload = entries[name]
        begin = data.index(PNG, payload, payload + 64)
        end = begin + len(PNG)
        while True:
            length = struct.unpack_from(">I", data, end)[0]
            chunk = data[end + 4:end + 8]
            end += 12 + length
            if chunk == b"IEND":
                return data[begin:end]
    return read_png


def main():
    upstream = Path(sys.argv[1])
    atlas = {}
    read_sprite = sprite_resources(SPRITES)
    for type_id in [*range(18), 99]:
        atlas[f"type-{type_id:02}"] = (upstream / f"PKHeX.Drawing.Misc/Resources/img/types/square/type_icon_{type_id:02}.png").read_bytes()
        atlas[f"tera-{type_id:02}"] = (upstream / f"PKHeX.Drawing.Misc/Resources/img/types/gem/gem_{type_id:02}.png").read_bytes()
    for gender in range(3):
        atlas[f"gender-{gender}"] = (upstream / f"PKHeX.WinForms/Resources/img/Accents/gender_{gender}.png").read_bytes()
    for ball in range(1, 38):
        atlas[f"ball-{ball}"] = read_sprite(f"_ball{ball}")
    for key, source in {"shiny": "rare_icon", "square-shiny": "rare_icon_2", "alpha": "alpha", "gigantamax": "dyna"}.items():
        atlas[key] = read_sprite(source)
    assert all(image.startswith(PNG) for image in atlas.values())
    OUTPUT.write_text(json.dumps({k: base64.b64encode(v).decode("ascii") for k, v in atlas.items()}, indent=2, sort_keys=True) + "\n")
    print(f"Wrote {len(atlas)} original PKHeX images ({OUTPUT.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
