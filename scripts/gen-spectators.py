#!/usr/bin/env python3
"""Seats the villagers and the statesman in the stands: Models/Spectators/Spectators.txt.

    python3 scripts/gen-spectators.py        needs Blender as a module (pip install bpy) and numpy

Takes the project's own character models, bends them into a few sitting and standing poses with bone
rotations of its own, and thins each one out to three levels of detail. No texture is left: every point
carries the colour the model had there. ColosseumCrowd reads the file:

    figure <name> <level> <points> <triangles>
    x y z  nx ny nz  r g b        one line a point: millimetres, normal in 1/127, linear colour / 2 in 1/255
    a b c                         one line a triangle, in Unity's winding

A figure looks along +Z, with the seat (or the ground, for one who stands) at height 0.
"""
import pathlib

import bpy  # first: it is what brings bmesh and mathutils
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

ROOT = pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project"
CHARACTERS = ROOT / "Models/Characters"
OUT = ROOT / "Models/Spectators"
TRIANGLES = (1100, 420, 150)
MAN, WOMAN, STATESMAN = "Villagers/VillagerMan", "Villagers/VillagerWoman", "Soldiers/RomanStatesman"
CLOTHES = {(MAN, "a"): "VillagerMan_BaseColor.png", (MAN, "b"): "VillagerMan_BaseColorB.png", (WOMAN, "a"): "VillagerWoman_BaseColor.png",
           (WOMAN, "b"): "VillagerWoman_BaseColorB.png", (STATESMAN, "a"): "RomanStatesman_BaseColor.png"}


def sit(lean, knees, hands, rise):
    """
    Directions (right-hand side as seen by the figure: x to its left, y up, z forward) for a sitting figure.
    rise lifts the knees until the soles are where the row below is, 0.45 m under the seat.
    """
    pose = {"spine": (0, 1, lean), "chest": (0, 1, lean * 1.2), "neck": (0, 1, 0.12), "head": (0, 1, -0.02)}
    for side, s in (("l", 1), ("r", -1)):
        pose[f"upper_leg_{side}"] = (s * knees, rise, 1)
        pose[f"lower_leg_{side}"] = (s * 0.02, -1, -0.06)
        pose[f"foot_{side}"] = (s * 0.12, -0.30, 1)
        if hands == "knees":
            pose[f"upper_arm_{side}"] = (s * 0.24, -1, 0.30)
            pose[f"lower_arm_{side}"] = (s * -0.06, -0.45, 1)
        elif hands == "lap":
            pose[f"upper_arm_{side}"] = (s * 0.30, -1, 0.12)
            pose[f"lower_arm_{side}"] = (s * -0.62, -0.42, 0.9)
        elif hands == "clap":
            pose[f"upper_arm_{side}"] = (s * 0.34, -0.85, 0.65)
            pose[f"lower_arm_{side}"] = (s * -0.55, 0.62, 0.8)
        elif hands == "fist":
            pose[f"upper_arm_{side}"] = (s * 0.45, 1, 0.25) if s > 0 else (s * 0.24, -1, 0.30)
            pose[f"lower_arm_{side}"] = (s * -0.15, 1, 0.12) if s > 0 else (s * -0.06, -0.45, 1)
    return pose


def stand(up):
    """On his feet, both arms thrown up, or one arm pointing at the sand."""
    pose = {"spine": (0, 1, 0.03), "head": (0, 1, 0.05)}
    for side, s in (("l", 1), ("r", -1)):
        high = up or s > 0
        pose[f"upper_arm_{side}"] = (s * 0.55, 0.9, 0.25) if high else (s * 0.22, -1, 0.05)
        pose[f"lower_arm_{side}"] = (s * 0.10, 1, 0.15) if high else (s * 0.10, -1, 0.35)
        pose[f"upper_leg_{side}"] = (s * 0.10, -1, 0.02)
        pose[f"lower_leg_{side}"] = (s * 0.04, -1, -0.04)
    return pose


