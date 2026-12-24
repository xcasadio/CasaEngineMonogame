#!/usr/bin/env python3
"""Generate the mesh motion samples of SkinnedAnimationSample (ADR-0384, ADR-0476). Requires only Python's standard library.

Writes a square card whose UV cover one cell, an atlas of 4 x 2 numbered cells, a particle atlas of two rows of 4 cells,
the imported model, material and textures of the card, a particle effect that draws one row per particle, and the effect
MeshMotion.vfx: the card turns on three axes with a rotation track and shows its cells with a flipbook of 2 pages of 4 cells.
The effect MeshUvTracks.vfx shows three of these cards moved by the texture offset and scale tracks.
Every identifier is derived from the path of its file, so running the script again rewrites the same files and catalog
entries. The documents are written in the layout of the engine serializer, so they are read and written back unchanged.
"""

import argparse
import base64
import json
from pathlib import Path
import struct
import uuid
import zlib


MODEL_DIR = Path("Models/MeshMotion")
TEXTURE_DIR = Path("Textures/MeshMotion")
NAMESPACE = uuid.UUID("5ffe65d3-bf47-4de9-987e-3d3ee2b3304e")

# A 3 x 5 font for the digits 1 to 8, one string per row, '#' for an inked pixel.
DIGITS = {
    1: (".#.", "##.", ".#.", ".#.", "###"),
    2: ("##.", "..#", ".#.", "#..", "###"),
    3: ("##.", "..#", ".#.", "..#", "##."),
    4: ("#.#", "#.#", "###", "..#", "..#"),
    5: ("###", "#..", "##.", "..#", "##."),
    6: (".##", "#..", "###", "#.#", "###"),
    7: ("###", "..#", ".#.", ".#.", ".#."),
    8: ("###", "#.#", "###", "#.#", "###"),
}

# One background per cell of the card atlas, read row by row from the top: page 0 is warm, page 1 is cold.
CELL_COLORS = [
    (214, 64, 52), (230, 126, 34), (241, 196, 15), (186, 120, 60),
    (41, 128, 185), (22, 160, 133), (142, 68, 173), (52, 73, 94),
]


def stable_id(path):
    return str(uuid.uuid5(NAMESPACE, Path(path).as_posix()))


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, bytes):
        path.write_bytes(data)
    else:
        path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")


