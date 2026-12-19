#!/usr/bin/env python3
"""Generate the original particle events sample. Requires only Python's standard library."""

import argparse
import base64
import json
import math
from pathlib import Path
import struct
import uuid
import zlib


MODEL_DIR = Path("Models/ParticleEvents")
TEXTURE_DIR = Path("Textures/ParticleEvents")
NAMESPACE = uuid.UUID("88dda56a-59c4-4d21-83ae-1899c9b153ee")


def stable_id(path):
    return str(uuid.uuid5(NAMESPACE, Path(path).as_posix()))


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, bytes):
        path.write_bytes(data)
    else:
        path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def png(size, pixel):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    raw = b"".join(b"\0" + bytes(c for x in range(size) for c in pixel(x, y)) for y in range(size))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def particle_mask(name):
    def pixel(x, y):
        x, y = abs((x + 0.5) / 32 - 1), abs((y + 0.5) / 32 - 1)
        if name == "spark":
            intensity = max(0, 1 - max(x, y) - 5 * min(x, y)) ** 1.5
            return (255, 243, 145, round(255 * intensity))
        intensity = max(0, 1 - math.hypot(x, y)) ** 2
        return (205, 179, 146, round(210 * intensity))

    return png(64, pixel)


def gltf(name, positions, indices, *, colors=None, uv=None, image=None):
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

    attributes = {"POSITION": accessor(positions, "f", "VEC3", 5126, True)}
    if colors:
        attributes["COLOR_0"] = accessor(colors, "f", "VEC4", 5126)
    if uv:
        attributes["NORMAL"] = accessor([(0, 1, 0)] * len(positions), "f", "VEC3", 5126)
        attributes["TEXCOORD_0"] = accessor(uv, "f", "VEC2", 5126)
    primitive = dict(attributes=attributes, indices=accessor([(i,) for i in indices], "H", "SCALAR", 5123), material=0)
    asset = dict(asset=dict(version="2.0", generator="CasaEngine particle events sample"),
                 scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name=name, mesh=0)],
                 meshes=[dict(primitives=[primitive])], accessors=accessors, bufferViews=views,
                 buffers=[dict(byteLength=len(data), uri="data:application/octet-stream;base64," + base64.b64encode(data).decode())],
                 materials=[dict(name=name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=1))])
    if image:
        asset["images"] = [dict(uri="data:image/png;base64," + base64.b64encode(image).decode())]
        asset["textures"] = [dict(source=0)]
        asset["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"] = dict(index=0)
    return asset


def vector(x, y, z):
    return dict(x=x, y=y, z=z)


def sources(root):
    ring = [(math.cos(i * math.tau / 6) * 0.26, math.sin(i * math.tau / 6) * 0.26) for i in range(6)]
    positions = [(x, y, z) for z in (-0.5, 0.5) for x, y in ring]
    indices = []
    for i in range(6):
        j = (i + 1) % 6
        indices.extend((i, j, j + 6, i, j + 6, i + 6))
    for i in range(1, 5):
        indices.extend((0, i + 1, i, 6, 6 + i, 7 + i))
    colors = [(0.92, 0.37 + i * 0.04, 0.04, 1) for i in range(6)] + [(1, 0.83, 0.20, 1)] * 6
    write(root / MODEL_DIR / "casing.gltf", gltf("casing", positions, indices, colors=colors))

    def strip_pixel(x, y):
        width = 3 + x // 3
        in_arrow = abs(y - 15.5) <= width and (x < 24 or abs(y - 15.5) < 32 - x)
        return (30, 230 if x < 20 else 120, 255, 245 if in_arrow else 0)

    write(root / MODEL_DIR / "direction-strip.gltf",
          gltf("direction-strip", [(-0.75, 0, -0.13), (-0.75, 0, 0.13), (0.75, 0, 0.24), (0.75, 0, -0.24)],
               [0, 1, 2, 0, 2, 3], uv=[(0, 0), (0, 1), (1, 1), (1, 0)], image=png(32, strip_pixel)))
    for name in ("spark", "dust"):
        write(root / TEXTURE_DIR / f"{name}.png", particle_mask(name))


