#!/usr/bin/env python3
"""Generate the effect element samples of SkinnedAnimationSample (ADR-0410 to ADR-0412, ADR-0414 to ADR-0416, ADR-0568).

Requires only Python's standard library. Every identifier is derived from the path of its file, so running the script again
rewrites the same files and catalog entries. The effects are written in the layout of the engine serializer, so the .vfx are read and
written back unchanged; the .particle keeps its older version: it loads and plays as written, and an editor save would write
version 11. The effects are:
- BackgroundSky.vfx: a sky and a turning tunnel in the background layer, that fade in and out behind the actor;
- TextureFlow.vfx: two panels whose texture flows by an uv_offset track, at a constant speed then faster and faster;
- MorphShapes.vfx: a shape that changes and holds, a waving grid, and a crystal that bursts while its colours change, from
  glTF files with morph targets that this script writes too;
- CameraFrame.vfx: halos and a disc turned to the camera of each view, and a veil, an emblem and sparks in its frame;
- AnchorPath.vfx: a dart in an arc, a swaying orb, a charge between two hands and a comet that ends on a group;
- LightningStrikes.vfx: ten beams that strike the ground one after the other, different at each play;
- HandArc.vfx: two electric arcs between the two hands;
- CaptureGround.vfx, CaptureCut.vfx and CaptureGroup.vfx: a raised ground, an entity cut in two and a group on a waving surface,
  shown by images of the scene, each with a cutscene of the same name that hides what the image shows.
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
CAPTURE_VERSION = 14
BEAM_VERSION = 15
CUTSCENE_VERSION = 2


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

    def effect(self, name, duration, elements, version=VERSION, **settings):
        path = Path("Effects") / f"{name}.vfx"
        write_document(self.root / path, dict(
            id=self.register(path, name, "vfx"), name=name, type="VisualEffectAsset", version=version, schema_version=version,
            duration_seconds=float(duration), **settings, elements=elements))
        return stable_id(path)

    def cutscene(self, name, roles, actions):
        path = Path("Cutscenes") / f"{name}.cutscene"
        write_document(self.root / path, dict(
            id=self.register(path, name, "cutscene"), name=name, type="CutsceneAsset", version=CUTSCENE_VERSION,
            schema_version=CUTSCENE_VERSION, roles=roles, root_action=dict(type="Sequence", actions=actions)))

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


WHITE = (255, 255, 255, 255)


class Gltf:
    """A glTF file of one node and one mesh, its buffer embedded."""

    def __init__(self, name):
        self.name, self.data, self.views, self.accessors = name, bytearray(), [], []

    def accessor(self, values, code, kind, component, extrema=False):
        self.data.extend(bytes(-len(self.data) % 4))
        encoded = b"".join(struct.pack("<" + code * len(row), *row) for row in values)
        self.views.append(dict(buffer=0, byteOffset=len(self.data), byteLength=len(encoded)))
        self.data.extend(encoded)
        node = dict(bufferView=len(self.views) - 1, componentType=component, count=len(values), type=kind)
        if extrema:
            node.update(min=[min(axis) for axis in zip(*values)], max=[max(axis) for axis in zip(*values)])
        self.accessors.append(node)
        return len(self.accessors) - 1

    def floats(self, values, kind, extrema=False):
        return self.accessor(values, "f", kind, 5126, extrema=extrema)

    def document(self, primitive, target_names, clip, times, weights, image):
        return dict(
            asset=dict(version="2.0", generator="CasaEngine effect element samples"), scene=0, scenes=[dict(nodes=[0])],
            nodes=[dict(name=self.name, mesh=0)],
            meshes=[dict(name=self.name, primitives=[primitive], extras=dict(targetNames=target_names))],
            animations=[dict(name=clip, channels=[dict(sampler=0, target=dict(node=0, path="weights"))],
                             samplers=[dict(input=times, output=weights, interpolation="LINEAR")])],
            accessors=self.accessors, bufferViews=self.views,
            buffers=[dict(byteLength=len(self.data),
                          uri="data:application/octet-stream;base64," + base64.b64encode(bytes(self.data)).decode())],
            materials=[dict(name=self.name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=1,
                                                                      baseColorTexture=dict(index=0)))],
            images=[dict(uri="data:image/png;base64," + base64.b64encode(image).decode())], textures=[dict(source=0)])


def single(value):
    """The nearest 32-bit float: the number a glTF file keeps."""
    return struct.unpack("<f", struct.pack("<f", value))[0]


def text(value):
    """The shortest decimal text that reads back as the same 32-bit float, without a trailing '.0'."""
    for digits in range(1, 10):
        short = f"{value:.{digits}g}"
        if single(float(short)) == value:
            return "0" if float(short) == 0 else short
    return repr(value)


def linear(color):
    """The linear colour that the import turns back into these display bytes, by the curve of the engine; the alpha has none."""
    return tuple((byte / 255) ** 2.2 for byte in color[:3]) + (color[3] / 255,)


def morph_model(project, name, texture_id, image, vertices, triangles, targets, clip, duration, keys, colors=None):
    """
    Writes the glTF source of a model with morph targets, and the static model that its import gives. A target is (name, one
    position delta per vertex or None, one colour of display bytes per vertex or None); a key is (time, {target: weight}).
    """
    gltf = Gltf(name)
    attributes = dict(POSITION=gltf.floats([p for p, _, _ in vertices], "VEC3", True),
                      NORMAL=gltf.floats([n for _, n, _ in vertices], "VEC3"),
                      TEXCOORD_0=gltf.floats([uv for _, _, uv in vertices], "VEC2"))
    if colors:
        attributes["COLOR_0"] = gltf.floats([linear(color) for color in colors], "VEC4")
    gltf_targets, model_targets = [], []
    for target_name, moves, paints in targets:
        entry, model_entry = {}, dict(name=target_name)
        if moves:
            moves = [tuple(single(axis) for axis in move) for move in moves]
            entry["POSITION"] = gltf.floats(moves, "VEC3", True)
            model_entry["positions"] = " ".join(text(axis) for move in moves for axis in move)
        if paints:
            deltas = [tuple(after - before for after, before in zip(paint, base)) for paint, base in zip(paints, colors)]
            entry["COLOR_0"] = gltf.floats([tuple(after - before for after, before in zip(linear(paint), linear(base)))
                                           for paint, base in zip(paints, colors)], "VEC4")
            model_entry["colors"] = " ".join(str(axis) for delta in deltas for axis in delta)
        gltf_targets.append(entry)
        model_targets.append(model_entry)
    primitive = dict(attributes=attributes, material=0, targets=gltf_targets,
                     indices=gltf.accessor([(i,) for corners in triangles for i in corners], "H", "SCALAR", 5123))
    times = gltf.floats([(time,) for time, _ in keys], "SCALAR", True)
    weights = gltf.floats([(weight.get(index, 0.0),) for _, weight in keys for index in range(len(targets))], "SCALAR")
    write(project.root / MODEL_DIR / f"{name}.gltf",
          gltf.document(primitive, [target[0] for target in targets], clip, times, weights, image))
    clips = [dict(name=clip, duration_seconds=single(duration), channels=[dict(nodes=[name], keys=[
        dict(t=single(time), w={str(index): single(value) for index, value in sorted(weight.items()) if value != 0})
        for time, weight in keys])])]
    return project.model(name, texture_id, vertices, triangles, colors, (dict(targets=model_targets), clips))


def outline(shape, angle):
    """The distance from the centre to the edge of a shape in the direction of an angle."""
    if shape == "star":
        phase = (angle / (2 * math.pi) * 5) % 1
        return 0.22 + 0.33 * abs(2 * phase - 1)
    if shape == "square":
        return 0.4 / max(abs(math.cos(angle)), abs(math.sin(angle)))
    if shape == "clover":
        return 0.36 + 0.14 * math.cos(4 * angle)
    return 0.4


def shape_model(project, texture_id, image):
    """A disc that becomes a star, a square, then a clover: each shape is reached, held, and left for the next one."""
    sides = 80
    angles = [2 * math.pi * side / sides for side in range(sides)]
    vertices = [((0, 0, 0), (0, 0, 1), (0.5, 0.5))] + [
        ((0.4 * math.cos(a), 0.4 * math.sin(a), 0), (0, 0, 1), (0.5 + 0.5 * math.cos(a), 0.5 - 0.5 * math.sin(a))) for a in angles]
    triangles = [(0, 1 + side, 1 + (side + 1) % sides) for side in range(sides)]
    targets = []
    for shape in ("star", "square", "clover"):
        gaps = [outline(shape, a) - 0.4 for a in angles]
        targets.append((shape, [(0, 0, 0)] + [(g * math.cos(a), g * math.sin(a), 0) for g, a in zip(gaps, angles)], None))
    keys = [(0, {}), (0.4, {0: 1}), (0.8, {0: 1}), (1.2, {1: 1}), (1.6, {1: 1}), (2, {2: 1})]
    return morph_model(project, "changing-shape", texture_id, image, vertices, triangles, targets, "shapes", 2, keys)


def grid_model(project, texture_id, image):
    """A horizontal grid with a wave that travels along X: a sine and a cosine, whose weights turn around a circle in one second."""
    cells = 24
    vertices = [((column / cells - 0.5, 0, row / cells - 0.5), (0, 1, 0), (column / cells, row / cells))
                for row in range(cells + 1) for column in range(cells + 1)]
    triangles = []
    for row in range(cells):
        for column in range(cells):
            a = row * (cells + 1) + column
            b, c, d = a + 1, a + cells + 1, a + cells + 2
            triangles += [(a, c, b), (b, c, d)]
    waves = [(name, [(0, 0.08 * law(4 * math.pi * p[0]), 0) for p, _, _ in vertices], None)
             for name, law in (("sine", math.sin), ("cosine", math.cos))]
    keys = [(step / 16, {0: math.cos(2 * math.pi * step / 16), 1: -math.sin(2 * math.pi * step / 16)}) for step in range(17)]
    keys = [(time, {index: value for index, value in weight.items() if abs(value) > 1e-9}) for time, weight in keys]
    return morph_model(project, "waving-grid", texture_id, image, vertices, triangles, waves, "wave", 1, keys)


def crystal_model(project, texture_id, image):
    """Two pyramids whose faces have vertices of their own: they fly apart while they go from ice blue to a clear orange."""
    ring = [(0.22 * math.cos(math.pi * side / 3), 0, 0.22 * math.sin(math.pi * side / 3)) for side in range(6)]
    vertices, triangles, moves, colors, paints = [], [], [], [], []
    for side in range(6):
        for tip in ((0, 0.5, 0), (0, -0.5, 0)):
            low, high = ring[side], ring[(side + 1) % 6]
            corners = (tip, high, low) if tip[1] > 0 else (tip, low, high)
            u, v = ([b - a for a, b in zip(corners[0], corner)] for corner in corners[1:])
            normal = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
            length = math.sqrt(sum(axis * axis for axis in normal))
            normal = tuple(axis / length for axis in normal)
            start = len(vertices)
            vertices += [(corner, normal, (0.5, 0.5)) for corner in corners]
            triangles.append((start, start + 1, start + 2))
            moves += [tuple(axis * (0.8 + 0.1 * (side % 3)) for axis in normal)] * 3
            colors += [(255, 255, 255, 255), (120, 190, 255, 255), (120, 190, 255, 255)]
            paints += [(255, 160, 40, 0)] * 3
    keys = [(0, {}), (0.8, {}), (1.6, {0: 1, 1: 1})]
    return morph_model(project, "bursting-crystal", texture_id, image, vertices, triangles,
                       [("burst", moves, None), ("ember", None, paints)], "burst", 1.6, keys, colors)


def morph_shapes(project):
    white = png(4, 4, lambda x, y: WHITE)
    lines = png(64, 64, lambda x, y: (240, 250, 255, 255) if x % 8 == 0 or y % 8 == 0 else (30, 110, 170, 255))
    disc = png(32, 32, lambda x, y: (255, 214, 90, 255) if (x - 15.5) ** 2 + (y - 15.5) ** 2 < 100 else (220, 90, 60, 255))
    shape = shape_model(project, project.texture("shape", disc), disc)
    grid = grid_model(project, project.texture("grid", lines), lines)
    crystal = crystal_model(project, project.texture("white", white), white)
    project.effect("MorphShapes", 3.0, [
        # The clip lasts 2 seconds and does not loop: the clover is held until the end.
        dict(type="mesh", name="Changing shape", model=shape, double_sided=True, rotation_degrees=vec(0, 180, 0),
             anchor=dict(target="$actor", offset=vec(1.1, 1.4, 0)), morph=dict(clip="shapes")),
        dict(type="mesh", name="Waving grid", model=grid, double_sided=True,
             anchor=dict(target="$actor", offset=vec(0, 0.3, 0)), morph=dict(clip="wave", loop=True),
             tracks=dict(scale=track((0, vec(3, 2, 2))))),
        dict(type="mesh", name="Bursting crystal", model=crystal, double_sided=True,
             anchor=dict(target="$actor", offset=vec(-1.1, 1.4, 0)), morph=dict(clip="burst")),
        # The same model a little later and faster: each element has a shape of its own.
        dict(type="mesh", name="Second crystal", start_seconds=0.6, model=crystal, double_sided=True,
             anchor=dict(target="$actor", offset=vec(-1.1, 0.6, 0.8)), morph=dict(clip="burst", speed=2.0),
             tracks=dict(scale=track((0, 0.6)))),
    ])


def halo_image():
    """A soft ring with six rays, so that its turn shows; white, its alpha is the light."""
    size = 128

    def pixel(x, y):
        dx, dy = (x - 63.5) / 63.5, (y - 63.5) / 63.5
        distance = math.hypot(dx, dy)
        ring = max(0.0, 1 - abs(distance - 0.6) / 0.12)
        ray = max(0.0, math.cos(6 * math.atan2(dy, dx))) ** 12 * max(0.0, 1 - distance)
        core = max(0.0, 1 - distance / 0.25) ** 2
        return (255, 255, 255, int(255 * min(1.0, ring + ray + core)))

    return png(size, size, pixel)


def frame_image():
    """A veil with a bright edge: the edge shows that the veil meets the border of the view."""
    width, height = 256, 144

    def pixel(x, y):
        edge = min(x, y, width - 1 - x, height - 1 - y)
        return (255, 210, 110, 255) if edge < 3 else (40, 70, 160, 110)

    return png(width, height, pixel)


def white_gradient(*alphas):
    white = dict(r=255, g=255, b=255, a=255)
    return dict(color_keys=[dict(time=0.0, color=white), dict(time=1.0, color=white)],
                alpha_keys=[dict(time=float(time), alpha=float(alpha)) for time, alpha in alphas])


def curve(value):
    return dict(keys=[dict(time=0.0, value=float(value)), dict(time=1.0, value=float(value))])


def particle(project, name, seed, rate, lifetime, speed, size, radius, space, color, texture_id, emission_seconds=None):
    """A plain spray of additive points, whose light rises then falls. It loops, or stops emitting after emission_seconds."""
    path = Path("Particles") / f"{name}.particle"
    particle_id = project.register(path, name, "particle")
    start = white_gradient()
    for color_key in start["color_keys"]:
        color_key["color"] = dict(zip("rgba", color + (255,)))
    write_document(project.root / path, dict(
        id=particle_id, name=name, type="ParticleEffectAsset", version=2, schema_version=2, seed=seed,
        emitters=[dict(
            name=name, enabled=True, duration=emission_seconds or 2.0, looping=emission_seconds is None, start_delay=0.0, max_particles=128,
            emission=dict(rate_over_time=float(rate), bursts=[]),
            shape=dict(shape_type="Sphere", size=vec(1, 1, 1), radius=radius, angle_degrees=25.0, emit_from_shell=False),
            initial=dict(lifetime=dict(min=lifetime, max=lifetime), speed=dict(min=speed[0], max=speed[1]),
                         rotation=dict(min=0.0, max=0.0), angular_velocity=dict(min=0.0, max=0.0),
                         size=dict(min=dict(x=size, y=size), max=dict(x=size, y=size)), start_color=start),
            simulation=dict(simulation_space=space, gravity=vec(0, -9.81, 0), gravity_scale=0.0, drag=0.0,
                            size_over_lifetime=curve(1), alpha_over_lifetime=curve(1), velocity_over_lifetime=curve(1),
                            color_over_lifetime=white_gradient((0, 0), (0.3, 1), (1, 0))),
            renderer=dict(render_mode="Billboard", texture_asset_id=texture_id,
                          flipbook=dict(columns=1, rows=1, frame_count=1, random_start_frame=False, frames_per_second=0.0,
                                        frame_over_lifetime=curve(0)),
                          blend_mode="Additive", sort_mode="None", depth_test=True, depth_write=False, render_queue=3000, layer=0,
                          always_visible=False))]))
    return particle_id


SOFT_PARTICLE_TEXTURE = "2af8c1e7-8d4e-4a87-b146-8b84d888fff2"


def halo_model(project):
    return project.model("halo", project.texture("halo", halo_image()), *card())


def camera_frame(project):
    halo = halo_model(project)
    veil = project.model("veil", project.texture("veil", frame_image(), texture_filter="Point"), *card())
    sparks = particle(project, "CameraFrameSparks", 412, 24, 1.2, (0.05, 0.2), 0.05, 0.9, "Local", (150, 200, 255),
                      SOFT_PARTICLE_TEXTURE)

    def hand(side):
        return dict(target="$actor", bone=f"mixamorig:{side}Hand")

    def in_camera(distance, unit=None, offset=None):
        camera = dict(distance=float(distance))
        if unit:
            camera["unit"] = unit
        return dict(camera=camera, offset=offset) if offset else dict(camera=camera)

    project.effect("CameraFrame", 2.0, [
        # A turn about the Z axis of the model is a turn in the plane of the image, whatever the view.
        dict(type="mesh", name="Turning halo", model=halo, blend="additive", anchor=hand("Left"), facing="camera_plane",
             tracks=dict(color=track((0, [1.0, 0.7, 0.3])), scale=track((0, 0.7)),
                         rotation=track((0, vec(0, 0, 0)), (2, vec(0, 0, 180))))),
        dict(type="mesh", name="Halo turned to the eye", model=halo, blend="additive", anchor=hand("Right"),
             facing="camera_position", tracks=dict(color=track((0, [0.3, 0.8, 1.0])), scale=track((0, 0.4), (1, 0.8), (2, 0.4)))),
        # Upright whatever the pitch of the camera.
        dict(type="mesh", name="Upright disc", model=halo, blend="additive",
             anchor=dict(target="$actor", offset=vec(0, 2.2, 0)), facing="camera_yaw",
             tracks=dict(color=track((0, [0.5, 1.0, 0.5])), scale=track((0, 0.7)))),
        # One unit is the width of the view along X and its height along Y: the veil fills every view. The near plane of a camera is
        # at one metre unless told otherwise, so the elements of its frame stay beyond.
        dict(type="mesh", name="Full veil", model=veil, anchor=in_camera(1.5, "view"),
             tracks=dict(opacity=track((0, 0), (0.6, 1), (1.4, 1), (2, 0)))),
        # One unit is the height of the view in both directions, so a turn keeps the shape.
        dict(type="mesh", name="Emblem of the view", model=halo, blend="additive",
             anchor=in_camera(1.5, "view_height", vec(0, -0.34, 0.05)),
             tracks=dict(scale=track((0, 0.24)), rotation=track((0, vec(0, 0, 0)), (2, vec(0, 0, -120))))),
        dict(type="particles", name="Sparks before the camera", particle=sparks, anchor=in_camera(2.5)),
    ])


def dart(radius, length, sides):
    """A cone whose tip is at the front of a model, along -Z, closed by a flat tail. V goes from the tip to the tail."""
    front, back = -0.65 * length, 0.35 * length
    slope = math.atan2(radius, length)
    vertices, triangles = [], []
    for side in range(sides):
        a, b = 2 * math.pi * side / sides, 2 * math.pi * (side + 1) / sides
        start = len(vertices)
        for angle, z, reach, v in (((a + b) / 2, front, 0, 0), (a, back, radius, 1), (b, back, radius, 1)):
            normal = (math.cos(angle) * math.cos(slope), math.sin(angle) * math.cos(slope), -math.sin(slope))
            vertices.append(((reach * math.cos(angle), reach * math.sin(angle), z), normal, (0.5, v)))
        triangles.append((start, start + 2, start + 1))
        start = len(vertices)
        for x, y in ((0, 0), (math.cos(b), math.sin(b)), (math.cos(a), math.sin(a))):
            vertices.append(((radius * x, radius * y, back), (0, 0, 1), (0.5, 1)))
        triangles.append((start, start + 2, start + 1))
    return vertices, triangles


def anchor_path(project):
    halo = halo_model(project)
    gradient = png(4, 32, lambda x, y: (255, 230, 120, 255) if y < 10 else (200, 60 + 2 * y, 50, 255))
    bolt = project.model("dart", project.texture("dart", gradient), *dart(0.09, 0.6, 12))
    comet = particle(project, "AnchorPathComet", 411, 60, 0.5, (0.0, 0.15), 0.14, 0.05, "World", (120, 255, 170),
                     SOFT_PARTICLE_TEXTURE, emission_seconds=0.93333334)  # 14 steps, as the float the serializer writes

    def hand(side):
        return dict(target="$actor", bone=f"mixamorig:{side}Hand")

    def before(role):
        return dict(target=f"${role}", offset=vec(0, 1, 0))

    group = ["$first", "$second", "$third"]
    project.effect("AnchorPath", 4.0, [
        # A shot in an arc: it points up at the start, along the ground at the top, down at the arrival.
        dict(type="mesh", name="Arcing dart", end_seconds=1.2, model=bolt, anchor=hand("Left"), end_anchor=before("first"),
             path=dict(orient="along", arc=dict(up=1.2))),
        # Three metres a second, a sway that is nil at both ends, then held at the arrival.
        dict(type="mesh", name="Swaying orb", start_seconds=0.4, end_seconds=2.6, model=halo, blend="additive",
             anchor=hand("Right"), end_anchor=before("second"),
             path=dict(speed=3.0, wave=dict(side=0.35, up=0.15, frequency_hz=2.0, taper=True)), facing="camera_plane",
             tracks=dict(color=track((0, [0.4, 0.7, 1.0])), scale=track((0, 0.5)))),
        # One key at a half: midway between the two hands, whatever the body does.
        dict(type="mesh", name="Charge between the hands", model=halo, blend="additive", anchor=hand("Left"),
             end_anchor=hand("Right"), facing="camera_plane",
             tracks=dict(color=track((0, [1.0, 0.6, 0.3])), scale=track((0, 0.0), (1.5, 0.45)), path_progress=track((0, 0.5)))),
        # Toward the centre of the three roots. The emission stops with the flight (3.6 m at 4 m/s, 14 steps) and the
        # element stays at the arrival, so that the last particles finish their life: an element that ends takes them with it.
        dict(type="particles", name="Comet to the group", start_seconds=1.6, particle=comet,
             anchor=dict(target="$actor", offset=vec(0, 2.2, 0)), end_anchor=dict(targets=group, offset=vec(0, 0.3, 0)),
             path=dict(speed=4.0, arc=dict(side=1.0, up=0.5))),
    ])


def bolt_image():
    """A light that is strongest on the middle of the ribbon, with one brighter pulse along it: it repeats along U."""
    def pixel(x, y):
        core = math.exp(-(((y + 0.5) / 32 - 0.5) / 0.16) ** 2)
        pulse = 0.55 + 0.45 * (0.5 + 0.5 * math.cos(2 * math.pi * (x + 0.5) / 64)) ** 4
        return 255, 255, 255, round(255 * core * pulse)

    return png(64, 32, pixel)


def gradient(*keys):
    """A colour along a beam: (time, (r, g, b), intensity), opaque."""
    return dict(color_keys=[dict(time=float(t), color=dict(zip("rgba", (*color, 255))), intensity=float(k)) for t, color, k in keys],
                alpha_keys=[dict(time=0.0, alpha=1.0), dict(time=1.0, alpha=1.0)])


def widths(*keys):
    return dict(keys=[dict(time=float(t), value=float(v)) for t, v in keys])


def lightning_strikes(project):
    texture = project.texture("bolt", bolt_image())
    ground = [(-1.6, 1.4), (1.9, 0.9), (0.3, 2.6), (-3.1, 0.2), (3.4, 2.0), (-0.9, 3.4), (2.6, -1.3), (-2.4, -1.1), (4.3, 0.3), (-4.2, 2.3)]

    def strike(index, x, z):
        start = round(0.12 * index, 6)

        def at(seconds):
            return round(start + seconds, 6)

        return dict(
            type="beam", name=f"Strike {index + 1}", **(dict(start_seconds=start) if start else {}), end_seconds=at(0.6),
            anchor=dict(position=vec(round(x + 0.8, 6), 9, z)), end_anchor=dict(position=vec(x, 0, z)),
            segments=18, width=0.3, width_over_length=widths((0, 1), (1, 0.5)),
            color_over_length=gradient((0, (120, 150, 255), 2), (1, (210, 225, 255), 4)),
            jitter=0.4, branches=dict(count=3, length_max=0.35, angle_degrees=35.0),
            texture=texture, texture_mode="tile", texture_tile_length=4.0, blend="additive",
            # The keys of a track are on the clock of the effect. The bolt is drawn from the sky to the ground in 0.2 s, its light runs
            # down along it, and it goes out.
            tracks=dict(visible_length=track((start, 0), (at(0.2), 1)),
                        uv_offset=track((start, dict(x=0.0, y=0.0)), (at(0.6), dict(x=-2.0, y=0.0))),
                        opacity=track((at(0.35), 1), (at(0.6), 0))))

    project.effect("LightningStrikes", 2.0, [strike(index, x, z) for index, (x, z) in enumerate(ground)],
                   version=BEAM_VERSION, random_seed=True)


def hand_arc(project):
    texture = project.texture("bolt", bolt_image())

    def arc(name, width, jitter, interval, color):
        return dict(
            type="beam", name=name, anchor=dict(target="$actor", bone="mixamorig:LeftHand"),
            end_anchor=dict(target="$actor", bone="mixamorig:RightHand"), segments=10, width=width,
            color_over_length=gradient((0, color, 3), (1, color, 3)), jitter=jitter, jitter_interval_seconds=interval, jitter_smooth=True,
            jitter_scroll_speed=0.5, texture=texture, blend="additive")

    project.effect("HandArc", 2.0, [
        arc("Bright arc", 0.04, 0.04, 0.2, (150, 210, 255)),
        arc("Wild arc", 0.025, 0.1, 0.12, (110, 120, 255)),
    ], version=BEAM_VERSION)


def part(size, *corners):
    """A part of a card of one side, given counterclockwise by its corners in fractions from the top left: the UV are those of the whole card."""
    vertices = [(((u - 0.5) * size, (0.5 - v) * size, 0), (0, 0, 1), (u, v)) for u, v in corners]
    return vertices, [(0, index, index + 1) for index in range(1, len(corners) - 1)]


def scene_captures(project):
    """Three effects that show an image of the scene, each with the cutscene that hides what it shows and brings it back (ADR-0568)."""
    white = project.texture("white", png(4, 4, lambda x, y: WHITE))
    left = project.model("cut-left", white, *part(2.4, (0, 0), (0, 1), (0.4, 1), (0.6, 0)))
    right = project.model("cut-right", white, *part(2.4, (0.6, 0), (0.4, 1), (1, 1), (1, 0)))
    grid = stable_id(MODEL_DIR / "waving-grid.staticModel")

    # A tile of 3 m, whose top is 0.1 m above its centre. It leaves the ground flat and comes back flat: the relay is not seen.
    ground = project.effect("CaptureGround", 2.4, version=CAPTURE_VERSION, captures=dict(ground=dict(
        source="entities", targets=["$ground"],
        camera=dict(anchor=dict(target="$ground", offset=vec(0, 3, 0)), rotation_degrees=vec(-90, 0, 0), width=3.0, height=3.0,
                    near=0.1, far=5.0),
        pixel_width=512, pixel_height=512)), elements=[
        dict(type="mesh", name="Raised ground", model=grid, double_sided=True, anchor=dict(target="$ground", offset=vec(0, 0.1, 0)),
             morph=dict(clip="wave", loop=True), texture_capture="ground", surface="opaque",
             tracks=dict(position=track((0, vec(0, 0, 0)), (0.6, vec(0, 0.6, 0)), (1.8, vec(0, 0.6, 0)), (2.4, vec(0, 0, 0))),
                         scale=track((0, vec(3, 0.01, 3)), (0.6, vec(3, 2, 3)), (1.8, vec(3, 2, 3)), (2.4, vec(3, 0.01, 3))))),
    ])

    # The two parts share the slanted edge of the cut, on the frame of the image: at the first step they are the entity.
    def slide(side):
        return track((0, vec(0, 0, 0)), (0.133333, vec(0.22 * side, 0, 0)), (0.266667, vec(0.38 * side, 0, 0)),
                     (0.4, vec(0.47 * side, 0, 0)), (0.533333, vec(0.5 * side, 0, 0)))

    cut = project.effect("CaptureCut", 0.8, version=CAPTURE_VERSION, captures=dict(body=dict(
        source="entities", targets=["$target"],
        camera=dict(type="view", anchor=dict(target="$target", offset=vec(0, 1, 0)), width=2.4, height=2.4),
        transparent=True, pixel_width=512, pixel_height=512)), elements=[
        dict(type="mesh", name=name, model=model, double_sided=True, anchor=dict(capture="body"),
             texture_capture="body", tracks=dict(position=slide(side)))
        for name, model, side in (("Left part", left, -1), ("Right part", right, 1))
    ])

    # The grid lies along X and Z: a quarter of a turn stands it up on the frame, its wave towards the eye.
    group = project.effect("CaptureGroup", 2.4, version=CAPTURE_VERSION, captures=dict(party=dict(
        source="entities", group="party",
        camera=dict(type="view", anchor=dict(target="$centre", offset=vec(0, 1, 0)), width=3.2, height=2.4),
        transparent=True, update="every_frame", pixel_width=768, pixel_height=576)), elements=[
        dict(type="mesh", name="Waving party", model=grid, double_sided=True, rotation_degrees=vec(90, 0, 0), anchor=dict(capture="party"),
             morph=dict(clip="wave", loop=True), texture_capture="party",
             tracks=dict(scale=track((0, vec(3.2, 0.01, 2.4)), (0.6, vec(3.2, 4, 2.4)), (1.8, vec(3.2, 4, 2.4)), (2.4, vec(3.2, 0.01, 2.4))))),
    ])

    def play(effect, seconds, **subject):
        return [dict(type="At", seconds=0.8, actions=[
                    dict(type="Parallel", actions=[dict(type="PlayEffect", effect=effect, wait=False),
                                                   dict(type="SetVisible", visible=False, **subject)])]),
                dict(type="At", seconds=seconds, actions=[dict(type="SetVisible", visible=True, **subject)])]

    project.cutscene("CaptureGround", ["ground"], play(ground, 2.4, entity="$ground"))
    project.cutscene("CaptureCut", ["target"], play(cut, 1.6, entity="$target"))
    project.cutscene("CaptureGroup", ["centre"], play(group, 2.4, group="party"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    project = Project(parser.parse_args().project)
    background_sky(project)
    texture_flow(project)
    morph_shapes(project)
    camera_frame(project)
    anchor_path(project)
    lightning_strikes(project)
    hand_arc(project)
    scene_captures(project)
    project.save()


if __name__ == "__main__":
    main()