# name: (character, its clothes, sitting?, pose). The name's first letter says who (m, w, s), "up" that he stands.
FIGURES = {
    "m-knees-a": (MAN, "a", True, sit(0.10, 0.20, "knees", 0.20)), "m-lean-b": (MAN, "b", True, sit(0.42, 0.24, "knees", -0.10)), "m-clap-a": (MAN, "a", True, sit(0.06, 0.16, "clap", 0.21)),
    "m-fist-b": (MAN, "b", True, sit(0.05, 0.20, "fist", 0.21)), "m-knees-b": (MAN, "b", True, sit(0.18, 0.18, "knees", 0.09)), "m-up-a": (MAN, "a", False, stand(True)),
    "w-lap-a": (WOMAN, "a", True, sit(0.06, 0.09, "lap", 0.02)), "w-lean-b": (WOMAN, "b", True, sit(0.24, 0.10, "lap", 0.01)), "w-clap-b": (WOMAN, "b", True, sit(0.05, 0.09, "clap", 0.03)),
    "w-up-a": (WOMAN, "a", False, stand(False)),
    "s-lap-a": (STATESMAN, "a", True, sit(0.05, 0.14, "lap", -0.30)), "s-knees-a": (STATESMAN, "a", True, sit(0.20, 0.16, "knees", -0.30)),
}


def load(folder):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name = folder.split("/")[-1]
    bpy.ops.import_scene.fbx(filepath=str(CHARACTERS / folder / f"{name}.fbx"))
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    return rig, body


def aim(rig, name, way):
    """Turns a bone so that it points (from its joint to the next one) along way."""
    bone = rig.pose.bones.get(name)
    if bone is None:
        return
    child = {"upper_leg": "lower_leg", "lower_leg": "foot", "foot": "toe", "upper_arm": "lower_arm", "lower_arm": "hand",
             "spine": "chest", "chest": "neck", "neck": "head"}.get(name.rsplit("_", 1)[0] if name[-2:] in ("_l", "_r") else name)
    side = name[-2:] if name[-2:] in ("_l", "_r") else ""
    end = rig.pose.bones.get(f"{child}{side}") if child else None
    now = ((end.head if end else bone.tail) - bone.head).normalized()
    wanted = Vector(way).normalized()
    turn = now.rotation_difference(wanted).to_matrix().to_4x4()
    at = Matrix.Translation(bone.head)
    bone.matrix = at @ turn @ at.inverted() @ bone.matrix
    bpy.context.view_layer.update()


def facing(rig):
    """The figure's own axes (left, up, forward) in the armature's space."""
    bones = rig.pose.bones
    up = (bones["head"].head - bones["hips"].head).normalized()
    left = (bones["upper_leg_l"].head - bones["upper_leg_r"].head)
    left = (left - up * left.dot(up)).normalized()
    forward = left.cross(up)
    toe = bones["toe_l"].head - bones["foot_l"].head
    return left, up, forward if forward.dot(toe) > 0 else -forward


