#!/usr/bin/env python3
"""Generate the attach point sample of SkinnedAnimationSample (ADR-0380). Requires only Python's standard library.

Writes a small skinned rig whose glTF holds an empty node, tip_socket, under its arm bone; its model, entity and sound;
an effect and a cutscene that cite tip_socket by its name through the existing bone key; and binds the cutscene in
DemoWorld.world. Every identifier is derived from the path of its file, so running the script again rewrites the
same files and catalog entries.
"""

import argparse
import base64
import json
import math
from pathlib import Path
import struct
import uuid


NAMESPACE = uuid.UUID("5b0f3c7e-2a8d-4e61-9c4f-1d7a6e2b8c35")
MODEL_DIR = Path("Models/AttachPoints")
GLTF = MODEL_DIR / "attach-point-rig.gltf"
MODEL = MODEL_DIR / "AttachPointRig.model"
ENTITY = Path("Entities/AttachPointRig.entity")
WAV = Path("Audio/attach-point-bip.wav")
SOUND = Path("Audio/AttachPointBip.sound")
EFFECT = Path("Effects/AttachPointSpark.vfx")
CUTSCENE = Path("Cutscenes/AttachPoints.cutscene")
WORLD = Path("DemoWorld.world")
# Existing assets of the sample the effect reuses.
BOX_MODEL_ID = "6a220bb5-1903-4943-a7ff-297fc87f4201"
SPARKS_PARTICLE_ID = "e1dea50d-9f72-4fa8-9d3e-80602d6887a2"
# Where the rig stands in the demo world, behind the two soldiers.
RIG_POSITION = dict(x=0, y=0, z=-1.5)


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


def quaternion_z(degrees):
    half = math.radians(degrees) / 2
    return [0.0, 0.0, round(math.sin(half), 6), round(math.cos(half), 6)]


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

    def primitive(part, material):
        positions, normals, joints, weights, indices = part
        return dict(attributes=dict(POSITION=accessor(positions, "f", "VEC3", 5126, True),
                                    NORMAL=accessor(normals, "f", "VEC3", 5126),
                                    JOINTS_0=accessor(joints, "B", "VEC4", 5121),
                                    WEIGHTS_0=accessor(weights, "f", "VEC4", 5126)),
                    indices=accessor([(i,) for i in indices], "H", "SCALAR", 5123), material=material)

    # The base, skinned to "root", and the arm, skinned to "arm" whose joint is at the top of the base.
    base = primitive(box((-0.14, 0.0, -0.14), (0.14, 1.0, 0.14), 0), 0)
    arm = primitive(box((-0.09, 1.0, -0.09), (0.09, 1.8, 0.09), 1), 1)
    identity = (1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1)
    arm_inverse_bind = (1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -1, 0, 1)
    inverse_binds = accessor([identity, arm_inverse_bind], "f", "MAT4", 5126)
    # "Swing" turns the arm about Z, -35 then 35 then -35 degrees over two seconds.
    times = accessor([(0.0,), (1.0,), (2.0,)], "f", "SCALAR", 5126, True)
    turns = accessor([tuple(quaternion_z(d)) for d in (-35, 35, -35)], "f", "VEC4", 5126)
    return dict(
        asset=dict(version="2.0", generator="CasaEngine attach point sample"),
        scene=0,
        # One top-level node: the reader then adds no root of its own, and the lists show only the nodes of this file.
        scenes=[dict(nodes=[0])],
        nodes=[
            dict(name="root", children=[1, 3]),
            dict(name="arm", translation=[0.0, 1.0, 0.0], children=[2]),
            # The attach point: an empty node under the arm, with a visible offset and turn (ADR-0380 D1).
            dict(name="tip_socket", translation=[0.25, 0.8, 0.0], rotation=quaternion_z(-45)),
            dict(name="body", mesh=0, skin=0),
        ],
        skins=[dict(joints=[0, 1], inverseBindMatrices=inverse_binds)],
        meshes=[dict(name="rig", primitives=[base, arm])],
        materials=[
            dict(name="base", pbrMetallicRoughness=dict(baseColorFactor=[0.42, 0.45, 0.52, 1], metallicFactor=0, roughnessFactor=0.8)),
            dict(name="arm", pbrMetallicRoughness=dict(baseColorFactor=[0.93, 0.52, 0.16, 1], metallicFactor=0, roughnessFactor=0.6)),
        ],
        animations=[dict(name="Swing", channels=[dict(sampler=0, target=dict(node=1, path="rotation"))],
                         samplers=[dict(input=times, output=turns, interpolation="LINEAR")])],
        accessors=accessors,
        bufferViews=views,
        buffers=[dict(byteLength=len(data), uri="data:application/octet-stream;base64," + base64.b64encode(data).decode())],
    )