def finalize(root):
    catalog_path = root / "AssetInfos.json"
    catalog = read(catalog_path)
    entries = catalog["asset_infos"]

    def register(path, name=None):
        path = Path(path)
        asset_id = stable_id(path)
        entries[:] = [entry for entry in entries if entry["file_name"].replace("\\", "/") != path.as_posix()]
        entries.append(dict(id=asset_id, name=name or path.stem, file_name=str(path).replace("/", "\\")))
        return asset_id

    imported = sorted(path for path in (root / MODEL_DIR).iterdir()
                      if path.suffix in (".staticModel", ".material", ".texture"))
    if not all(root / MODEL_DIR / f"{name}.staticModel" in imported for name in ("casing", "direction-strip")):
        raise FileNotFoundError("Import both generated glTF files next to their sources before running --finalize.")
    image = MODEL_DIR / "direction-strip-image-0.png"
    image_id = register(image)
    imported_ids = {}
    nodes = {}
    for path in imported:
        local = path.relative_to(root)
        nodes[local] = read(path)
        name = None if local.suffix == ".staticModel" else f"{local.stem}-{local.suffix[1:]}"
        imported_ids[nodes[local]["id"]] = register(local, name)
    imported_ids[nodes[image.with_suffix(".texture")]["texture_asset_id"]] = image_id
    for path, node in nodes.items():
        # The importer uses fresh IDs. Replace references together, including nested mesh and material values.
        def rekey(value):
            if isinstance(value, dict):
                return {k: rekey(v) for k, v in value.items()}
            if isinstance(value, list):
                return [rekey(v) for v in value]
            return imported_ids.get(value, value) if isinstance(value, str) else value

        write(root / path, rekey(node))

    def texture(name):
        path = TEXTURE_DIR / f"{name}.texture"
        asset_id = register(path)
        write(root / path.with_suffix(".png"), particle_mask(name))
        sampler = read(root / "Textures/soft_particle.texture")["sampler_state"]
        image_id = register(path.with_suffix(".png"), f"{name}-image")
        write(root / path, dict(id=asset_id, name=name, texture_asset_id=image_id, sampler_state=sampler))
        return asset_id

    def document(path, name, kind, version, **content):
        asset_id = register(path)
        write(root / path, dict(id=asset_id, name=name, type=kind, version=version, schema_version=version, **content))
        return asset_id

    def emitter(name, size, lifetime, count, renderer, **extras):
        return dict(name=name, duration=0.1, looping=False, max_particles=max(count, 1),
                    emission=dict(rate_over_time=0, bursts=[dict(time=0, count_min=count, count_max=count)] if count else []),
                    shape=dict(shape_type="Point"),
                    initial=dict(lifetime=dict(min=lifetime, max=lifetime), speed=dict(min=0, max=0),
                                 size=dict(min=dict(x=size, y=size), max=dict(x=size, y=size))),
                    simulation=dict(simulation_space="World"), renderer=renderer, **extras)

    def particles(name, version, *emitters):
        return document(Path("Particles") / f"{name}.particle", name, "ParticleEffectAsset", version,
                        seed=344, emitters=emitters)

    def mesh(name):
        return dict(render_mode="Mesh", model_asset_id=stable_id(MODEL_DIR / f"{name}.staticModel"), depth_write=False)

    def billboard(texture_id, blend):
        return dict(texture_asset_id=texture_id, blend_mode=blend)

    spark_texture, dust_texture = texture("spark"), texture("dust")
    spark = emitter("Event sparks", 0.29, 0.42, 0, billboard(spark_texture, "Additive"),
                    emitter_id=stable_id("emitter/spark"))
    spark["max_particles"] = 48
    spark["shape"] = dict(shape_type="Sphere")
    spark["initial"]["speed"] = dict(min=0.25, max=0.85)
    casing = emitter("Casing", 0.34, 3, 1, mesh("casing"), emitter_id=stable_id("emitter/casing"),
                     collision=dict(ground_height=0.02, restitution=0.65, tangential_retention=0.8, contact_limit=2),
                     subemitters=[dict(event=kind, target_emitter_id=spark["emitter_id"], count=8)
                                  for kind in ("Birth", "Contact")])
    casing["simulation"].update(gravity=vector(0, -9.8, 0), gravity_scale=1)
    casing["initial"]["velocity_add"] = dict(min=vector(0.65, 0.45, 0.25), max=vector(0.65, 0.45, 0.25))
    casing["initial"]["mesh_yaw_degrees"] = dict(origin=0, step=30, count=12)
    casing_id = particles("CasingContacts", 3, casing, spark)
    dust = emitter("Projected dust", 0.85, 0.55, 1, billboard(dust_texture, "Alpha"))
    dust["simulation"]["color_over_lifetime"] = dict(alpha_keys=[dict(time=0, alpha=0.85), dict(time=1, alpha=0)])
    dust_id = particles("ProjectedDust", 2, dust)
    billboard_id = particles("LegacyStar", 2, emitter("Legacy billboard", 0.4, 2.5, 1, billboard(spark_texture, "Additive")))
    elements = []

    def element(name, asset, anchor, start=0):
        elements.append(dict(type="particles", name=name, particle=asset, anchor=anchor, start_seconds=start))

    hand = dict(target="$actor", child_path="Rig/Soldier", bone="mixamorig:LeftHand")
    element("Casing and event sparks", casing_id, dict(hand, inherit_bone_rotation=True), 0.4)
    for index, start in enumerate((0.4, 0.8, 1.2), start=1):
        element(f"Dust take {index}", dust_id, dict(hand, ground_height=0.02), start)
    for index, yaw in enumerate((-25, 55)):
        strip = emitter("Fixed-seed horizontal strip", 1.2, 2.5, 1, dict(mesh("direction-strip"), blend_mode="Additive"))
        strip["initial"]["mesh_yaw_degrees"] = dict(origin=yaw, step=5, count=3)
        element(f"Strip {index + 1}", particles(f"DirectionStrip{index + 1}", 3, strip),
                dict(position=vector(-1.6 + index * 3.2, 0.045, 1.05)))
    element("Legacy billboard", billboard_id, dict(position=vector(1.7, 0.8, 0)))
    document("Effects/ParticleContacts.vfx", "ParticleContacts", "VisualEffectAsset", 2, duration_seconds=2.5, elements=elements)
    write(catalog_path, catalog)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("--finalize", action="store_true", help="Register the imported models and generate the effect documents.")
    options = parser.parse_args()
    if options.finalize:
        finalize(options.project)
    else:
        sources(options.project)


if __name__ == "__main__":
    main()
