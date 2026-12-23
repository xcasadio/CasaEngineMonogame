#!/usr/bin/env python3
"""Generate the anchor axes and HDR colour sample of SkinnedAnimationSample (ADR-0362, ADR-0363). Standard library only.

Writes the particle effect AnchorAxesHdrSparks.particle, a slow additive spray whose colour keys carry an intensity of 2, and
the effect AnchorAxesHdr.vfx on $actor:
- two bars on the left hand, half a metre behind it: one in the axes of the root (axes: root), one in the axes of the hand;
- a box that grows from 0 to 2 about a pivot raised from 0 to 1 m by a position track, its bottom face on the ground;
- three sprays side by side whose particles colour track is 0.5, 1 and 2, so their intensity is 1, 2 and 4;
- two additive boxes, of colour (1, 0.6, 0.25) and twice it.
The bars and the boxes reuse the box of the sample (Entities/Box.staticModel), the sprays its soft particle texture: no new
model or image. Every identifier is derived from the path of its file, so running the script again rewrites the same files
and catalog entries. The documents are written in the layout of the engine serializer, so they are read and written back
unchanged.
"""

import argparse
import json
from pathlib import Path
import uuid


NAMESPACE = uuid.UUID("0b3f6e0c-3b1f-4d0a-9c36-2a3b5e7d8f63")
BOX_MODEL = "6a220bb5-1903-4943-a7ff-297fc87f4201"
SOFT_PARTICLE_TEXTURE = "2af8c1e7-8d4e-4a87-b146-8b84d888fff2"
HAND = "mixamorig:LeftHand"


def stable_id(path):
    return str(uuid.uuid5(NAMESPACE, Path(path).as_posix()))


