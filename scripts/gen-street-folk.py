#!/usr/bin/env python3
"""Makes the people of the Roman city: Models/Spectators/StreetFolk.bytes and T_StreetFolk_BaseColor.png.

    python3 scripts/gen-street-folk.py        needs Blender as a module (pip install bpy), numpy and Pillow

Takes the project's own character models, gives the soldier's tunic a citizen's head, thins them out to
three levels of detail and records them walking, carrying, talking, selling and so on. All movement is made
here, from bone directions. RomanStreetFolk reads the file (little endian):

    "FOLK" int version, int clips; for each clip
      byte look, byte act, byte level, byte frames; float seconds; ushort points, places, corners of skin, corners of cloth
      points x (ushort place, ushort u, ushort v)   the picture in 1/65535; several points can share a place
      corners x ushort                              Unity's winding, skin first, then what can be dyed
      frames x places x (short x, y, z, sbyte normal x, y, z)      in 1/12000 m and 1/127

A figure stands on the origin and looks along +Z; what it carries is part of its mesh.
"""
import math
import pathlib
import struct

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

ROOT = pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project"
CHARACTERS, OUT = ROOT / "Models/Characters", ROOT / "Models/Spectators"
LEVELS = (2800, 760, 400)
ATLAS = 2048
TUNIC, STATESMAN, WOMAN, LEGIONARY = "Soldiers/RomanSoldierA", "Soldiers/RomanStatesman", "Villagers/VillagerWoman", "Soldiers/RomanInfantry"
# Where each picture goes in the atlas: left, bottom, size.
TILES = {TUNIC: (0, 0, 1024), STATESMAN: (1024, 0, 1024), WOMAN: (0, 1024, 1024), LEGIONARY: (1024, 1024, 768), "body": (1024, 1792, 256), "mane": (1280, 1792, 256)}
HORSE = ROOT / "Models/Mounts/Horse"
HORSE_LEVELS = (1450, 700, 400)
PALETTE = {"wood": ((120, 88, 58), 0), "clay": ((176, 104, 68), 1), "sack": ((168, 146, 110), 2), "iron": ((120, 120, 122), 3), "leather": ((96, 52, 38), 4)}
LOOKS = ("man", "statesman", "woman", "guard", "fighter", "horse")
ACTS = ("idle", "talk", "sit", "sell", "walk", "carry", "strike", "guard")
CLIPS = {
    "man": {"idle": (20, 4.2), "talk": (32, 3.6), "sit": (24, 4.4), "sell": (32, 3.8), "walk": (16, 1.08), "carry": (16, 1.12)},
    "statesman": {"idle": (20, 4.6), "talk": (32, 4.0), "sit": (24, 4.8), "walk": (16, 1.16)},
    "woman": {"idle": (20, 4.0), "talk": (32, 3.4), "sell": (32, 3.6), "walk": (16, 1.04), "carry": (16, 1.10)},
    "guard": {"guard": (20, 5.0), "walk": (16, 1.12)},
    "fighter": {"idle": (20, 3.8), "sit": (24, 4.0), "strike": (24, 1.7)},
    "horse": {"walk": (18, 1.25)},
}
HEIGHT = {"man": 1.73, "statesman": 1.76, "woman": 1.63, "guard": 1.80, "fighter": 1.78}


# ---------------------------------------------------------------------------------------------- the pictures


def linear_tile(folder):
    name = folder.split("/")[-1]
    return np.asarray(Image.open(CHARACTERS / folder / f"{name}_BaseColor.png").convert("RGB"), np.float32) / 255


def blurred(a, mask, radius):
    """A mean over a box, of the marked points only."""
    def box(x):
        for axis in (0, 1):
            pad = np.concatenate([np.take(x, [0] * radius, axis), x, np.take(x, [-1] * (radius + 1), axis)], axis)
            total = np.cumsum(pad, axis)
            n = x.shape[axis]
            x = (np.take(total, np.arange(n) + 2 * radius, axis) - np.take(total, np.arange(n), axis)) / (2 * radius)
        return x
    return box(a * mask) / np.maximum(box(mask.astype(np.float32)), 1e-3)


