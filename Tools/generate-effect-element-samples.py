#!/usr/bin/env python3
"""Generate the effect element samples of SkinnedAnimationSample (ADR-0410, ADR-0411, ADR-0412, ADR-0414, ADR-0415).

Requires only Python's standard library. Every identifier is derived from the path of its file, so running the script again
rewrites the same files and catalog entries. The effects are written in the layout of the engine serializer, so they are read
and written back unchanged. The effects are:
- BackgroundSky.vfx: a sky and a turning tunnel in the background layer, that fade in and out behind the actor;
- TextureFlow.vfx: two panels whose texture flows by an uv_offset track, at a constant speed then faster and faster.
"""

import argparse
import base64
import json
import math
from pathlib import Path
import struct
import uuid
import zlib


MODEL_DIR = Path("Models/EffectElements")
TEXTURE_DIR = Path("Textures/EffectElements")
NAMESPACE = uuid.UUID("7d0c1c56-5c0b-4b53-9d0e-0b1f7a2f4c12")
VERSION = 12


def stable_id(path):
    return str(uuid.uuid5(NAMESPACE, Path(path).as_posix()))


def write(path, data):
    """A model, texture or image file, in the layout of the other generated samples."""
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, bytes):
        path.write_bytes(data)
    else:
        path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")