def posed(folder, clothes, sitting, pose):
    """The figure in its pose: a closed skin of it, and what is needed to look up the model's colours."""
    rig, body = load(folder)
    left, up, forward = facing(rig)
    for name in ("spine", "chest", "neck", "head", "upper_leg_l", "upper_leg_r", "lower_leg_l", "lower_leg_r", "foot_l", "foot_r",
                 "upper_arm_l", "upper_arm_r", "lower_arm_l", "lower_arm_r"):
        if name in pose:
            x, y, z = pose[name]
            aim(rig, name, left * x + up * y + forward * z)

    mesh = bpy.data.meshes.new_from_object(body.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    turn = rig.matrix_world.to_3x3()
    axes = [np.array((turn @ a).normalized()[:]) for a in (-left, up, forward)]
    hips = np.array((rig.matrix_world @ rig.pose.bones["hips"].head)[:])
    points = np.array([(body.matrix_world @ v.co)[:] for v in mesh.vertices]) - hips
    points = np.stack([points @ a for a in axes], 1)
    ground = points[:, 1].min()
    if sitting:  # what rests on the seat: under the hips, not the hem of the skirt
        under = points[(np.abs(points[:, 2]) < 0.12) & (np.abs(points[:, 0]) < 0.2), 1]
        ground = max(np.percentile(under, 6), -0.17)
    points[:, 1] -= ground
    # Blender turns right-handed: x stays, forward becomes y, up z (the same picture as Unity's x, y, z).
    for v, p in zip(mesh.vertices, points):
        v.co = (p[0], p[2], p[1])
    mesh.update()
    mesh.calc_loop_triangles()

    picture = bpy.data.images.load(str(CHARACTERS / folder / CLOTHES[folder, clothes]))
    picture.scale(192, 192)  # a point stands for a patch of cloth, so its colour is an average
    colours = np.array(picture.pixels[:]).reshape(192, 192, 4)[:, :, :3]
    colours = np.where(colours <= 0.04045, colours / 12.92, ((colours + 0.055) / 1.055) ** 2.4)
    tree = BVHTree.FromPolygons([v.co[:] for v in mesh.vertices], [t.vertices[:] for t in mesh.loop_triangles])
    uv = mesh.uv_layers.active.data
    balls, skirt = [], None
    corners = [[(mesh.vertices[v].co.copy(), uv[l].uv.copy()) for v, l in zip(t.vertices, t.loops)] for t in mesh.loop_triangles]

    def colour(at):
        if any((at - middle).length < radius + 0.012 for middle, radius in balls):
            return skirt
        near, _, index, _ = tree.find_nearest(at)
        (a, ua), (b, ub), (c, uc) = corners[index]
        u = barycentric_transform(near, a, b, c, ua.to_3d(), ub.to_3d(), uc.to_3d())
        return colours[int(u.y % 1 * 191.99), int(u.x % 1 * 191.99)]

    mesh.materials.clear()
    if folder == WOMAN:
        # Her model has nothing under the skirt, which gapes when she sits: thighs and lap to fill it.
        waist = [colour(Vector((x, -0.12, 0.10))) for x in (-0.12, -0.06, 0.0, 0.06, 0.12)]
        skirt = np.median(waist, axis=0)
        solid = bmesh.new()
        solid.from_mesh(mesh)

        def joint(name):
            at = np.array((rig.matrix_world @ rig.pose.bones[name].head)[:]) - hips
            x, y, z = (float(at @ a) for a in axes)
            return Vector((x, z, y - ground))

        balls = [(joint("hips"), 0.135)]
        for side in "lr":
            hip, knee = joint(f"upper_leg_{side}"), joint(f"lower_leg_{side}")
            balls += [(hip.lerp(knee, i / 6), 0.092 - 0.004 * i) for i in range(8)]
        for at, radius in balls:
            bmesh.ops.create_icosphere(solid, subdivisions=2, radius=radius, matrix=Matrix.Translation(at))
        mesh = bpy.data.meshes.new("filled")
        solid.to_mesh(mesh)
    skin = bpy.data.objects.new("skin", mesh)
    bpy.context.collection.objects.link(skin)
    remesh = skin.modifiers.new("skin", "REMESH")
    remesh.mode, remesh.voxel_size, remesh.use_smooth_shade = "VOXEL", 0.016, True
    return skin, colour


def thinned(skin, triangles, voxel):
    skin.modifiers["skin"].voxel_size = voxel  # coarser for a coarser figure, so that nothing thin is left to tear
    now = len(skin.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons) * 2
    thin = skin.modifiers.new("thin", "DECIMATE")
    thin.ratio, thin.use_collapse_triangulate = min(1.0, triangles / now), True
    mesh = bpy.data.meshes.new_from_object(skin.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    skin.modifiers.remove(thin)
    mesh.calc_loop_triangles()
    return mesh


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    lines = ["# The public of the colosseum, made by scripts/gen-spectators.py"]
    for name, (folder, clothes, sitting, pose) in FIGURES.items():
        skin, colour = posed(folder, clothes, sitting, pose)
        for level, triangles in enumerate(TRIANGLES):
            mesh = thinned(skin, triangles, (0.016, 0.02, 0.034)[level])
            lines.append(f"figure {name} {level} {len(mesh.vertices)} {len(mesh.loop_triangles)}")
            for v in mesh.vertices:
                numbers = [v.co.x * 1000, v.co.z * 1000, v.co.y * 1000, v.normal.x * 127, v.normal.z * 127, v.normal.y * 127, *(colour(v.co) * 127.5)]
                lines.append(" ".join(str(int(round(float(n)))) for n in numbers))
            lines += [f"{t.vertices[0]} {t.vertices[2]} {t.vertices[1]}" for t in mesh.loop_triangles]
            print(name, level, len(mesh.vertices), "points", len(mesh.loop_triangles), "triangles", flush=True)
    (OUT / "Spectators.txt").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    main()