def undyed(picture, cloth):
    """Cloth without its colour, folds and wear kept: a dye multiplies it."""
    grey = picture.mean(2)
    level = blurred(grey, cloth, max(8, len(grey) // 24))
    fold = np.clip(grey / np.maximum(level, 0.02), 0.35, 1.45)
    plain = np.clip(0.70 * fold ** 0.8, 0, 1)[..., None] * np.array([1.0, 0.985, 0.955])
    return np.where(cloth[..., None], plain, picture)


# ---------------------------------------------------------------------------------------------- the models


def load(folder):
    before = set(bpy.data.objects)
    name = folder.split("/")[-1]
    bpy.ops.import_scene.fbx(filepath=str(CHARACTERS / folder / f"{name}.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    rig, body = next(o for o in new if o.type == "ARMATURE"), next(o for o in new if o.type == "MESH")
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    rig.animation_data_clear()
    bpy.context.view_layer.update()
    return rig, body


def strongest(body):
    names = {g.index: g.name for g in body.vertex_groups}
    return [names[max(v.groups, key=lambda g: g.weight).group] if len(v.groups) else "" for v in body.data.vertices]


def without(body, faces):
    """Drops these faces from the mesh."""
    b = bmesh.new()
    b.from_mesh(body.data)
    b.faces.ensure_lookup_table()
    bmesh.ops.delete(b, geom=[b.faces[i] for i in faces], context="FACES")
    b.to_mesh(body.data)
    b.free()


def face_colours(body, picture):
    uv = body.data.uv_layers.active.data
    n = picture.shape[0]
    out = []
    for p in body.data.polygons:
        at = np.mean([uv[l].uv[:] for l in p.loop_indices], axis=0)
        out.append(picture[int((1 - at[1] % 1) * (n - 1)), int(at[0] % 1 * (n - 1))])
    return np.array(out)


def into_tile(body, folder):
    x, y, size = TILES[folder]
    for d in body.data.uv_layers.active.data:
        d.uv = ((x + (d.uv.x % 1.0) * size) / ATLAS, (y + (d.uv.y % 1.0) * size) / ATLAS)


def paint_mask(body, faces, size):
    """Which points of the model's own picture these faces use."""
    image = Image.new("L", (size, size))
    draw = ImageDraw.Draw(image)
    uv = body.data.uv_layers.active.data
    for i in faces:
        draw.polygon([(uv[l].uv.x % 1 * size, (1 - uv[l].uv.y % 1) * size) for l in body.data.polygons[i].loop_indices], fill=255, outline=255)
    return np.asarray(image.filter(ImageFilter.MaxFilter(5))) > 0


def pieces(body):
    """Which connected piece each face belongs to, faces that touch counting as connected."""
    places = {}
    at = [places.setdefault(tuple(round(c, 4) for c in v.co), len(places)) for v in body.data.vertices]
    root = list(range(len(places)))

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for p in body.data.polygons:
        for v in p.vertices[1:]:
            root[find(at[v])] = find(at[p.vertices[0]])
    return np.array([find(at[p.vertices[0]]) for p in body.data.polygons])


def settled(body, cloth, rounds=6):
    """Faces go with most of their neighbours, so that no patch of skin is dyed and no patch of cloth is not."""
    places, touching = {}, {}
    at = [places.setdefault(tuple(round(c, 4) for c in v.co), len(places)) for v in body.data.vertices]
    faces = [[at[v] for v in p.vertices] for p in body.data.polygons]
    for i, f in enumerate(faces):
        for v in f:
            touching.setdefault(v, []).append(i)
    area = np.array([p.area for p in body.data.polygons])
    marked = np.zeros(len(faces))
    marked[list(cloth)] = 1
    around = [list({k for v in f for k in touching[v]}) for f in faces]
    for _ in range(rounds):
        marked = np.array([1.0 if (marked[a] * area[a]).sum() > 0.5 * area[a].sum() else 0.0 for a in around])
    return [i for i, m in enumerate(marked) if m]


def dressed(look, atlas, done):
    """The model of a look: (rig, body), its cloth in material 1, its UVs in the atlas, its picture painted in."""
    folder = {"man": TUNIC, "fighter": TUNIC, "statesman": STATESMAN, "woman": WOMAN, "guard": LEGIONARY}[look]
    rig, body = load(folder)
    picture = linear_tile(folder)
    size = picture.shape[0]
    bones = strongest(body)
    colours = face_colours(body, picture)
    most, least = colours.max(1), colours.min(1)
    dull = (most - least) / np.maximum(most, 0.05)
    trunk = {"hips", "spine", "chest", "upper_chest", "clavicle_l", "clavicle_r", "upper_leg_l", "upper_leg_r", "upper_arm_l", "upper_arm_r"}
    owner = [bones[p.vertices[0]] for p in body.data.polygons]
    if folder == TUNIC:
        cloth = [i for i, o in enumerate(owner) if (o in trunk or o == "neck") and (dull[i] < 0.27 and most[i] > 0.22 or colours[i][0] > 0.2 and colours[i][0] > 2.2 * colours[i][1])]
    elif folder == WOMAN:
        skin = lambda c: c[0] > 0.72 and c[0] > c[2] * 1.2
        piece = pieces(body)
        hair = {k for k in set(piece) if sum(owner[i] in ("head", "neck") for i in np.flatnonzero(piece == k)) > 0.2 * (piece == k).sum()}
        cloth = [i for i, o in enumerate(owner) if (o in trunk or o.startswith(("lower_arm", "lower_leg"))) and piece[i] not in hair and not skin(colours[i])]
    elif folder == STATESMAN:  # only the cloak
        cloth = [i for i, o in enumerate(owner) if colours[i][0] > 1.9 * colours[i][1] and colours[i][0] > 0.12 and not o.startswith(("hand", "head", "foot"))]
    else:
        cloth = []
    cloth = settled(body, cloth) if cloth else []
    if folder not in done:
        done.add(folder)
        if cloth:
            picture = undyed(picture, paint_mask(body, cloth, size))
        x, y, tile = TILES[folder]
        small = Image.fromarray((np.clip(picture, 0, 1) * 255).astype(np.uint8)).resize((tile, tile), Image.LANCZOS)
        atlas.paste(small, (x, ATLAS - y - tile))
    body.data.materials.clear()
    for name in ("skin", "cloth"):
        body.data.materials.append(bpy.data.materials.new(name))
    marked = set(cloth)
    for p in body.data.polygons:
        p.material_index = 1 if p.index in marked else 0
    into_tile(body, folder)

    if folder == TUNIC:  # off with the helmet, on with the statesman's head
        other, head = load(STATESMAN)
        theirs = strongest(head)
        keep = {"head", "neck", "socket_head"}
        for p in head.data.polygons:
            p.material_index = 0
        into_tile(head, STATESMAN)
        without(head, [p.index for p in head.data.polygons if not any(theirs[v] in keep for v in p.vertices)])
        without(body, [i for i, p in enumerate(body.data.polygons) if any(bones[v] in ("head", "socket_head") for v in p.vertices)])
        piece = pieces(body)
        without(body, [i for i in range(len(piece)) if (piece == piece[i]).sum() < 60])  # what is left of the straps
        a, b = facing(rig), facing(other)
        here, there = Matrix((*a,)).transposed(), Matrix((*b,)).transposed()
        neck, their_neck = rig.data.bones["neck"].head_local, other.data.bones["neck"].head_local
        tall = lambda r: (r.matrix_world @ r.data.bones["head"].head_local - r.matrix_world @ r.data.bones["foot_l"].head_local).length
        scale = tall(rig) / tall(other) * (other.matrix_world.to_scale().x / rig.matrix_world.to_scale().x)
        turn = here @ there.inverted()
        from_head = other.matrix_world.inverted() @ head.matrix_world
        for v in head.data.vertices:
            v.co = body.matrix_world.inverted() @ rig.matrix_world @ (neck + turn @ (from_head @ v.co - their_neck) * scale * 1.03)
        head.vertex_groups.clear()
        head.vertex_groups.new(name="head").add(range(len(head.data.vertices)), 1.0, "REPLACE")
        for m in list(head.modifiers):
            head.modifiers.remove(m)
        head.parent = None
        head.matrix_world = body.matrix_world
        bpy.context.view_layer.objects.active = body
        head.data.materials.clear()
        for m in body.data.materials:
            head.data.materials.append(m)
        head.data.uv_layers.active.name = body.data.uv_layers.active.name
        for o in bpy.context.selected_objects:
            o.select_set(False)
        head.select_set(True)
        body.select_set(True)
        bpy.ops.object.join()
        bpy.data.objects.remove(other)
    return rig, body


def facing(rig):
    """The figure's own axes (left, up, forward) in the armature's space, at rest."""
    bones = rig.data.bones
    up = (bones["head"].head_local - bones["hips"].head_local).normalized()
    left = bones["upper_leg_l"].head_local - bones["upper_leg_r"].head_local
    left = (left - up * left.dot(up)).normalized()
    forward = left.cross(up)
    toe = bones["toe_l"].head_local - bones["foot_l"].head_local if "toe_l" in bones else bones["foot_l"].tail_local - bones["foot_l"].head_local
    return left, up, forward if forward.dot(toe) > 0 else -forward


# ---------------------------------------------------------------------------------------------- how they move


def swing(degrees):
    a = math.radians(degrees)
    return -math.cos(a), math.sin(a)


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def wave(t, *shifts):
    """Something that comes back to where it began, but not evenly."""
    return sum(math.sin(2 * math.pi * (t * k + s)) / k ** 0.7 for k, s in enumerate(shifts, 1)) / len(shifts)


def legs_apart(pose, wide=0.10, lean=0.0, front=0.0):
    for side, s in (("l", 1), ("r", -1)):
        pose[f"upper_leg_{side}"] = (s * wide - lean, -1, 0.02 + front * s)
        pose[f"lower_leg_{side}"] = (s * wide * 0.5 - lean, -1, -0.05 + front * s * 0.4)
        pose[f"foot_{side}"] = (s * 0.28, -0.32, 1)


def walking(t, brisk=1.0, skirt=False):
    pose, turn = {"spine": (0, 1, 0.05), "chest": (0, 1, 0.03), "neck": (0, 1, 0.12), "head": (0, 1, 0.02)}, {"chest": 6 * math.sin(2 * math.pi * t), "head": -4 * math.sin(2 * math.pi * t)}
    reach = (17 if skirt else 23) * brisk
    for side, s, p in (("l", 1, t % 1), ("r", -1, (t + 0.5) % 1)):
        lifted = math.sin(math.pi * min(1, max(0, (p - 0.46) / 0.5))) ** 1.5
        a = 3 + reach * math.cos(2 * math.pi * p)
        k = 5 + 52 * lifted * (0.75 if skirt else 1)
        y, z = swing(a)
        pose[f"upper_leg_{side}"] = (s * 0.03, y, z)
        y, z = swing(a - k)
        pose[f"lower_leg_{side}"] = (s * 0.01, y, z)
        # Flat on the ground, up on the toes as it leaves it, toes raised before the heel comes down.
        off = smooth((p - 0.34) / 0.16) * (1 - smooth((p - 0.6) / 0.25))
        heel = smooth((p - 0.8) / 0.18) + (1 - smooth(p / 0.08)) * (p < 0.1)
        tilt = -0.28 - 0.9 * off + 0.42 * heel
        pose[f"foot_{side}"] = (s * 0.12, tilt, 1)
        b = -2 - 17 * brisk * math.cos(2 * math.pi * p)
        y, z = swing(b)
        pose[f"upper_arm_{side}"] = (s * 0.17, y, z)
        y, z = swing(b + 16 + 9 * (1 - math.cos(2 * math.pi * p)))
        pose[f"lower_arm_{side}"] = (s * 0.02, y, z)
    return pose, turn


def moved(look, act, t):
    """Directions of the bones (x to the figure's left, y up, z forward), and yaw of some in degrees."""
    w = lambda *s: wave(t, *s)
    turn = {}
    if act in ("walk", "carry"):
        pose, turn = walking(t, 0.9 if look == "statesman" else 1.0, look == "woman")
        if act == "carry":
            if look == "woman":  # a jar on her head, one hand up to it
                pose["upper_arm_l"], pose["lower_arm_l"] = (0.72, 0.62, 0.05), (-0.30, 1, 0.05)
                pose["head"], pose["neck"], turn["head"] = (0, 1, 0), (0, 1, 0.05), 0
            else:  # a sack on the right shoulder
                pose["upper_arm_r"], pose["lower_arm_r"] = (-0.42, 0.35, 0.72), (0.35, 0.75, -0.42)
                pose["spine"], pose["neck"], pose["head"] = (0.10, 1, 0.08), (0.30, 1, 0.14), (0.16, 1, 0.05)
        elif look == "guard":
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.30, -1, 0.12), (-0.05, 0.12, 1)
        elif look == "statesman":  # holds the fold of his toga
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.22, -1, 0.10), (-0.42, 0.18, 0.85)
        return pose, turn
    pose = {"spine": (0, 1, 0.02), "chest": (0, 1, 0.01), "neck": (0, 1, 0.12), "head": (0, 1, 0.0)}
    if act == "idle":
        lean = 0.05 + 0.02 * w(0.1)
        legs_apart(pose, 0.09, -lean)
        pose["upper_leg_l"], pose["lower_leg_l"] = (0.16 + lean, -1, 0.10), (0.05 + lean, -1, -0.10)
        pose["spine"] = (-0.06 + 0.02 * w(0.0), 1, 0.02 + 0.01 * w(0.3))
        pose["upper_arm_r"], pose["lower_arm_r"] = (-0.45, -1, -0.12), (0.50, -0.35, 0.55)  # on the hip
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.16, -1, 0.04 + 0.05 * w(0.2, 0.7)), (0.05, -1, 0.28 + 0.1 * w(0.4))
        turn = {"head": 24 * w(0.0, 0.35), "chest": 4 * w(0.1)}
        if look == "woman":
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.14, -1, 0.12), (0.62, -0.25, 0.75)
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.14, -1, 0.12), (-0.62, -0.32, 0.72)
    elif act == "talk":
        legs_apart(pose, 0.10, 0.03 * w(0.2))
        rise = 0.5 + 0.5 * w(0.0, 0.3, 0.65)
        pose["upper_arm_r"] = (-0.24 - 0.10 * rise, -1, 0.30 + 0.25 * rise)
        pose["lower_arm_r"] = (0.15 + 0.35 * w(0.15, 0.5), 0.05 + 0.75 * rise, 0.9)
        other = 0.5 + 0.5 * w(0.55, 0.1)
        pose["upper_arm_l"] = (0.20, -1, 0.12 + 0.25 * other)
        pose["lower_arm_l"] = (-0.25 + 0.2 * w(0.7), -0.55 + 0.85 * other, 0.85)
        pose["neck"], pose["head"] = (0.03 * w(0.2), 1, 0.14), (0.08 * w(0.4, 0.8), 1, 0.05 + 0.08 * w(0.0, 0.2, 0.5))
        pose["spine"] = (0.03 * w(0.3), 1, 0.04 + 0.03 * w(0.6))
        turn = {"head": 9 * w(0.6, 0.2), "chest": 7 * w(0.1, 0.45)}
    elif act == "sell":
        legs_apart(pose, 0.12, 0.04 * w(0.0))
        call = smooth((math.sin(2 * math.pi * t) + 0.25) * 1.2)
        pose["spine"], pose["chest"] = (0, 1, 0.16 - 0.08 * call), (0, 1, 0.14 - 0.10 * call)
        pose["upper_arm_r"] = (-0.35 - 0.30 * call, -1 + 0.75 * call, 0.55 + 0.15 * call)
        pose["lower_arm_r"] = (0.05 - 0.25 * call, -0.35 + 1.15 * call, 1)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.24, -1, 0.42 + 0.08 * w(0.3)), (-0.10 + 0.25 * w(0.1, 0.4), -0.35, 1)
        pose["head"] = (0, 1, 0.12 - 0.12 * call)
        turn = {"head": 26 * w(0.2, 0.55), "chest": 14 * w(0.15)}
    elif act == "sit":
        knees = 0.20
        pose["spine"], pose["chest"] = (0.02 * w(0.2), 1, 0.16 + 0.05 * w(0.0)), (0, 1, 0.20 + 0.05 * w(0.1))
        for side, s in (("l", 1), ("r", -1)):
            pose[f"upper_leg_{side}"], pose[f"lower_leg_{side}"], pose[f"foot_{side}"] = (s * knees, 0.02, 1), (s * 0.05, -1, 0.08 * s), (s * 0.2, -0.32, 1)
            pose[f"upper_arm_{side}"], pose[f"lower_arm_{side}"] = (s * 0.24, -1, 0.30), (s * -0.08, -0.40, 1)
        rise = smooth(1.6 * math.sin(2 * math.pi * (t + 0.1)) - 0.3)
        pose["lower_arm_r"] = (0.10 + 0.15 * rise, -0.40 + 1.1 * rise, 1)
        pose["neck"], pose["head"] = (0, 1, 0.12), (0.06 * w(0.3), 1, 0.02 + 0.05 * w(0.0, 0.4))
        turn = {"head": 24 * w(0.05, 0.4), "chest": 6 * w(0.3)}
    elif act == "guard":
        legs_apart(pose, 0.12)
        pose["upper_arm_r"], pose["lower_arm_r"] = (-0.42, -1, 0.10), (-0.10, 0.05, 1)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.20, -1, -0.02), (0.02, -1, 0.22)
        pose["spine"] = (0.012 * w(0.0), 1, 0.0)
        turn = {"head": 34 * w(0.0, 0.3)}
    elif act == "strike":
        # Draws the sword back over the shoulder, cuts down at the post, recovers behind his shield.
        back, cut = smooth(t / 0.34) * (1 - smooth((t - 0.36) / 0.14)), smooth((t - 0.36) / 0.14) * (1 - smooth((t - 0.58) / 0.36))
        for side, s in (("l", 1), ("r", -1)):
            front = 0.42 if s > 0 else -0.36
            pose[f"upper_leg_{side}"] = (s * 0.16, -1, front + 0.18 + (0.16 * cut if s > 0 else 0))
            pose[f"lower_leg_{side}"] = (s * 0.05, -1, front * 0.2 - 0.32 + (0.08 * cut if s > 0 else -0.1 * cut))
            pose[f"foot_{side}"] = (s * (0.12 if s > 0 else 0.55), -0.30, 1)
        pose["spine"], pose["chest"] = (0, 1, 0.12 + 0.18 * cut - 0.06 * back), (0, 1, 0.10 + 0.16 * cut)
        pose["upper_arm_r"] = (-0.45 - 0.25 * back + 0.35 * cut, -0.75 + 1.25 * back + 0.45 * cut, 0.45 - 0.55 * back + 0.75 * cut)
        pose["lower_arm_r"] = (0.10 + 0.05 * back, 0.55 + 0.45 * back - 0.75 * cut, 0.85 - 1.1 * back + 0.3 * cut)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.34, -0.85, 0.65), (-0.62, 0.12 - 0.15 * cut, 0.72)
        turn = {"chest": -28 * back + 24 * cut, "head": 14 * back - 12 * cut}
    return pose, turn


