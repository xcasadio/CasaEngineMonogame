#!/usr/bin/env python3
"""Generate the skin walk sample of SkinnedAnimationSample (ADR-0395). Requires only Python's standard library.

Writes a small skinned rig: a column of three bones and, beside it, a prop whose joint is in the skin because the prop is
skinned rigidly to it, and whose node declares extras.attach_point; its model and its entity; and an effect whose bone walk
takes the skeleton bones of the skin, so never the joint of the prop. Every identifier is derived from the path of its file,
so running the script again rewrites the same files and catalog entries.
"""

import argparse
import base64
import json
from pathlib import Path
import struct
import uuid


NAMESPACE = uuid.UUID("c1a7e0d4-63b5-4f0e-8a52-90d3f7b41e6c")
MODEL_DIR = Path("Models/SkinWalk")
GLTF = MODEL_DIR / "skin-walk-rig.gltf"
MODEL = MODEL_DIR / "SkinWalkRig.model"
ENTITY = Path("Entities/SkinWalkRig.entity")
EFFECT = Path("Effects/SkinWalkSparks.vfx")
# Existing asset of the sample the effect reuses.
SPARKS_PARTICLE_ID = "e1dea50d-9f72-4fa8-9d3e-80602d6887a2"
SEGMENT = 0.6
PROP_X = 0.8


def stable_id(key):
    return str(uuid.uuid5(NAMESPACE, Path(key).as_posix()))


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, bytes):
        path.write_bytes(data)
    else:
        path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def box(low, high, joint):
    """24 vertices, one normal per face, and 36 indices of an axis-aligned box skinned to one joint."""
    (x0, y0, z0), (x1, y1, z1) = low, high
    faces = [
        ((1, 0, 0), [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]),
        ((-1, 0, 0), [(x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (x0, y0, z0)]),
        ((0, 1, 0), [(x0, y1, z0), (x0, y1, z1), (x1, y1, z1), (x1, y1, z0)]),
        ((0, -1, 0), [(x0, y0, z1), (x0, y0, z0), (x1, y0, z0), (x1, y0, z1)]),
        ((0, 0, 1), [(x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (x0, y0, z1)]),
        ((0, 0, -1), [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)]),
    ]
    positions, normals, indices = [], [], []
    for normal, corners in faces:
        base = len(positions)
        positions.extend(corners)
        normals.extend([normal] * 4)
        # Counter-clockwise seen from outside, the front face of glTF.
        indices.extend((base, base + 1, base + 2, base, base + 2, base + 3))
    return positions, normals, [(joint, 0, 0, 0)] * 24, [(1.0, 0.0, 0.0, 0.0)] * 24, indices


def rig_gltf():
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

    def primitive(part, color):
        positions, normals, joints, weights, indices = part
        return dict(attributes=dict(POSITION=accessor(positions, "f", "VEC3", 5126, True),
                                    NORMAL=accessor(normals, "f", "VEC3", 5126),
                                    # The engine draws the vertex colour, not the factors of the material.
                                    COLOR_0=accessor([color] * len(positions), "f", "VEC3", 5126),
                                    JOINTS_0=accessor(joints, "B", "VEC4", 5121),
                                    WEIGHTS_0=accessor(weights, "f", "VEC4", 5126)),
                    indices=accessor([(i,) for i in indices], "H", "SCALAR", 5123), material=0)

    def translation(x, y, z):
        return (1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1)

    # One blue box per bone, each a little narrower and lighter than the one below and thin enough to see the sparks, then the orange prop beside the column.
    blues = ((0.07, 0.11, 0.18), (0.14, 0.21, 0.35), (0.30, 0.41, 0.60))
    column = [primitive(box((-w, i * SEGMENT, -w), (w, (i + 1) * SEGMENT, w), i), blues[i]) for i, w in enumerate((0.07, 0.05, 0.03))]
    prop = primitive(box((PROP_X - 0.03, 0.0, -0.03), (PROP_X + 0.03, 1.2, 0.03), 3), (0.85, 0.23, 0.02))
    inverse_binds = accessor([translation(0, -i * SEGMENT, 0) for i in range(3)] + [translation(-PROP_X, 0, 0)], "f", "MAT4", 5126)

    return dict(
        asset=dict(version="2.0", generator="CasaEngine skin walk sample"),
        scene=0,
        # One top-level node: the reader then adds no root of its own, and the lists show only the nodes of this file.
        scenes=[dict(nodes=[0])],
        nodes=[
            dict(name="rig", children=[1, 4, 5]),
            dict(name="lower", children=[2]),
            dict(name="middle", translation=[0.0, SEGMENT, 0.0], children=[3]),
            dict(name="upper", translation=[0.0, SEGMENT, 0.0]),
            # In the skin, because the box of the prop is skinned to it, and declared an attach point (ADR-0395).
            dict(name="prop", translation=[PROP_X, 0.0, 0.0], extras=dict(attach_point=True)),
            dict(name="body", mesh=0, skin=0),
        ],
        skins=[dict(joints=[1, 2, 3, 4], inverseBindMatrices=inverse_binds)],
        meshes=[dict(name="rig", primitives=[*column, prop])],
        materials=[dict(name="matte", pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=0.8))],
        accessors=accessors,
        bufferViews=views,
        buffers=[dict(byteLength=len(data), uri="data:application/octet-stream;base64," + base64.b64encode(data).decode())],
    )


