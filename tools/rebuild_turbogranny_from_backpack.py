import os
import math
import shutil
import bpy
import bmesh
from mathutils import Vector, Matrix

VRM_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output"
BACKUP_DIR = r"C:\Users\Beyon\.t3\userdata\providers\antigravity\ac0a3dfd6dddb20962cecff6ee5fe65e19d3923be20e52c5ab52ff877f7e4c32\antigravity-acp\brain\0fbf3f97-3577-4442-a24a-e2945652a4ae\scratch\vrm_backups"
CAT_LIB = os.path.join(BACKUP_DIR, "tg_backpack_lib.blend")
os.makedirs(BACKUP_DIR, exist_ok=True)

for ext in (".blend", ".vrm", "_preview.png"):
    src = os.path.join(VRM_DIR, "TurboGranny_Cat" + ext)
    dst = os.path.join(BACKUP_DIR, "TurboGranny_Cat" + ext)
    if os.path.exists(src) and not os.path.exists(dst):
        shutil.copy2(src, dst)

# Open existing TurboGranny_Cat.blend (has VRM 0.x humanoid bone mapping + MToon template material)
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "TurboGranny_Cat.blend"))
arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
old_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
old_main = [o for o in old_meshes if "blink" not in o.name.lower()][0]
mat_template = old_main.data.materials[0].copy()

# Append TurboGrannyBackpack_Extract from tg_backpack_lib.blend
with bpy.data.libraries.load(CAT_LIB, link=False) as (data_from, data_to):
    data_to.objects = ["TurboGrannyBackpack_Extract"]
new_cat = data_to.objects[0]
bpy.context.collection.objects.link(new_cat)

# Compute current bounds of backpack cat
verts = new_cat.data.vertices
min_x = min(v.co.x for v in verts)
max_x = max(v.co.x for v in verts)
min_y = min(v.co.y for v in verts)
max_y = max(v.co.y for v in verts)
min_z = min(v.co.z for v in verts)
max_z = max(v.co.z for v in verts)
cx = 0.5 * (min_x + max_x)
cy = 0.5 * (min_y + max_y)
h_cur = max_z - min_z
scale_f = 0.580 / max(0.01, h_cur)
print(f"Backpack cat raw bounds: X=[{min_x:.3f},{max_x:.3f}] Y=[{min_y:.3f},{max_y:.3f}] Z=[{min_z:.3f},{max_z:.3f}] h={h_cur:.3f} -> scale={scale_f:.3f}")

# Backpack cat on Okarun's back already faces -Y (front = -Y in Blender VRM convention)
for v in verts:
    x = (v.co.x - cx) * scale_f
    y = (v.co.y - cy) * scale_f
    z = (v.co.z - min_z) * scale_f
    v.co = Vector((x, y, z))
new_cat.data.update()

# 1. Remove any stray red hoodie-collar polygons that came along on cat_1 (separate non-arm red strip)
bm = bmesh.new()
bm.from_mesh(new_cat.data)
uv_layer = bm.loops.layers.uv.active
main_img = None
for m in new_cat.data.materials:
    if m and m.use_nodes and m.node_tree:
        for nd in m.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None:
                main_img = nd.image
                break
    if main_img: break