# ---------------------------------------------------------------------------------------------- what they hold


def tube(profile, sides, part):
    """A turned shape round the y axis: (radius, height) from below."""
    points = [(r * math.cos(2 * math.pi * i / sides), y, r * math.sin(2 * math.pi * i / sides)) for r, y in profile for i in range(sides)]
    faces = []
    for k in range(len(profile) - 1):
        for i in range(sides):
            a, b, c, d = k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i
            faces += [(a, d, c), (a, c, b)]
    return np.array(points), faces, part


def slab(size, middle=(0, 0, 0), part="wood"):
    x, y, z = (s / 2 for s in size)
    points, faces = [], []
    for axis in range(3):
        for s in (-1, 1):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            half = (x, y, z)
            first = len(points)
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = [0, 0, 0]
                p[axis], p[u], p[v] = s * half[axis], a * half[u], b * half[v]
                points.append([p[i] + middle[i] for i in range(3)])
            faces += [(first, first + 1, first + 2), (first, first + 2, first + 3)] if s < 0 else [(first, first + 2, first + 1), (first, first + 3, first + 2)]
    return np.array(points), faces, part


def held(look, act, level):
    """[(points, faces, colour, where)] with where(joints) giving the place and axes (3 x 3 columns) in the figure's own space."""
    sides = (10, 7, 4)[level]
    up = np.array((0.0, 1.0, 0.0))

    def upright(at, lean=(0, 0, 0)):
        y = up + np.array(lean)
        y /= np.linalg.norm(y)
        x = np.cross(y, (0, 0, 1.0))
        x /= np.linalg.norm(x)
        return at, np.stack([x, y, np.cross(x, y)], 1)

    if act == "carry" and look == "woman":
        jar = tube([(0.05, 0), (0.12, 0.10), (0.145, 0.22), (0.10, 0.34), (0.05, 0.39), (0.075, 0.45)], sides, "clay")
        return [(*jar, lambda j: upright(j["crown"] + np.array((0, -0.015, 0))))]
    if act == "carry":
        sack = tube([(0.02, -0.27), (0.12, -0.24), (0.165, -0.1), (0.17, 0.06), (0.13, 0.22), (0.05, 0.27), (0.07, 0.33)], sides, "sack")

        def across(j):
            y = np.array((-0.22, 0.12, -1.0))
            y /= np.linalg.norm(y)
            x = np.cross(y, up)
            x /= np.linalg.norm(x)
            return j["upper_arm_r"] + np.array((-0.02, 0.20, -0.02)), np.stack([x, y, np.cross(x, y)], 1)
        return [(*sack, across)]
    if look == "guard":
        shaft = tube([(0.016, -1.05), (0.016, 1.05)], max(4, sides - 3), "wood")
        point = tube([(0.018, 1.02), (0.035, 1.12), (0.001, 1.32)], 4, "iron")
        grip = lambda j: upright(np.array((j["hand_r"][0], 1.06, j["hand_r"][2] + 0.05)), (-0.02, 0, 0.04))
        return [(*shaft, grip), (*point, grip)]
    if act == "strike":
        def sword(j):
            y = j["hand_r"] - j["lower_arm_r"]
            y /= np.linalg.norm(y)
            y = y * 0.75 + np.cross((1.0, 0, 0), y) * -0.65  # turned up out of the line of the arm
            y /= np.linalg.norm(y)
            x = np.array((1.0, 0, 0)) - y * y[0]
            x /= np.linalg.norm(x)
            way = j["hand_r"] - j["lower_arm_r"]
            return j["hand_r"] + way / np.linalg.norm(way) * 0.07, np.stack([x, y, np.cross(x, y)], 1)

        def shield(j):
            middle = (j["hand_l"] * 0.6 + j["lower_arm_l"] * 0.4) + np.array((-0.0, 0.0, 0.09))
            z = np.array((0.18, 0.05, 1.0))
            z /= np.linalg.norm(z)
            x = np.cross(up, z)
            x /= np.linalg.norm(x)
            return middle, np.stack([x, np.cross(z, x), z], 1)
        return [(*slab((0.022, 0.62, 0.05), (0, 0.36, 0)), sword), (*slab((0.03, 0.03, 0.17), (0, 0.06, 0)), sword), (*slab((0.03, 0.14, 0.03), (0, -0.02, 0), "leather"), sword),
                (*slab((0.44, 0.72, 0.03), part="leather"), shield), (*slab((0.14, 0.14, 0.05), (0, 0, 0.03), "iron"), shield)]
    return []


