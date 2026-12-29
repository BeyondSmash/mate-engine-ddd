"""Repair the existing sculpt's shared chin UV seam in Blender, without rebuilding the rig.

Run with the VRM add-on enabled and TurboGranny_Cat.blend open:
blender -b vrm_output/TurboGranny_Cat.blend -P tools/match_cat_chin.py -- <output-dir>
"""
from pathlib import Path
import sys
import bpy
import numpy as np

out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
obj = bpy.data.objects["TurboGranny_Cat"]
arm = obj.find_armature()
mesh = obj.data
atlas = bpy.data.images["ch_sprinter_29_03_T.png"]
assert tuple(atlas.size) == (1024, 1024) and atlas.packed_file
assert "Cat_Coin" in arm.data.bones and "Cat_Bell" in arm.data.bones
assert mesh.materials[1].name.endswith("Face_Eyes") and mesh.materials[2].name.endswith("Face_Mouth")
uv = mesh.uv_layers.active.data

# The mouth is part of the head surface. Snap its border to the fur UVs
# translated by whole texels, so bilinear samples agree even between vertices.
def island(index):
    return {mesh.loops[i].vertex_index: i for p in mesh.polygons
            if p.material_index == index for i in p.loop_indices}

def texel(i):
    u, v = uv[i].uv
    return np.array([u, 1 - v]) * 1024

fur, eyes, mouth = map(island, range(3))
border = fur.keys() & mouth.keys()
assert len(border) == 24 and len(mouth) == 74
offset = np.array([643, 547])
for p in mesh.polygons:
    if p.material_index != 2:
        continue
    for i in p.loop_indices:
        v = mesh.loops[i].vertex_index
        if v in border:
            x, y = texel(fur[v]) - offset
            assert np.max(np.abs(texel(i) - [x, y])) <= 0.5
            uv[i].uv = (x / 1024, 1 - y / 1024)

# The earlier body-fur pass caught head triangles below 30 cm as well.
# Recover only texels matching that exact lift in the lower head UV island.
pixels = np.array(atlas.pixels[:], dtype=np.float32).reshape(1024, 1024, 4)
rgb = pixels[::-1, :, :3]
source = Path(__file__).resolve().parents[1] / "vrm_work/TurboGranny_Cat/textures" / atlas.name
original = bpy.data.images.load(str(source), check_existing=False)
assert original.size[:] == atlas.size[:]
raw = np.array(original.pixels[:], dtype=np.float32).reshape(pixels.shape)
bpy.data.images.remove(original)
jaw = rgb[591:658, 780:938]
base = raw[::-1, :, :3][591:658, 780:938]
lifted = np.all(np.abs(jaw - np.minimum(base * 1.13 + .015, .96)) < .5 / 255, axis=2)
jaw[lifted] = base[lifted]

# Work only in the narrow filter footprint of shared edges. The two short
# cheek edges touch the eye sheet as well, so give all three a common tint.
def margin(a, b, radius):
    lo = np.floor(np.minimum(a, b) - radius).astype(int)
    hi = np.ceil(np.maximum(a, b) + radius).astype(int)
    for y in range(lo[1], hi[1]):
        for x in range(lo[0], hi[0]):
            d = np.array([x + .5, y + .5]) - a
            edge = b - a
            t = np.clip(d @ edge / (edge @ edge), 0, 1)
            dist = np.linalg.norm(d - t * edge)
            if dist < radius:
                yield x, y, dist

pad = {}
for edge in mesh.edges:
    a, b = edge.vertices
    if a not in border or b not in border:
        continue
    for x, y, dist in margin(texel(fur[a]), texel(fur[b]), 2.6):
        pad[x, y] = min(pad.get((x, y), 3), dist)
    if a in eyes and b in eyes:
        tint = rgb[565, 916].copy()
        for group, rows in ((fur, 1), (eyes, 8)):
            for x, y, dist in margin(texel(group[a]), texel(group[b]), 2.1):
                samples = rgb[y:y + rows * 64:64, x]
                samples += min(1, (2.1 - dist) / .65) * (tint - samples)

for (x, y), dist in pad.items():
    u, v = np.array([x, y]) - offset
    samples = rgb[v:v + 5 * 64:64, u]
    samples += min(1, (2.6 - dist) / 1.15) * (rgb[y, x] - samples)

atlas.pixels.foreach_set(pixels.ravel())
atlas.update()
atlas.pack()
# MToon 1.0 factors corresponding to the plugin's VRM 0.x shift, toony and tint.
for mat in mesh.materials:
    m = mat.vrm_addon_extension.mtoon1.extensions.vrmc_materials_mtoon
    m.shading_toony_factor = .517
    m.shading_shift_factor = -.103
    m.shade_color_factor = tuple(c ** 2.2 for c in (.93, .92, .95))

bpy.ops.wm.save_as_mainfile(filepath=str(out / "TurboGranny_Cat.blend"), copy=True, relative_remap=False)
bpy.ops.object.select_all(action="DESELECT")
for ob in (obj, arm, bpy.data.objects["TurboGranny_Cat_BlinkOverlay"]):
    ob.select_set(True)
bpy.context.view_layer.objects.active = arm
assert bpy.ops.export_scene.vrm(filepath=str(out / "TurboGranny_Cat.vrm"),
                                armature_object_name=arm.name, ignore_warning=True) == {"FINISHED"}