def write_document(path, data):
    """A .vfx or .particle document, in the layout the engine serializer writes: indented by two spaces, no final newline."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2), encoding="utf-8", newline="\n")


def vec(*values):
    return dict(zip("xyz", (float(value) for value in values)))


def curve(start, end):
    return dict(keys=[dict(time=0.0, value=float(start)), dict(time=1.0, value=float(end))])


def color(r, g, b, a=255):
    return dict(r=r, g=g, b=b, a=a)


def key(t, v):
    return dict(t=float(t), v=v)


def constant(value):
    return dict(keys=[key(0.0, value)])


def particle_document(particle_id):
    # A dim warm colour, so that intensities 1, 2 and 4 stay apart on an 8-bit target before the channel reaches 1.
    warm = color(96, 64, 24)
    return dict(
        id=particle_id, name="AnchorAxesHdrSparks", type="ParticleEffectAsset", version=7, schema_version=7, seed=363,
        emitters=[dict(
            name="Slow warm spray", enabled=True, duration=2.0, looping=True, start_delay=0.0, max_particles=32,
            emission=dict(rate_over_time=12.0, bursts=[]),
            shape=dict(shape_type="Sphere", size=vec(1, 1, 1), radius=0.08, angle_degrees=25.0, emit_from_shell=False),
            initial=dict(lifetime=dict(min=1.2, max=1.2), speed=dict(min=0.15, max=0.15), rotation=dict(min=0.0, max=0.0),
                         angular_velocity=dict(min=0.0, max=0.0),
                         size=dict(min=dict(x=0.18, y=0.18), max=dict(x=0.18, y=0.18)),
                         start_color=dict(color_keys=[dict(time=0.0, color=color(255, 255, 255)),
                                                      dict(time=1.0, color=color(255, 255, 255))], alpha_keys=[])),
            simulation=dict(simulation_space="World", gravity=vec(0, -9.81, 0), gravity_scale=0.0, drag=0.0,
                            size_over_lifetime=curve(1.0, 1.0), alpha_over_lifetime=curve(1.0, 1.0),
                            velocity_over_lifetime=curve(1.0, 1.0),
                            color_over_lifetime=dict(color_keys=[dict(time=0.0, color=warm, intensity=2.0),
                                                                 dict(time=1.0, color=warm, intensity=2.0)], alpha_keys=[])),
            renderer=dict(render_mode="Billboard", texture_asset_id=SOFT_PARTICLE_TEXTURE,
                          flipbook=dict(columns=1, rows=1, frame_count=1, random_start_frame=False, frames_per_second=0.0,
                                        frame_over_lifetime=curve(0.0, 0.0)),
                          blend_mode="Additive", sort_mode="None", depth_test=True, depth_write=False, render_queue=3000,
                          layer=0, always_visible=False))])


def effect_document(effect_id, particle_id):
    hand_bar_scale = constant(vec(0.04, 0.04, 0.5))
    elements = [
        # (a) Half a metre behind the hand: in the axes of the root, the bar points along the root whatever the hand does;
        # in the axes of the hand, it turns with the hand.
        dict(type="mesh", name="Bar in root axes", model=BOX_MODEL,
             anchor=dict(target="$actor", bone=HAND, inherit_bone_rotation=True, axes="root", offset_in_bone_space=True,
                         offset=vec(0, 0, -0.5)),
             tracks=dict(scale=hand_bar_scale, tint_color=constant([1.0, 0.65, 0.08]), tint_amount=constant(1.0))),
        dict(type="mesh", name="Bar in hand axes", model=BOX_MODEL,
             anchor=dict(target="$actor", bone=HAND, inherit_bone_rotation=True, offset_in_bone_space=True,
                         offset=vec(0, 0, -0.5)),
             tracks=dict(scale=hand_bar_scale, tint_color=constant([0.1, 0.75, 1.0]), tint_amount=constant(1.0))),
        # (b) The box of 1 m grows from 0 to 2 about its centre, which the position track raises from 0 to 1 m above the anchor:
        # half the size each time, so its bottom face stays on the ground.
        dict(type="mesh", name="Box about a raised pivot", model=BOX_MODEL,
             anchor=dict(target="$actor", offset=vec(-2.0, 0, 0)),
             tracks=dict(scale=dict(keys=[key(0.0, 0.0), key(2.0, 2.0)]),
                         position=dict(keys=[key(0.0, vec(0, 0, 0)), key(2.0, vec(0, 1, 0))]))),
    ]
    # (c) Three sprays side by side: the colour of the element times the intensity 2 of the particle effect.
    for index, factor in enumerate((0.5, 1.0, 2.0)):
        elements.append(dict(type="particles", name=f"Spray of intensity {factor * 2:g}", particle=particle_id,
                             anchor=dict(target="$actor", offset=vec(1.0 + 0.5 * index, 1.2, 0)),
                             tracks=dict(color=constant([factor, factor, factor]))))
    # Two additive boxes: the colour (1, 0.6, 0.25), then twice it, (2, 1.2, 0.5), which gives twice the light.
    for index, value in enumerate((1.0, 2.0)):
        elements.append(dict(type="mesh", name=f"Additive box of colour {value:g}", model=BOX_MODEL, blend="additive",
                             anchor=dict(target="$actor", offset=vec(1.0 + 0.75 * index, 0.4, 0)),
                             tracks=dict(scale=constant(0.3), color=constant([value, value * 0.6, value * 0.25]))))
    return dict(id=effect_id, name="AnchorAxesHdr", type="VisualEffectAsset", version=10, schema_version=10,
                duration_seconds=2.0, elements=elements)


def generate(root):
    catalog_path = root / "AssetInfos.json"
    catalog_bytes = catalog_path.read_bytes()
    catalog = json.loads(catalog_bytes.decode("utf-8-sig"))
    entries = catalog["asset_infos"]

    def register(path, name, asset_type):
        path = Path(path)
        asset_id = stable_id(path)
        entries[:] = [entry for entry in entries if entry["file_name"].replace("\\", "/") != path.as_posix()]
        entries.append(dict(id=asset_id, name=name, file_name=str(path).replace("/", "\\"), asset_type=asset_type))
        return asset_id

    particle_path = Path("Particles/AnchorAxesHdrSparks.particle")
    particle_id = register(particle_path, "AnchorAxesHdrSparks", "particle")
    write_document(root / particle_path, particle_document(particle_id))

    effect_path = Path("Effects/AnchorAxesHdr.vfx")
    effect_id = register(effect_path, "AnchorAxesHdr", "vfx")
    write_document(root / effect_path, effect_document(effect_id, particle_id))

    crlf = b"\r\n" in catalog_bytes
    text = json.dumps(catalog, indent=2) + "\n"
    catalog_path.write_bytes(text.replace("\n", "\r\n").encode("utf-8") if crlf else text.encode("utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    generate(parser.parse_args().project)


if __name__ == "__main__":
    main()