# ---------------------------------------------------------------------------------------------- recording


def aim(rig, name, way):
    bone = rig.pose.bones.get(name)
    if bone is None:
        return
    stem, side = (name[:-2], name[-2:]) if name[-2:] in ("_l", "_r") else (name, "")
    child = {"upper_leg": "lower_leg", "lower_leg": "foot", "foot": "toe", "upper_arm": "lower_arm", "lower_arm": "hand", "spine": "chest", "chest": "neck", "neck": "head"}.get(stem)
    end = rig.pose.bones.get(f"{child}{side}") if child else None
    now = ((end.head if end else bone.tail) - bone.head).normalized()
    turn = now.rotation_difference(way.normalized()).to_matrix().to_4x4()
    at = Matrix.Translation(bone.head)
    bone.matrix = at @ turn @ at.inverted() @ bone.matrix
    bpy.context.view_layer.update()


ORDER = ("hips", "spine", "chest", "neck", "head", "upper_leg_l", "upper_leg_r", "lower_leg_l", "lower_leg_r", "foot_l", "foot_r", "upper_arm_l", "upper_arm_r", "lower_arm_l", "lower_arm_r")


def set_pose(rig, axes, pose, turn):
    left, up, forward = axes
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for name in ORDER:
        if name == "head" and name in pose:  # its own direction is not what the bone's tail says
            x, y, z = pose[name]
            bone = rig.pose.bones["head"]
            tilt = up.rotation_difference((left * x + up * y + forward * z).normalized()).to_matrix().to_4x4()
            # Undo what the neck did, so that the face looks ahead.
            at = Matrix.Translation(bone.head)
            rest = rig.data.bones["head"].matrix_local.to_3x3().to_4x4()
            bone.matrix = at @ tilt @ rest
            bpy.context.view_layer.update()
        elif name in pose:
            x, y, z = pose[name]
            aim(rig, name, left * x + up * y + forward * z)
        if name in turn:
            bone = rig.pose.bones[name]
            at = Matrix.Translation(bone.head)
            bone.matrix = at @ Matrix.Rotation(math.radians(-turn[name]), 4, up) @ at.inverted() @ bone.matrix
            bpy.context.view_layer.update()