def bip_wav():
    """A short decaying 880 Hz tone, 16-bit mono PCM at 22050 Hz."""
    rate, seconds = 22050, 0.6
    samples = []
    for i in range(int(rate * seconds)):
        t = i / rate
        envelope = min(1.0, t / 0.01) * math.exp(-t * 6)
        samples.append(round(32767 * 0.5 * envelope * math.sin(math.tau * 880 * t)))
    pcm = struct.pack("<" + "h" * len(samples), *samples)
    header = struct.pack("<4sI4s4sIHHIIHH4sI", b"RIFF", 36 + len(pcm), b"WAVE", b"fmt ", 16, 1, 1, rate, rate * 2, 2, 16,
                         b"data", len(pcm))
    return header + pcm


def generate(root):
    catalog_path = root / "AssetInfos.json"
    catalog = read(catalog_path)
    entries = catalog["asset_infos"]

    def register(path, name=None):
        path = Path(path)
        asset_id = stable_id(path)
        entries[:] = [entry for entry in entries if entry["file_name"].replace("\\", "/") != path.as_posix()]
        entries.append(dict(id=asset_id, name=name or path.stem, file_name=str(path).replace("/", "\\"),
                            asset_type=path.suffix[1:].lower()))
        return asset_id

    gltf_id = register(GLTF, GLTF.name)
    write(root / GLTF, rig_gltf())
    # No separate skeleton: the clips of the glTF are the clips of the model.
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

    wav_id = register(WAV)
    write(root / WAV, bip_wav())
    sound_id = register(SOUND)
    write(root / SOUND, dict(id=sound_id, name=SOUND.stem, audio_file_asset_id=wav_id, volume=0.6, pitch=0.0,
                             is_looped=False, bus_name="Sfx", is_streaming=False, spatial_mode="Spatial3D",
                             reference_distance=1.5))

    socket = dict(target="$target", bone="tip_socket", inherit_bone_rotation=True)
    effect_id = register(EFFECT)
    write(root / EFFECT, dict(
        id=effect_id, name=EFFECT.stem, type="VisualEffectAsset", version=2, schema_version=2, duration_seconds=2,
        elements=[
            dict(type="mesh", name="Socket marker", model=BOX_MODEL_ID, anchor=socket,
                 tracks=dict(scale=dict(keys=[dict(t=0, v=0), dict(t=0.3, v=0.12)]))),
            dict(type="particles", name="Socket sparks", particle=SPARKS_PARTICLE_ID, anchor=socket),
        ]))

    cutscene_id = register(CUTSCENE)
    write(root / CUTSCENE, dict(
        id=cutscene_id, name=CUTSCENE.stem, type="CutsceneAsset", version=1, schema_version=1, roles=["target"],
        root_action=dict(type="Sequence", actions=[
            dict(type="CameraShot", entity="Camera", wait=False,
                 eye=dict(position=dict(x=1.6, y=2.0, z=2.4)),
                 focus=dict(target="$target", bone="tip_socket")),
            dict(type="Parallel", actions=[
                dict(type="PlayClip", entity="$target", clip="Swing", loop=True, wait="none"),
                dict(type="PlayEffect", effect=effect_id, entity="$target", bone="tip_socket"),
                dict(type="PlaySound", sound_asset_id=sound_id, entity="$target", bone="tip_socket", follow=True),
            ]),
            dict(type="Wait", seconds=1),
        ])))

    # The demo world gets the rig and a second binding (ADR-0313); the rest of the world is kept as it is.
    world = read(root / WORLD)
    references = world["entity_references"]
    names = {"AttachPointRig", "AttachPointBindings"}
    references[:] = [reference for reference in references if reference.get("entity", {}).get("name") not in names]

    def flow_graph():
        return dict(type="sequence", id=1, name="sequence", description=None, nodes=[])

    references.append(dict(asset_id="00000000-0000-0000-0000-000000000000", entity=dict(
        id=stable_id("world/rig"), name="AttachPointRig",
        root_component=dict(id=stable_id("world/rig-mesh"), name="Mesh", type="SkinnedMeshComponent",
                            coordinates=dict(position=RIG_POSITION, scale=dict(x=1, y=1, z=1),
                                             rotation=dict(x=0, y=0, z=0, w=1)),
                            children_component=[], skinned_mesh_id=model_id),
        components=[], script_class_name=None, flow_graph=flow_graph())))
    references.append(dict(asset_id="00000000-0000-0000-0000-000000000000", entity=dict(
        id=stable_id("world/bindings"), name="AttachPointBindings", root_component=None,
        components=[dict(id=stable_id("world/binding"), name="Cutscene Binding", type="CutsceneBindingComponent",
                         cutscene_asset_id=cutscene_id, roles=dict(target="AttachPointRig"), parameters={})],
        script_class_name=None, flow_graph=flow_graph())))
    write(root / WORLD, world)
    write(catalog_path, catalog)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project", type=Path, help="The SkinnedAnimationSample folder.")
    generate(parser.parse_args().project)


if __name__ == "__main__":
    main()