def write_document(path, data):
    """A .vfx or .particle document, in the layout the engine serializer writes: indented by two spaces, no final newline."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2), encoding="utf-8", newline="\n")


def curve(value):
    return dict(keys=[dict(time=0.0, value=value), dict(time=1.0, value=value)])


def white_gradient():
    white = dict(r=255, g=255, b=255, a=255)
    return dict(color_keys=[dict(time=0.0, color=white), dict(time=1.0, color=white)], alpha_keys=[])


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def png(width, height, pixel):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    raw = b"".join(b"\0" + bytes(c for x in range(width) for c in pixel(x, y)) for y in range(height))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def card_atlas():
    """4 x 2 cells of 32 pixels: a plain background, a white border and the number of the cell, 1 to 8."""
    cell = 32

    def pixel(x, y):
        column, row = x // cell, y // cell
        index = row * 4 + column
        local_x, local_y = x % cell, y % cell
        if local_x in (0, cell - 1) or local_y in (0, cell - 1):
            return (255, 255, 255, 255)
        # The digit, 3 x 5 pixels scaled by 4, centred: 12 x 20 pixels from (10, 6).
        font_x, font_y = (local_x - 10) // 4, (local_y - 6) // 4
        if 0 <= font_x < 3 and 0 <= font_y < 5 and local_x >= 10 and local_y >= 6 and DIGITS[index + 1][font_y][font_x] == "#":
            return (255, 255, 255, 255)
        return CELL_COLORS[index] + (255,)

    return png(4 * cell, 2 * cell, pixel)


def particle_atlas():
    """2 rows of 4 cells of 16 pixels: row 0 orange discs that grow, row 1 cyan squares that grow."""
    cell = 16

    def pixel(x, y):
        column, row = x // cell, y // cell
        local_x, local_y = x % cell - 7.5, y % cell - 7.5
        radius = 3 + column * 1.5
        if row == 0:
            inside = local_x * local_x + local_y * local_y <= radius * radius
            return (255, 150, 40, 255 if inside else 0)
        inside = abs(local_x) <= radius and abs(local_y) <= radius
        return (60, 220, 255, 255 if inside else 0)

    return png(4 * cell, 2 * cell, pixel)


def card_gltf(image):
    """A square card of 1 m in the XY plane, facing +Z, its UV from (0, 0) at the top left to (1, 1)."""
    positions = [(-0.5, 0.5, 0), (-0.5, -0.5, 0), (0.5, -0.5, 0), (0.5, 0.5, 0)]
    uv = [(0, 0), (0, 1), (1, 1), (1, 0)]
    indices = [0, 1, 2, 0, 2, 3]
    data = bytearray()
    views, accessors = [], []

    def accessor(values, code, kind, component, extrema=False):
        data.extend(bytes(-len(data) % 4))
        encoded = b"".join(struct.pack("<" + code * len(row), *row) for row in values)
        views.append(dict(buffer=0, byteOffset=len(data), byteLength=len(encoded)))
        data.extend(encoded)
        node = dict(bufferView=len(views) - 1, componentType=component, count=len(values), type=kind)
        if extrema:
            node.update(min=[min(axis) for axis in zip(*values)], max=[max(axis) for axis in zip(*values)])
        accessors.append(node)
        return len(accessors) - 1

    attributes = {
        "POSITION": accessor(positions, "f", "VEC3", 5126, True),
        "NORMAL": accessor([(0, 0, 1)] * 4, "f", "VEC3", 5126),
        "TEXCOORD_0": accessor(uv, "f", "VEC2", 5126),
    }
    primitive = dict(attributes=attributes, indices=accessor([(i,) for i in indices], "H", "SCALAR", 5123), material=0)
    return dict(asset=dict(version="2.0", generator="CasaEngine mesh motion sample"),
                scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name="numbered-card", mesh=0)],
                meshes=[dict(primitives=[primitive])], accessors=accessors, bufferViews=views,
                buffers=[dict(byteLength=len(data), uri="data:application/octet-stream;base64," + base64.b64encode(data).decode())],
                materials=[dict(name="numbered-card", pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=1,
                                                                                baseColorTexture=dict(index=0)))],
                images=[dict(uri="data:image/png;base64," + base64.b64encode(image).decode())],
                textures=[dict(source=0)])


def vec(*values):
    return dict(zip("xyz", (float(value) for value in values)))


def uv(u, v):
    return dict(x=float(u), y=float(v))


def uv_track(*keys, step=False):
    track = dict(interpolation="step") if step else {}
    track["keys"] = [dict(t=float(time), v=uv(*value)) for time, value in keys]
    return track


def sampler():
    return dict(texture_filter="Point", address_u="Clamp", address_v="Clamp", address_w="Clamp",
                border_color=dict(r=255, g=255, b=255, a=255), max_anisotropy=4, max_mip_level=0,
                mip_map_level_of_detail_bias=0.0, comparison_function="Never", filter_mode="Default")


def generate(root):
    catalog_path = root / "AssetInfos.json"
    catalog_bytes = catalog_path.read_bytes()
    catalog = json.loads(catalog_bytes.decode("utf-8-sig"))
    entries = catalog["asset_infos"]

    def register(path, name, asset_type=None):
        path = Path(path)
        asset_id = stable_id(path)
        entry = dict(id=asset_id, name=name, file_name=str(path).replace("/", "\\"))
        if asset_type:
            entry["asset_type"] = asset_type
        # An entry the catalog already has keeps its place.
        for index, known in enumerate(entries):
            if known["file_name"].replace("\\", "/") == path.as_posix():
                entries[index] = entry
                return asset_id

        entries.append(entry)
        return asset_id

    # The card: its glTF source, then the model, material and texture the importer writes from it.
    atlas = card_atlas()
    write(root / MODEL_DIR / "numbered-card.gltf", card_gltf(atlas))
    image_path = MODEL_DIR / "numbered-card-image-0.png"
    write(root / image_path, atlas)
    image_id = register(image_path, "numbered-card-image-0")
    texture_path = MODEL_DIR / "numbered-card-image-0.texture"
    texture_id = register(texture_path, "numbered-card-image-0-texture")
    write(root / texture_path, dict(id=texture_id, name="numbered-card_numbered-card-image-0", texture_asset_id=image_id,
                                    sampler_state=sampler()))
    material_path = MODEL_DIR / "numbered-card.material"
    material_id = register(material_path, "numbered-card-material")
    write(root / material_path, dict(
        id=material_id, name="numbered-card_numbered-card", definition_id="lit-diffuse",
        shader_asset_id="00000000-0000-0000-0000-000000000000", is_transparent=False, queue="Opaque", cast_shadows=True,
        receive_shadows=True, blend_state="Opaque", depth_stencil_state="Default", rasterizer_state="CullCounterClockwise",
        sampler_state="PointClamp",
        properties=dict(base_color_texture=texture_id, diffuse_color=dict(r=255, g=255, b=255, a=255), alpha_cutoff=0.5,
                        ambient_color=vec(0, 0, 0), emissive_color=vec(0, 0, 0), specular_color=vec(0.5, 0.5, 0.5),
                        specular_power=0.0)))
    model_path = MODEL_DIR / "numbered-card.staticModel"
    model_id = register(model_path, "numbered-card")
    corners = [((-0.5, 0.5), (0, 0)), ((-0.5, -0.5), (0, 1)), ((0.5, -0.5), (1, 1)), ((0.5, 0.5), (1, 0))]
    write(root / model_path, dict(
        id=model_id, name="numbered-card",
        root_node=dict(name="numbered-card", mesh_index=0, position=vec(0, 0, 0), rotation=dict(x=0.0, y=0.0, z=0.0, w=1.0),
                       scale=vec(1, 1, 1), children=[]),
        meshes=[dict(name="numbered-card", slot_name="numbered-card", material_slot_index=0, primitive_type="TriangleList",
                     material_index=0, texture_asset_id=texture_id, material_asset_id=material_id,
                     vertices=[dict(position=vec(x, y, 0), normal=vec(0, 0, 1), texture_coordinate=dict(x=float(u), y=float(v)))
                               for (x, y), (u, v) in corners],
                     indices=[0, 2, 1, 0, 3, 2])]))

    # The particle atlas and its texture.
    rows_image = TEXTURE_DIR / "row-strip.png"
    write(root / rows_image, particle_atlas())
    rows_image_id = register(rows_image, "row-strip-image")
    rows_texture = TEXTURE_DIR / "row-strip.texture"
    rows_texture_id = register(rows_texture, "row-strip")
    write(root / rows_texture, dict(id=rows_texture_id, name="row-strip", texture_asset_id=rows_image_id, sampler_state=sampler()))

    # One row per particle, drawn at birth: orange discs or cyan squares, 4 cells at 8 images per second.
    particle_path = Path("Particles/MeshMotionRows.particle")
    particle_id = register(particle_path, "MeshMotionRows")
    write_document(root / particle_path, dict(
        id=particle_id, name="MeshMotionRows", type="ParticleEffectAsset", version=6, schema_version=6, seed=357,
        emitters=[dict(
            name="Two rows drawn at birth", enabled=True, duration=2.0, looping=True, start_delay=0.0, max_particles=24,
            emission=dict(rate_over_time=6.0, bursts=[]),
            shape=dict(shape_type="Sphere", size=vec(1, 1, 1), radius=1.0, angle_degrees=25.0, emit_from_shell=False),
            initial=dict(lifetime=dict(min=1.5, max=1.5), speed=dict(min=0.2, max=0.45), rotation=dict(min=0.0, max=360.0),
                         angular_velocity=dict(min=-90.0, max=90.0),
                         size=dict(min=dict(x=0.22, y=0.22), max=dict(x=0.22, y=0.22)), start_color=white_gradient()),
            simulation=dict(simulation_space="World", gravity=vec(0, -9.81, 0), gravity_scale=0.0, drag=0.0,
                            size_over_lifetime=curve(1.0), alpha_over_lifetime=curve(1.0), velocity_over_lifetime=curve(1.0),
                            color_over_lifetime=white_gradient()),
            renderer=dict(render_mode="Billboard", texture_asset_id=rows_texture_id,
                          flipbook=dict(columns=4, rows=2, frame_count=4, random_start_frame=False, frames_per_second=8.0,
                                        frame_over_lifetime=curve(0.0), animation="single_row", row_mode="random"),
                          blend_mode="Alpha", sort_mode="None", depth_test=True, depth_write=False, render_queue=3000, layer=0,
                          always_visible=False))]))

    # The effect: the card turns 90, 360 and 45 degrees per second about X, Y and Z, and shows the cells of a page of 4,
    # one per step at 15 steps per second, 8 images per page: cells 1 to 4 twice, then 5 to 8 twice.
    effect_path = Path("Effects/MeshMotion.vfx")
    effect_id = register(effect_path, "MeshMotion", "vfx")
    write_document(root / effect_path, dict(
        id=effect_id, name="MeshMotion", type="VisualEffectAsset", version=6, schema_version=6, duration_seconds=2.0,
        elements=[
            dict(type="mesh", name="Numbered card", model=model_id, double_sided=True, anchor=dict(position=vec(0, 1.2, 0)),
                 flipbook=dict(columns=4, rows=2, cells_per_page=4, frames_per_page=8, frames_per_second=15.0),
                 tracks=dict(rotation=dict(keys=[dict(t=0.0, v=vec(0, 0, 0)), dict(t=2.0, v=vec(180, 720, 90))]))),
            dict(type="particles", name="Rows of particles", particle=particle_id, anchor=dict(position=vec(0, 0.4, 0))),
        ]))

    # Three cards on the same atlas: one slides over the four cells of a row, jumps to the other row with two close keys and
    # slides again; one jumps from cell to cell at free times (1, 2, 5, 8, 3); one zooms into the cell its flipbook shows.
    cells_path = Path("Effects/MeshUvTracks.vfx")
    cells_id = register(cells_path, "MeshUvTracks", "vfx")
    one_cell = uv_track((0, (0.25, 0.5)))

    def card(name, x, **keys):
        return dict(type="mesh", name=name, model=model_id, double_sided=True, anchor=dict(position=vec(x, 1.2, 0)), **keys)

    write_document(root / cells_path, dict(
        id=cells_id, name="MeshUvTracks", type="VisualEffectAsset", version=13, schema_version=13, duration_seconds=2.0,
        elements=[
            card("Slide then jump", -1.2, tracks=dict(uv_scale=one_cell, uv_offset=uv_track(
                (0, (0, 0)), (0.9999, (0.75, 0)), (1, (0, 0.5)), (2, (0.75, 0.5))))),
            card("Jumps", 0, tracks=dict(uv_scale=one_cell, uv_offset=uv_track(
                (0, (0, 0)), (0.2, (0.25, 0)), (0.8, (0, 0.5)), (1, (0.75, 0.5)), (1.6, (0.5, 0)), step=True))),
            card("Zoom in a flipbook cell", 1.2, flipbook=dict(columns=4, rows=2, frames_per_second=2.0), tracks=dict(
                uv_scale=uv_track((0, (1, 1)), (1, (0.5, 0.5)), (2, (1, 1))),
                uv_offset=uv_track((0, (0, 0)), (1, (0.25, 0.25)), (2, (0, 0))))),
        ]))

    crlf = b"\r\n" in catalog_bytes
    text = json.dumps(catalog, indent=2) + "\n"
    catalog_path.write_bytes(text.replace("\n", "\r\n").encode("utf-8") if crlf else text.encode("utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    generate(parser.parse_args().project)


if __name__ == "__main__":
    main()