def thinned(body, triangles):
    """The figure's mesh with about so many triangles: its corners as Unity wants them, rest points and normals, and the bones each hangs on."""
    for m in list(body.modifiers):
        body.modifiers.remove(m)
    # The models come apart at every seam of their picture: sewn up first, or they fray as they are thinned out.
    b = bmesh.new()
    b.from_mesh(body.data)
    size = max(max(v.co[i] for v in b.verts) - min(v.co[i] for v in b.verts) for i in range(3))
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=size * 1e-4)
    b.to_mesh(body.data)
    b.free()
    thin = body.modifiers.new("thin", "DECIMATE")
    thin.ratio, thin.use_collapse_triangulate = min(1.0, triangles / sum(len(p.vertices) - 2 for p in body.data.polygons)), True
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(body.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    seen, points, corners = {}, [], ([], [])
    for tri in mesh.loop_triangles:
        for k in (0, 2, 1):
            v, l = tri.vertices[k], tri.loops[k]
            key = (v, round(uv[l].uv.x, 4), round(uv[l].uv.y, 4))
            if key not in seen:
                seen[key] = len(points)
                points.append(key)
            corners[tri.material_index].append(seen[key])
    names = {g.index: g.name for g in body.vertex_groups}
    hangs = [[(names[g.group], g.weight) for g in v.groups if g.weight > 0.01] for v in mesh.vertices]
    rest = np.array([v.co[:] for v in mesh.vertices])
    normals = np.array([n.vector[:] for n in mesh.vertex_normals])
    index = np.array([p[0] for p in points])
    return rest, normals, hangs, index, [(p[1], p[2]) for p in points], corners


def horse(atlas):
    """The horse without its saddle, in the harness of its walk."""
    bpy.ops.import_scene.fbx(filepath=str(HORSE / "Horse.fbx"))
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.name == "Horse_LOD2")
    parts = ["mane" if "mane" in m.name.lower() else "saddle" if "saddle" in m.name.lower() else "body" for m in body.data.materials]
    uv = body.data.uv_layers.active.data
    for p in body.data.polygons:
        x, y, size = TILES["mane" if parts[p.material_index] == "mane" else "body"]
        for l in p.loop_indices:
            uv[l].uv = ((x + (uv[l].uv.x % 1.0) * size) / ATLAS, (y + (uv[l].uv.y % 1.0) * size) / ATLAS)
    without(body, [p.index for p in body.data.polygons if parts[p.material_index] == "saddle"])
    for name in ("body", "mane"):
        x, y, size = TILES[name]
        atlas.paste(Image.open(HORSE / f"Horse_{name}_BaseColor.png").convert("RGB").resize((size, size), Image.LANCZOS), (x, ATLAS - y - size))
    for p in body.data.polygons:
        p.material_index = 0
    rig.animation_data_create()
    action = next(a for a in bpy.data.actions if a.name.endswith("walk"))
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]
    return rig, body, action


