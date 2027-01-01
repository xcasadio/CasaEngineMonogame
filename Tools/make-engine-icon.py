#!/usr/bin/env python3
"""Builds the engine icon (.ico) from its SVG source, Branding/CasaEngine-Gear-v2.svg.

Usage: python Tools/make-engine-icon.py [--preview <folder>]

Each size is drawn from the SVG by a headless Microsoft Edge, so no size is a scaled copy of another one. Only the
Python standard library and Edge are needed; neither is a dependency of the engine. The .ico is written in Branding/
and, for the MGUI programs, at the root of the MGUI submodule when it is checked out. --preview also writes one PNG
per size in a folder, to look at them.
"""
import argparse
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import zlib
from pathlib import Path

SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)
# Up to this size the blurred edges make the C hard to read: they are tightened, the drawing is unchanged.
SHARPENED_UP_TO = 24
SHARPENING = 1.6
ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "Branding" / "CasaEngine-Gear-v2.svg"
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def find_edge():
    candidates = [shutil.which("msedge")]
    for variable in ("ProgramFiles(x86)", "ProgramFiles"):
        if variable in os.environ:
            candidates.append(str(Path(os.environ[variable]) / "Microsoft" / "Edge" / "Application" / "msedge.exe"))
    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return candidate
    sys.exit("Microsoft Edge was not found.")


def read_png(data):
    """Returns the RGBA rows of an 8-bit, non interlaced RGB or RGBA PNG, which is what Edge writes."""
    position, compressed = len(PNG_SIGNATURE), b""
    while position < len(data):
        length, kind = struct.unpack_from(">I4s", data, position)
        chunk = data[position + 8:position + 8 + length]
        position += length + 12
        if kind == b"IHDR":
            width, height, depth, color, _, _, interlace = struct.unpack(">IIBBBBB", chunk)
        elif kind == b"IDAT":
            compressed += chunk
    if depth != 8 or color not in (2, 6) or interlace:
        sys.exit(f"Unexpected PNG from Edge: depth {depth}, color type {color}.")
    channels = 4 if color == 6 else 3
    stride = width * channels
    raw = zlib.decompress(compressed)
    rows, previous = [], bytearray(stride)
    for y in range(height):
        start = y * (stride + 1)
        method, line = raw[start], bytearray(raw[start + 1:start + 1 + stride])
        for i in range(stride):
            left = line[i - channels] if i >= channels else 0
            up = previous[i]
            corner = previous[i - channels] if i >= channels else 0
            if method == 1:
                line[i] = (line[i] + left) & 0xFF
            elif method == 2:
                line[i] = (line[i] + up) & 0xFF
            elif method == 3:
                line[i] = (line[i] + (left + up) // 2) & 0xFF
            elif method == 4:
                estimate = left + up - corner
                distances = (abs(estimate - left), abs(estimate - up), abs(estimate - corner))
                line[i] = (line[i] + (left, up, corner)[distances.index(min(distances))]) & 0xFF
        previous = line
        if channels == 3:
            line = b"".join(bytes(line[i:i + 3]) + b"\xff" for i in range(0, stride, 3))
        rows.append(bytes(line))
    return rows


def sharpen(row):
    """Steepens the edge between the black and the yellow of the drawing, whose red channel goes from 0 to 255."""
    result = bytearray()
    for i in range(0, len(row), 4):
        share = min(1.0, max(0.0, (row[i] / 255 - 0.5) * SHARPENING + 0.5))
        result += bytes((round(255 * share), round(207 * share), 0, row[i + 3]))
    return bytes(result)


def write_png(rows):
    size = len(rows)

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    body = zlib.compress(b"".join(b"\x00" + row for row in rows), 9)
    return PNG_SIGNATURE + chunk(b"IHDR", header) + chunk(b"IDAT", body) + chunk(b"IEND", b"")


def write_bitmap(rows):
    """The icon form of a 32-bit bitmap: bottom-up BGRA pixels, then the transparency mask."""
    size = len(rows)
    mask_stride = (size + 31) // 32 * 4
    pixels, mask = bytearray(), bytearray()
    for row in reversed(rows):
        for i in range(0, size * 4, 4):
            red, green, blue, alpha = row[i:i + 4]
            pixels += bytes((blue, green, red, alpha))
        line = bytearray(mask_stride)
        for x in range(size):
            if row[x * 4 + 3] == 0:
                line[x // 8] |= 0x80 >> (x % 8)
        mask += line
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, len(pixels) + len(mask), 0, 0, 0, 0)
    return header + bytes(pixels) + bytes(mask)


def render(edge, size, folder):
    page = folder / f"{size}.html"
    page.write_text(
        "<!doctype html><style>html,body{margin:0;background:transparent}img{display:block}</style>"
        f'<img src="{SOURCE.as_uri()}" width="{size}" height="{size}">', encoding="utf-8")
    shot = folder / f"{size}.png"
    # No pipes: Edge leaves helper processes that would keep them open.
    subprocess.run(
        [edge, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
         "--no-first-run", "--default-background-color=00000000", f"--user-data-dir={folder / 'profile'}",
         "--window-size=600,600", f"--screenshot={shot}", page.as_uri()],
        check=True, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=60)
    # Edge may hand the work to another process and return before the file is written.
    for _ in range(200):
        if shot.is_file() and shot.read_bytes().endswith(b"IEND\xaeB`\x82"):
            return [row[:size * 4] for row in read_png(shot.read_bytes())[:size]]
        time.sleep(0.1)
    sys.exit(f"Edge wrote no picture for the size {size}.")


def write_icon(images):
    entries, blobs = b"", b""
    offset = 6 + 16 * len(images)
    for size, rows in images:
        blob = write_png(rows) if size >= 256 else write_bitmap(rows)
        entries += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(blob), offset)
        blobs += blob
        offset += len(blob)
    return struct.pack("<HHH", 0, 1, len(images)) + entries + blobs


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--preview", type=Path, help="folder that receives one PNG per size")
    arguments = parser.parse_args()
    edge = find_edge()
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temporary:
        images = [(size, render(edge, size, Path(temporary))) for size in SIZES]
    images = [(size, [sharpen(row) for row in rows] if size <= SHARPENED_UP_TO else rows) for size, rows in images]
    icon = write_icon(images)
    targets = [ROOT / "Branding" / "CasaEngine.ico"]
    if (ROOT / "MGUI" / "MGUI.Core").is_dir():
        targets.append(ROOT / "MGUI" / "CasaEngine.ico")
    for target in targets:
        target.write_bytes(icon)
        print(f"{target.relative_to(ROOT)}: {len(icon)} bytes, sizes {', '.join(str(s) for s in SIZES)}")
    if arguments.preview:
        arguments.preview.mkdir(parents=True, exist_ok=True)
        for size, rows in images:
            (arguments.preview / f"icon-{size}.png").write_bytes(write_png(rows))


if __name__ == "__main__":
    main()