if main_img is not None and uv_layer is not None:
    iw, ih = main_img.size[0], main_img.size[1]
    ipx = main_img.pixels[:]
    cat1_vg_idx = new_cat.vertex_groups["cat_1"].index if "cat_1" in new_cat.vertex_groups else -1
    dlayer = bm.verts.layers.deform.active
    del_red = []
    for f in bm.faces:
        # Remove ANY stray red Okarun hood-flap faces weighted to cat_1 (or sharp diagonal triangles spanning wide X/Z)
        is_cat1 = (dlayer is not None and cat1_vg_idx >= 0 and any(any(g == cat1_vg_idx and w > 0.3 for g, w in v[dlayer].items()) for v in f.verts))
        if not is_cat1:
            continue
        u = sum(l[uv_layer].uv.x for l in f.loops) / len(f.loops)
        v_uv = sum(l[uv_layer].uv.y for l in f.loops) / len(f.loops)
        ix = max(0, min(iw - 1, int(u * iw)))
        iy = max(0, min(ih - 1, int(v_uv * ih)))
        pidx = (iy * iw + ix) * 4
        r, g, b = ipx[pidx], ipx[pidx + 1], ipx[pidx + 2]
        # Okarun's red hood spikes are dark crimson/red (r > g + 0.10 and r > b + 0.10); cat arms are pure white/gray!
        if (r - g) > 0.08 and (r - b) > 0.08:
            del_red.append(f)
    if del_red:
        bmesh.ops.delete(bm, geom=del_red, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bm.to_mesh(new_cat.data)
        new_cat.data.update()
        print(f"  Removed {len(del_red)} stray red hood-collar faces")
bm.free()

# Re-fetch verts after bmesh update
verts = new_cat.data.vertices

# 2. Pitch head (cat_2) FORWARD/DOWN by +34 deg around +X so she looks straight forward instead of up!
cat2_vg = new_cat.vertex_groups.get("cat_2")
if cat2_vg is not None:
    head_piv = Vector((0.0, 0.015, 0.340))
    r_head = Matrix.Rotation(math.radians(34.0), 3, 'X')
    for v in verts:
        if any(g.group == cat2_vg.index and g.weight > 0.5 for g in v.groups):
            v.co = head_piv + (r_head @ (v.co - head_piv))
    new_cat.data.update()

# 3. Rotate the clinging arms (cat_1) DOWN and OUTWARD into a clean T-pose (+/-X), seated snugly into the torso shoulders!
cat1_vg = new_cat.vertex_groups.get("cat_1")
if cat1_vg is not None:
    for v in verts:
        if any(g.group == cat1_vg.index and g.weight > 0.5 for g in v.groups):
            side_sign = 1.0 if v.co.x >= 0.0 else -1.0
            piv = Vector((side_sign * 0.058, 0.005, 0.282))
            rel = v.co - piv
            r_down = Matrix.Rotation(math.radians(68.0), 3, 'X')
            r_out = Matrix.Rotation(math.radians(side_sign * 72.0), 3, 'Z')
            p = piv + (r_out @ (r_down @ rel))
            # Tuck shoulder socket snugly into torso so there's zero seam/gap at the armpit
            p.x -= side_sign * 0.032
            p.z -= 0.018
            v.co = p
    new_cat.data.update()

# Print normalized bounds and cat_1..cat_4 bounds (cat_1 = arms, cat_2 = head, cat_3 = torso, cat_4 = legs!)
vg_map = {vg.index: vg.name for vg in new_cat.vertex_groups}
for gname in ("cat_1", "cat_2", "cat_3", "cat_4"):
    vg = new_cat.vertex_groups.get(gname)
    if not vg: continue
    pts = [v.co for v in verts if any(g.group == vg.index and g.weight > 0.5 for g in v.groups)]
    if pts:
        print(f"  {gname:6s} ({len(pts):4d} verts): X=[{min(p.x for p in pts):.3f},{max(p.x for p in pts):.3f}] Y=[{min(p.y for p in pts):.3f},{max(p.y for p in pts):.3f}] Z=[{min(p.z for p in pts):.3f},{max(p.z for p in pts):.3f}]")

# Convert all materials on new_cat to clean VRM/MToon (using mat_template)
for mi, m in enumerate(new_cat.data.materials):
    if m is None: continue
    cat_img = None
    if m.use_nodes and m.node_tree:
        for nd in m.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None:
                cat_img = nd.image
                break
    nm = mat_template.copy()
    nm.name = "TurboGranny_Cat_" + m.name.replace("TGBackpack_Okarun_Turbo_02_", "")
    if cat_img is not None and nm.use_nodes and nm.node_tree:
        for nd in nm.node_tree.nodes:
            if nd.type == "TEX_IMAGE":
                nd.image = cat_img
    try:
        ext = nm.vrm_addon_extension.mtoon1
        if cat_img is not None:
            ext.pbr_metallic_roughness.base_color_texture.index.source = cat_img
            ext.extensions.vrmc_materials_mtoon.shade_multiply_texture.index.source = cat_img
    except Exception:
        pass
    new_cat.data.materials[mi] = nm

# Map existing clean cat_1..cat_4 vertex groups directly to Humanoid bones!
# Remember from our island dump:
#   cat_2 = Head + Ears + Eyes + Mouth (Z ~ 0.31..0.58)
#   cat_3 = Torso + Coin + Tail (Z ~ 0.14..0.34)
#   cat_1 = Left & Right Arms (X < 0 = Left/Right depending on flip!)
#   cat_4 = Left & Right Legs (Z ~ 0.00..0.17)
# Refit the 17 armature bones to exact slim proportions so MateEngine animations deform cleanly!
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones

def set_bone(name, head, tail):
    b = eb.get(name)
    if b:
        b.head = Vector(head)
        b.tail = Vector(tail)

# Slim cat proportions (total height 0.580m):
# Legs: Z = 0.000 -> 0.165, X = +/- 0.045
# Torso: Hips Z = 0.165 -> Spine 0.23 -> Spine1 0.29 -> Neck 0.32 -> Head 0.34..0.54
# Arms: Z = 0.285, X = +/- 0.065 -> +/- 0.135
set_bone("Character1_Hips",          ( 0.000,  0.000, 0.165), ( 0.000,  0.000, 0.220))
set_bone("Character1_Spine",         ( 0.000,  0.000, 0.220), ( 0.000,  0.000, 0.275))
set_bone("Character1_Spine1",        ( 0.000,  0.000, 0.275), ( 0.000,  0.000, 0.320))
set_bone("Character1_Neck",          ( 0.000,  0.000, 0.320), ( 0.000,  0.000, 0.350))
set_bone("Character1_Head",          ( 0.000,  0.000, 0.350), ( 0.000,  0.000, 0.550))

set_bone("Character1_LeftUpLeg",     ( 0.042,  0.000, 0.165), ( 0.044,  0.000, 0.090))
set_bone("Character1_LeftLeg",       ( 0.044,  0.000, 0.090), ( 0.044,  0.000, 0.025))
set_bone("Character1_LeftFoot",      ( 0.044,  0.000, 0.025), ( 0.044, -0.040, 0.000))

set_bone("Character1_RightUpLeg",    (-0.042,  0.000, 0.165), (-0.044,  0.000, 0.090))
set_bone("Character1_RightLeg",      (-0.044,  0.000, 0.090), (-0.044,  0.000, 0.025))
set_bone("Character1_RightFoot",     (-0.044,  0.000, 0.025), (-0.044, -0.040, 0.000))

set_bone("Character1_LeftArm",       ( 0.068, -0.020, 0.285), ( 0.115, -0.020, 0.285))
set_bone("Character1_LeftForeArm",   ( 0.115, -0.020, 0.285), ( 0.155, -0.020, 0.285))
set_bone("Character1_LeftHand",      ( 0.155, -0.020, 0.285), ( 0.185, -0.020, 0.285))

set_bone("Character1_RightArm",      (-0.068, -0.020, 0.285), (-0.115, -0.020, 0.285))
set_bone("Character1_RightForeArm",  (-0.115, -0.020, 0.285), (-0.155, -0.020, 0.285))
set_bone("Character1_RightHand",     (-0.155, -0.020, 0.285), (-0.185, -0.020, 0.285))

bpy.ops.object.mode_set(mode="OBJECT")

# Assign clean, crisp anatomical weights from cat_1..cat_4 + coordinates (zero automatic-weight spillover onto face!)
cat1_id = new_cat.vertex_groups["cat_1"].index if "cat_1" in new_cat.vertex_groups else -1
cat2_id = new_cat.vertex_groups["cat_2"].index if "cat_2" in new_cat.vertex_groups else -1
cat3_id = new_cat.vertex_groups["cat_3"].index if "cat_3" in new_cat.vertex_groups else -1
cat4_id = new_cat.vertex_groups["cat_4"].index if "cat_4" in new_cat.vertex_groups else -1

# Pre-read dominant cat group for each vert before clearing vertex groups
vert_cat = []
for v in verts:
    dom = -1
    best_w = 0.0
    for g in v.groups:
        if g.weight > best_w:
            best_w = g.weight
            dom = g.group
    vert_cat.append(dom)

new_cat.vertex_groups.clear()
def get_vg(name):
    vg = new_cat.vertex_groups.get(name)
    if vg is None: vg = new_cat.vertex_groups.new(name=name)
    return vg

for b in arm.data.bones:
    get_vg(b.name)

for vi, v in enumerate(verts):
    dom = vert_cat[vi]
    x, y, z = v.co.x, v.co.y, v.co.z
    if dom == cat2_id or z >= 0.335:
        get_vg("Character1_Head").add([vi], 1.0, 'REPLACE')
    elif dom == cat1_id:
        # Left (+X in Blender when facing -Y) vs Right (-X) arm
        side = "Left" if x >= 0.0 else "Right"
        ax = abs(x)
        if ax < 0.088:
            get_vg(f"Character1_{side}Arm").add([vi], 1.0, 'REPLACE')
        elif ax < 0.118:
            get_vg(f"Character1_{side}ForeArm").add([vi], 1.0, 'REPLACE')
        else:
            get_vg(f"Character1_{side}Hand").add([vi], 1.0, 'REPLACE')
    elif dom == cat4_id or z < 0.160:
        side = "Left" if x >= 0.0 else "Right"
        if z > 0.090:
            get_vg(f"Character1_{side}UpLeg").add([vi], 1.0, 'REPLACE')
        elif z > 0.030:
            get_vg(f"Character1_{side}Leg").add([vi], 1.0, 'REPLACE')
        else:
            get_vg(f"Character1_{side}Foot").add([vi], 1.0, 'REPLACE')
    else:
        # Torso (cat_3)
        if z < 0.215:
            get_vg("Character1_Hips").add([vi], 1.0, 'REPLACE')
        elif z < 0.270:
            get_vg("Character1_Spine").add([vi], 1.0, 'REPLACE')
        else:
            get_vg("Character1_Spine1").add([vi], 1.0, 'REPLACE')

# Remove old inflated cat meshes, parent new_cat to arm with Armature modifier
for om in old_meshes:
    bpy.data.objects.remove(om, do_unlink=True)

new_cat.name = "TurboGranny_Cat"
new_cat.parent = arm
mod = new_cat.modifiers.new("Armature", "ARMATURE")
mod.object = arm

# Save .blend and export VRM 0.x
blend_out = os.path.join(VRM_DIR, "TurboGranny_Cat.blend")
vrm_out = os.path.join(VRM_DIR, "TurboGranny_Cat.vrm")
bpy.ops.wm.save_as_mainfile(filepath=blend_out)

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
new_cat.select_set(True)
bpy.context.view_layer.objects.active = arm

res = bpy.ops.export_scene.vrm(
    filepath=vrm_out,
    armature_object_name=arm.name,
    ignore_warning=True,
)
print(f"EXPORTED_SLIM_TG_CAT: {res} ({os.path.getsize(vrm_out)/1024:.1f} KB)")

# Re-render TurboGranny_Cat_preview.png so the Models tab thumbnail shows the new slim model!
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "FLAT"
scene.display.shading.color_type = "TEXTURE"
scene.render.resolution_x = 480
scene.render.resolution_y = 720
scene.render.film_transparent = True
cam_data = bpy.data.cameras.new("PreviewCam")
cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
bpy.context.collection.objects.link(cam_obj)
cam_obj.location = (0.0, -1.25, 0.29)
cam_obj.rotation_euler = (1.5708, 0.0, 0.0)
scene.camera = cam_obj
scene.render.filepath = os.path.join(VRM_DIR, "TurboGranny_Cat_preview.png")
bpy.ops.render.render(write_still=True)
print("RENDERED_SLIM_TG_PREVIEW")