def record(look, rig, body, out, atlas_uv, action=None):
    axes = facing(rig) if action is None else None
    world = np.array(rig.matrix_world)
    if action is None:
        basis = np.array([(rig.matrix_world.to_3x3() @ a).normalized()[:] for a in (-axes[0], axes[1], axes[2])])  # Unity's right, up, forward
    else:
        ahead = np.array((rig.matrix_world @ rig.data.bones["head"].head_local - rig.matrix_world @ rig.data.bones["hips"].head_local)[:]) if "hips" in rig.data.bones else np.array((0.0, -1.0, 0.0))
        ahead[2] = 0
        ahead /= np.linalg.norm(ahead)
        basis = np.array([np.cross(ahead, (0, 0, 1.0)), (0, 0, 1.0), ahead])
    levels = [thinned(body, triangles) for triangles in (LEVELS if action is None else HORSE_LEVELS)]
    into_rig = np.array(rig.matrix_world.inverted() @ body.matrix_world)
    bpy.context.collection.objects.unlink(body)  # or it would be worked out anew at every turn of a bone
    order = [b.name for b in rig.data.bones]
    unrest = np.array([np.array(b.matrix_local.inverted()) for b in rig.data.bones])
    tables = []
    for rest, normals, hangs, index, _, _ in levels:
        weights = np.zeros((len(rest), len(order)), np.float32)
        for v, on in enumerate(hangs):
            for name, w in on:
                if name in order:
                    weights[v, order.index(name)] += w
            if weights[v].sum() < 1e-4:
                weights[v, 0] = 1
        weights /= weights.sum(1, keepdims=True)
        tables.append((np.c_[rest, np.ones(len(rest))] @ into_rig.T, normals @ into_rig[:3, :3].T, weights))
    tall = (tables[0][0][:, :3] @ world[:3, :3].T) @ basis.T
    scale = HEIGHT.get(look, 0) / (tall[:, 1].max() - tall[:, 1].min()) or 1.0

    for act, (frames, seconds) in CLIPS[look].items():
        held_at = {}
        for f in range(frames):
            if action is not None:
                first, last = action.frame_range
                at = first + (last - first) * f / frames
                bpy.context.scene.frame_set(int(at), subframe=at % 1)
            else:
                set_pose(rig, axes, *moved(look, act, f / frames))
            held_at[f] = np.array([np.array(rig.pose.bones[n].matrix) for n in order])
        for level, (_, _, _, index, texture, corners) in enumerate(levels):
            count = frames // 2 if level == 2 or (level == 1 and act not in ("walk", "carry", "strike")) else frames
            things = held(look, act, level)
            uvs, skinny, places = list(texture), list(corners[0]), len(tables[level][0])
            index = list(index)
            for shape, faces, part, _ in things:
                first = len(uvs)
                uvs += [atlas_uv[part]] * len(shape)
                index += range(places, places + len(shape))
                places += len(shape)
                skinny += [first + i for face in faces for i in face]
            rest, normals, weights = tables[level]
            rows = []
            for f in range(count):
                bones = held_at[f * frames // count]
                moves = np.einsum("bij,bjk->bik", bones, unrest)
                blend = np.einsum("vb,bij->vij", weights, moves)
                p = np.einsum("vij,vj->vi", blend, rest)[:, :3] @ world[:3, :3].T + world[:3, 3]
                n = np.einsum("vij,vj->vi", blend[:, :3, :3], normals) @ world[:3, :3].T
                place = {name: world[:3, :3] @ bones[i][:3, 3] + world[:3, 3] for i, name in enumerate(order)}
                hips = place["hips"] if action is None else np.zeros(3)
                p, n = ((p - hips) @ basis.T) * scale, n @ basis.T
                ground = p[:, 1].min()
                p[:, 1] -= ground
                joints = {} if action is not None else {name: ((place[name] - hips) @ basis.T) * scale - np.array((0, ground, 0)) for name in ("hand_r", "hand_l", "lower_arm_r", "lower_arm_l", "upper_arm_r", "head")}
                over = [] if action is not None else np.abs(p[:, 0] - joints["head"][0]) < 0.09
                if joints:
                    joints["crown"] = np.array((joints["head"][0], p[over, 1].max(), joints["head"][2] + 0.02))
                n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
                for shape, faces, _, where in things:
                    at, turned = where(joints)
                    q = shape @ turned.T + at
                    flat = np.zeros_like(q)
                    for a, b, c in faces:
                        flat[[a, b, c]] += np.cross(q[b] - q[a], q[c] - q[a])  # Unity's winding, Unity's hand: outwards
                    flat /= np.maximum(np.linalg.norm(flat, axis=1, keepdims=True), 1e-9)
                    p, n = np.concatenate([p, q]), np.concatenate([n, flat])
                row = np.zeros(len(p), np.dtype([("p", "<i2", 3), ("n", "i1", 3)]))
                row["p"], row["n"] = np.round(np.clip(p, -2.7, 2.7) * 12000), np.round(n * 127)
                rows.append(row.tobytes())
            head = struct.pack("<BBBBfHHHH", LOOKS.index(look), ACTS.index(act), level, count, seconds, len(uvs), places, len(skinny), len(corners[1]))
            out.append(head + np.c_[index, np.round(np.array(uvs) * 65535)].astype("<u2").tobytes() + np.array(skinny + corners[1], "<u2").tobytes() + b"".join(rows))
    print(look, [f"{len(l[4])} points {(len(l[5][0]) + len(l[5][1])) // 3} triangles ({len(l[5][1]) // 3} cloth)" for l in levels], flush=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    atlas, done, out = Image.new("RGB", (ATLAS, ATLAS), (128, 110, 90)), set(), []
    patch, atlas_uv = 64, {}
    for part, (colour, i) in PALETTE.items():
        x, y = 1024 + 768 + 32, 1024 + 32 + i * patch
        grain = np.random.default_rng(i).normal(1, 0.06, (patch, 1, 1)) * np.random.default_rng(i + 9).normal(1, 0.04, (patch, patch, 1))
        atlas.paste(Image.fromarray(np.clip(np.array(colour) * grain, 0, 255).astype(np.uint8)), (x, ATLAS - y - patch))
        atlas_uv[part] = ((x + patch / 2) / ATLAS, (y + patch / 2) / ATLAS)
    for look in LOOKS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if look == "horse":
            rig, body, action = horse(atlas)
            record(look, rig, body, out, atlas_uv, action)
            continue
        rig, body = dressed(look, atlas, done)
        record(look, rig, body, out, atlas_uv)
    data = b"FOLK" + struct.pack("<ii", 1, len(out)) + b"".join(out)
    (OUT / "StreetFolk.bytes").write_bytes(data)
    atlas.save(OUT / "T_StreetFolk_BaseColor.png")
    print("StreetFolk.bytes", len(data) // 1024, "KB,", len(out), "clips")


if __name__ == "__main__":
    main()