def generate(root):
    catalog_path = root / "AssetInfos.json"
    catalog = read(catalog_path)
    entries = catalog["asset_infos"]

    def register(path, name=None):
        path = Path(path)
        asset_id = stable_id(path)
        entries[:] = [entry for entry in entries if entry["file_name"].replace("\\", "/") != path.as_posix()]
        entries.append(dict(id=asset_id, name=name or path.stem, file_name=path.as_posix().replace("/", "\\"),
                            asset_type=path.suffix[1:].lower()))
        return asset_id

    gltf_id = register(GLTF, GLTF.name)
    write(root / GLTF, rig_gltf())
    # No separate skeleton: the joints and their declaration are those of the glTF.
    model_id = register(MODEL)
    write(root / MODEL, dict(id=model_id, name=MODEL.stem, geometry_asset_id=gltf_id))

    entity_id = register(ENTITY)
    write(root / ENTITY, dict(
        id=entity_id, name=ENTITY.stem,
        root_component=dict(id=stable_id("component/rig-mesh"), name="Mesh", type="SkinnedMeshComponent",
                            local_transform=dict(position=dict(x=0, y=0, z=0), scale=dict(x=1, y=1, z=1),
                                                 rotation=dict(x=0, y=0, z=0, w=1)),
                            children_component=[], skinned_mesh_id=model_id),
        components=[], script_class_name=None, children=[]))

    def spark(number, start):
        element = dict(type="particles", name=f"Spark {number}")
        if start > 0:
            element["start_seconds"] = start
        element.update(particle=SPARKS_PARTICLE_ID, anchor=dict(target="$actor", bone_walk="sparks"))
        return element

    # The bytes the serializer of the engine writes: its keys and numbers in its order (version 7, ADR-0385), no final newline.
    effect_id = register(EFFECT)
    write(root / EFFECT, json.dumps(dict(
        id=effect_id, name=EFFECT.stem, type="VisualEffectAsset", version=7, schema_version=7, duration_seconds=2.0,
        bone_walks=dict(sparks=dict(target="$actor", law="uniform")),
        elements=[spark(1, 0.0), spark(2, 0.4), spark(3, 0.8)]), indent=2).encode("utf-8"))
    write(catalog_path, catalog)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project", type=Path, help="The SkinnedAnimationSample folder.")
    generate(parser.parse_args().project)


if __name__ == "__main__":
    main()