def write_document(path, data):
    """A .vfx or .particle document, in the layout the engine serializer writes: indented by two spaces, no final newline."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2), encoding="utf-8", newline="\n")


def png(width, height, pixel):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    raw = b"".join(b"\0" + bytes(c for x in range(width) for c in pixel(x, y)) for y in range(height))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def vec(*values):
    return dict(zip("xyz", (float(value) for value in values)))


def key(t, v):
    return dict(t=float(t), v=v)


def track(*keys, interpolation=None):
    """A track of an effect: (time, value) pairs, linear unless told otherwise."""
    head = dict(interpolation=interpolation) if interpolation else {}
    return dict(head, keys=[key(t, float(v) if isinstance(v, (int, float)) else v) for t, v in keys])


class Project:
    """The project folder and its catalog."""

    def __init__(self, root):
        self.root = root
        self.catalog_path = root / "AssetInfos.json"
        self.catalog_bytes = self.catalog_path.read_bytes()
        self.catalog = json.loads(self.catalog_bytes.decode("utf-8-sig"))

    def register(self, path, name, asset_type=None):
        path = Path(path)
        entry = dict(id=stable_id(path), name=name, file_name=str(path).replace("/", "\\"))
        if asset_type:
            entry["asset_type"] = asset_type
        entries = self.catalog["asset_infos"]
        for index, existing in enumerate(entries):
            if existing["file_name"].replace("\\", "/") == path.as_posix():
                entries[index] = entry
                break
        else:
            entries.append(entry)
        return entry["id"]

    def texture(self, name, image, address="Clamp", texture_filter="Linear"):
        """Writes an image and its texture, and returns the identifier of the texture."""
        image_path, texture_path = TEXTURE_DIR / f"{name}.png", TEXTURE_DIR / f"{name}.texture"
        write(self.root / image_path, image)
        image_id = self.register(image_path, f"effect-elements-{name}-image", "png")
        texture_id = self.register(texture_path, f"effect-elements-{name}", "texture")
        write(self.root / texture_path, dict(
            id=texture_id, name=f"effect-elements-{name}", texture_asset_id=image_id,
            sampler_state=dict(texture_filter=texture_filter, address_u=address, address_v=address, address_w=address,
                               border_color=dict(r=255, g=255, b=255, a=255), max_anisotropy=4, max_mip_level=0,
                               mip_map_level_of_detail_bias=0.0, comparison_function="Never", filter_mode="Default")))
        return texture_id

    def model(self, name, texture_id, vertices, triangles, colors=None, morph=None):
        """
        Writes a static model of one mesh and returns its identifier. A vertex is (position, normal, uv); a triangle lists its
        corners counterclockwise seen from its front, as glTF does, and is written in the opposite order, as the importer does.
        """
        path = MODEL_DIR / f"{name}.staticModel"
        model_id = self.register(path, f"effect-elements-{name}", "staticmodel")
        mesh = dict(name=name, slot_name=name, material_slot_index=0, primitive_type="TriangleList", material_index=-1,
                    texture_asset_id=texture_id,
                    vertices=[dict(position=vec(*p), normal=vec(*n), texture_coordinate=dict(x=float(uv[0]), y=float(uv[1])))
                              for p, n, uv in vertices])
        if colors:
            mesh["colors"] = [list(color) for color in colors]
        mesh["indices"] = [corner for a, b, c in triangles for corner in (a, c, b)]
        document = dict(id=model_id, name=f"effect-elements-{name}",
                        root_node=dict(name=name, mesh_index=0, position=vec(0, 0, 0),
                                       rotation=dict(x=0.0, y=0.0, z=0.0, w=1.0), scale=vec(1, 1, 1), children=[]),
                        meshes=[mesh])
        if morph:
            mesh["morph"], document["morph_clips"] = morph
        write(self.root / path, document)
        return model_id

    def effect(self, name, duration, elements):
        path = Path("Effects") / f"{name}.vfx"
        write_document(self.root / path, dict(
            id=self.register(path, name, "vfx"), name=name, type="VisualEffectAsset", version=VERSION, schema_version=VERSION,
            duration_seconds=float(duration), elements=elements))

    def save(self):
        crlf = b"\r\n" in self.catalog_bytes
        text = json.dumps(self.catalog, indent=2) + "\n"
        self.catalog_path.write_bytes(text.replace("\n", "\r\n").encode("utf-8") if crlf else text.encode("utf-8"))


def card(size=1.0):
    """A square card facing +Z, its UV from (0, 0) at the top left to (1, 1)."""
    half = size / 2
    corners = [((-half, half), (0, 0)), ((-half, -half), (0, 1)), ((half, -half), (1, 1)), ((half, half), (1, 0))]
    return [((x, y, 0), (0, 0, 1), uv) for (x, y), uv in corners], [(0, 1, 2), (0, 2, 3)]


def tube(radius, length, sides, turns_u, turns_v):
    """An open tube along Z, seen from the inside. U goes around, V along the length."""
    vertices, triangles = [], []
    for ring in (0, 1):
        for side in range(sides + 1):
            angle = 2 * math.pi * side / sides
            x, y = math.cos(angle), math.sin(angle)
            vertices.append(((radius * x, radius * y, length * (ring - 0.5)), (-x, -y, 0),
                             (turns_u * side / sides, turns_v * ring)))
    for side in range(sides):
        a, b, c, d = side, side + 1, side + sides + 1, side + sides + 2
        triangles += [(a, c, b), (b, c, d)]
    return vertices, triangles


def dome(radius, slices, stacks):
    """A sphere seen from the inside. U goes around, V from the top to the bottom."""
    vertices, triangles = [], []
    for stack in range(stacks + 1):
        polar = math.pi * stack / stacks
        for side in range(slices + 1):
            angle = 2 * math.pi * side / slices
            normal = (math.sin(polar) * math.cos(angle), math.cos(polar), math.sin(polar) * math.sin(angle))
            vertices.append((tuple(radius * axis for axis in normal), tuple(-axis for axis in normal),
                             (side / slices, stack / stacks)))
    for stack in range(stacks):
        for side in range(slices):
            a = stack * (slices + 1) + side
            b, c, d = a + 1, a + slices + 1, a + slices + 2
            triangles += [(a, c, b), (b, c, d)]
    return vertices, triangles


def sky_image():
    """A dusk gradient, dark at the top and warm at the horizon, with a few stars in its upper part."""
    width, height = 128, 64
    stars = {((index * 53 + 17) % width, (index * 29 + 5) % 24) for index in range(40)}

    def pixel(x, y):
        if (x, y) in stars:
            return (235, 240, 255, 255)
        t = min(1.0, y / 34)
        if y > 34:
            t = max(0.0, 1.0 - (y - 34) / 20)
            return (int(30 + 190 * t), int(26 + 90 * t), int(46 + 44 * t), 255)
        return (int(12 + 208 * t ** 2), int(16 + 100 * t ** 2), int(52 + 38 * t), 255)

    return png(width, height, pixel)


def tunnel_image():
    """Cyan streaks on a transparent ground, that a rotation shows."""
    def pixel(x, y):
        band = (x + y // 4) % 16
        glow = max(0, 5 - abs(band - 5))
        return (60 + 30 * glow, 150 + 20 * glow, 255, 50 * glow)

    return png(64, 64, pixel)


def background_sky(project):
    sky = project.model("sky-dome", project.texture("sky", sky_image(), "Wrap"), *dome(8.0, 32, 16))
    tunnel = project.model("tunnel", project.texture("tunnel", tunnel_image(), "Wrap"), *tube(2.0, 12.0, 32, 4, 6))
    around = dict(target="$actor", offset=vec(0, 1, 0))
    layer = dict(render_layer="background")
    project.effect("BackgroundSky", 4.0, [
        # The tunnel comes first in the file: its priority, not its place, draws it over the sky.
        dict(type="mesh", name="Tunnel", start_seconds=1.0, model=tunnel, blend="additive", anchor=around, **layer,
             background_priority=1,
             tracks=dict(opacity=track((0, 0), (0.6, 1), (2.0, 1), (2.6, 0)),
                         rotation=track((0, vec(0, 0, 0)), (3, vec(0, 0, 270))))),
        dict(type="mesh", name="Sky", model=sky, anchor=around, **layer,
             tracks=dict(opacity=track((0, 0), (0.6, 1), (3.2, 1), (3.8, 0)))),
    ])


def flow_image():
    """A tile that repeats: an arrow that points to the top, on a ground that goes from blue to violet."""
    def pixel(x, y):
        offset = abs(x - 15.5)
        if (6 <= y < 18 and offset <= y - 5) or (18 <= y < 28 and offset <= 4):
            return (255, 240, 190, 255)
        return (40 + 3 * y, 70, 200 - 2 * y, 255)

    return png(32, 32, pixel)


def texture_flow(project):
    vertices, triangles = card()
    # Two tiles across and four along the height, on a panel of 1 x 2 m.
    vertices = [((x, 2 * y, z), normal, (2 * u, 4 * v)) for (x, y, z), normal, (u, v) in vertices]
    panel = project.model("flow-panel", project.texture("flow", flow_image(), "Wrap"), vertices, triangles)

    def element(name, x, offset):
        return dict(type="mesh", name=name, model=panel, double_sided=True, rotation_degrees=vec(0, 180, 0),
                    anchor=dict(target="$actor", offset=vec(x, 1.2, 0.8)), tracks=dict(uv_offset=offset))

    # A growing V moves the image up, so the arrows go where they point. Both panels move by four tiles in two seconds: at a
    # constant speed, then with the square of the time, sampled at each fifth of a second.
    project.effect("TextureFlow", 2.0, [
        element("Constant flow", 1.1, track((0, dict(x=0.0, y=0.0)), (2, dict(x=0.0, y=4.0)))),
        element("Accelerated flow", -1.1, track(*[(round(step / 5, 1), dict(x=0.0, y=round(step * step / 25, 4)))
                                                  for step in range(11)])),
    ])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    project = Project(parser.parse_args().project)
    background_sky(project)
    texture_flow(project)
    project.save()


if __name__ == "__main__":
    main()
