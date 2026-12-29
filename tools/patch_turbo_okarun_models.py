import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from repair_turbo_collars import add_collar
import math
import shutil
import bpy
import bmesh
from mathutils import Vector

VRM_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output"
BACKUP_DIR = r"C:\Users\Beyon\.t3\userdata\providers\antigravity\ac0a3dfd6dddb20962cecff6ee5fe65e19d3923be20e52c5ab52ff877f7e4c32\antigravity-acp\brain\0fbf3f97-3577-4442-a24a-e2945652a4ae\scratch\vrm_backups"
os.makedirs(BACKUP_DIR, exist_ok=True)

for n in ("Okarun_Turbo_00", "Okarun_Turbo_01", "Okarun_Turbo_02"):
    for ext in (".blend", ".vrm"):
        src = os.path.join(VRM_DIR, n + ext)
        dst = os.path.join(BACKUP_DIR, n + ext)
        if os.path.exists(src) and not os.path.exists(dst):
            shutil.copy2(src, dst)

# Clean skin UV coordinate on each outfit's main texture (U, Blender_V = 1 - glTF_V)
# Verified on Okarun_Turbo_01_diff.png: chest/arm skin is around U=0.62, glTF_V=0.25 -> Blender_V=0.75
# On Okarun_Turbo_00/02 (hands/face skin): let's sample from existing Character1_Head skin verts automatically!

def find_black_neck_uv(mesh_obj, model_name):
    """Find a clean dark charcoal/black UV coordinate on the model's main texture (matching Turbo Okarun's canonical black neck)."""
    img = None
    mat0 = mesh_obj.data.materials[0]
    if mat0 and mat0.use_nodes:
        for nd in mat0.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None and nd.image.size[0] > 0:
                img = nd.image
                break
    if img is None:
        return (0.45, 0.25)

    w, h = img.size[0], img.size[1]
    px = img.pixels[:]
    uv_layer = mesh_obj.data.uv_layers.active
    if uv_layer is None:
        return (0.45, 0.25)

    mask_vgs = {vg.index for vg in mesh_obj.vertex_groups if vg.name.startswith("Mask_all") or vg.name.startswith("MaskCollar")}
    best_uv = None
    best_luma = 999.0
    for poly in mesh_obj.data.polygons:
        if poly.material_index != 0:
            continue
        v0 = mesh_obj.data.vertices[poly.vertices[0]]
        if mask_vgs and not any(g.group in mask_vgs and g.weight > 0.5 for g in v0.groups):
            continue
        uv = uv_layer.data[poly.loop_indices[0]].uv
        ix = max(0, min(w - 1, int(uv.x * w)))
        iy = max(0, min(h - 1, int(uv.y * h)))
        idx = (iy * w + ix) * 4
        r, g, b = px[idx], px[idx + 1], px[idx + 2]
        luma = 0.299 * r + 0.587 * g + 0.114 * b
        # Clean neutral dark charcoal/black (not red)
        if 0.02 < luma < 0.14 and abs(r - g) < 0.04 and abs(r - b) < 0.04:
            if luma < best_luma:
                best_luma = luma
                best_uv = (uv.x, uv.y)
    print(f"  Sampled canonical black-neck UV ({model_name}): {best_uv} (luma={best_luma:.3f})")
    return best_uv if best_uv else (0.45, 0.25)


def remove_turbo02_red_shoulder_spikes(mesh_obj):
    """Remove remaining crimson-red shoulder spike polygons weighted to TopsCollar_* on Okarun_Turbo_02."""
    mat0 = mesh_obj.data.materials[0]
    img = None
    if mat0 and mat0.use_nodes:
        for nd in mat0.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None and nd.image.size[0] > 0:
                img = nd.image
                break
    if img is None:
        return
    w, h = img.size[0], img.size[1]
    px = img.pixels[:]
    collar_vgs = {vg.index for vg in mesh_obj.vertex_groups if vg.name.startswith("TopsCollar")}
    cat_vgs = {vg.index for vg in mesh_obj.vertex_groups if vg.name.lower().startswith("cat")}

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    uv_layer = bm.loops.layers.uv.active
    dlayer = bm.verts.layers.deform.active
    del_f = []
    for f in bm.faces:
        if f.material_index != 0 or uv_layer is None or dlayer is None:
            continue
        # Never touch Turbo Granny backpack cat
        if cat_vgs and any(any(g in cat_vgs and wt > 0.3 for g, wt in v[dlayer].items()) for v in f.verts):
            continue
        cz = sum(v.co.z for v in f.verts) / len(f.verts)
        cx = sum(v.co.x for v in f.verts) / len(f.verts)
        cy = sum(v.co.y for v in f.verts) / len(f.verts)
        is_collar = collar_vgs and any(any(g in collar_vgs and wt > 0.3 for g, wt in v[dlayer].items()) for v in f.verts)
        is_shoulder_spike = (1.38 <= cz <= 1.56 and abs(cx) >= 0.11 and cy < 0.18)
        if not (is_collar and cz >= 1.38) and not is_shoulder_spike:
            continue
        u = sum(l[uv_layer].uv.x for l in f.loops) / len(f.loops)
        v_uv = sum(l[uv_layer].uv.y for l in f.loops) / len(f.loops)
        ix = max(0, min(w - 1, int(u * w)))
        iy = max(0, min(h - 1, int(v_uv * h)))
        idx = (iy * w + ix) * 4
        r, g, b = px[idx], px[idx + 1], px[idx + 2]
        if (r - g) > 0.12 and (r - b) > 0.12:
            del_f.append(f)
    if del_f:
        bmesh.ops.delete(bm, geom=del_f, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bm.to_mesh(mesh_obj.data)
        mesh_obj.data.update()
        print(f"  Removed {len(del_f)} remaining red TopsCollar shoulder spike faces from Okarun_Turbo_02")
    bm.free()


def find_skin_uv(mesh_obj, model_name):
    """Find a clean pale skin UV coordinate on the model's main texture where AO is ALSO pure white."""
    img = None
    mat0 = mesh_obj.data.materials[0]
    if mat0 and mat0.use_nodes:
        for nd in mat0.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None and nd.image.size[0] > 0:
                img = nd.image
                break
    if img is None:
        return (0.62, 0.75)

    w, h = img.size[0], img.size[1]
    px = img.pixels[:]

    # Also load the model's AO map so we pick a UV pixel that is bright white (unshadowed) in AO!
    ao_path = os.path.join(VRM_DIR, "ao_maps", f"{model_name}_ao.png")
    ao_img = bpy.data.images.load(ao_path) if os.path.exists(ao_path) else None
    aw = ao_img.size[0] if ao_img else 0
    ah = ao_img.size[1] if ao_img else 0
    apx = ao_img.pixels[:] if ao_img else None

    def sample_rgb(u, v):
        ix = max(0, min(w - 1, int(u * w)))
        iy = max(0, min(h - 1, int(v * h)))
        idx = (iy * w + ix) * 4
        return px[idx], px[idx + 1], px[idx + 2]

    def sample_ao(u, v):
        if apx is None:
            return 1.0
        ix = max(0, min(aw - 1, int(u * aw)))
        iy = max(0, min(ah - 1, int(v * ah)))
        return apx[(iy * aw + ix) * 4]

    uv_layer = mesh_obj.data.uv_layers.active
    if uv_layer is None:
        return (0.62, 0.75)

    # Prefer hand/forearm/chest/head vertices on mat 0 with pale skin RGB AND bright white AO (>= 0.96)
    skin_vgs = {vg.index for vg in mesh_obj.vertex_groups if any(k in vg.name for k in ("LeftHand", "RightHand", "ForeArm", "Spine2", "Head"))}
    best_uv = None
    best_score = -1.0
    for poly in mesh_obj.data.polygons:
        if poly.material_index != 0:
            continue
        v0 = mesh_obj.data.vertices[poly.vertices[0]]
        if not any(g.group in skin_vgs and g.weight > 0.5 for g in v0.groups):
            continue
        uv = uv_layer.data[poly.loop_indices[0]].uv
        r, g, b = sample_rgb(uv.x, uv.y)
        ao = sample_ao(uv.x, uv.y)
        if ao >= 0.95 and 0.58 < r < 0.85 and 0.55 < g < 0.83 and 0.45 < b < 0.75 and (r - b) > 0.03 and abs(r - g) < 0.07:
            score = ao + r
            if score > best_score:
                best_score = score
                best_uv = (uv.x, uv.y)
    if ao_img is not None:
        bpy.data.images.remove(ao_img)
    print(f"  Sampled clean bright-AO skin UV ({model_name}): {best_uv}")
    return best_uv if best_uv else (0.62, 0.75)


def add_skin_neck_cylinder(mesh_obj, arm_obj, skin_uv, z_bot=1.415, z_top=1.555, r_bot_x=0.105, r_bot_y=0.068, r_top_x=0.044, r_top_y=0.044, y_center=0.002):
    """Add a smooth, properly-weighted skin neck + trapezius + collarbone/clavicle base with Adam's apple."""
    def ensure_vg(name):
        vg = mesh_obj.vertex_groups.get(name)
        if vg is None:
            vg = mesh_obj.vertex_groups.new(name=name)
        return vg.index

    vg_spine2 = ensure_vg("Character1_Spine2")
    vg_neck = ensure_vg("Character1_Neck")
    vg_head = ensure_vg("Character1_Head")

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    uv_layer = bm.loops.layers.uv.active
    dlayer = bm.verts.layers.deform.verify()

    segs = 28
    rings = 9
    ring_verts = []
    for ri in range(rings):
        t = ri / (rings - 1)
        z = z_bot + (z_top - z_bot) * t
        # Anatomical trapezius + clavicle flare at bottom (t < 0.45), slim neck column above
        trap_flare = max(0.0, (0.48 - t) / 0.48) ** 1.65
        rx = r_top_x + (r_bot_x - r_top_x) * trap_flare
        ry = r_top_y + (r_bot_y - r_top_y) * (trap_flare ** 0.85)
        yc = y_center + 0.006 * (1.0 - t)
        # Subtle Adam's apple prominence on front midline around t ~ 0.65 (mid-throat)
        adams_z = math.exp(-((t - 0.66) / 0.12) ** 2)
        # Subtle clavicle / collarbone ridge at front-lower base around t ~ 0.25
        clav_z = math.exp(-((t - 0.24) / 0.10) ** 2)
        rv = []
        for si in range(segs):
            ang = 2.0 * math.pi * si / segs
            x = rx * math.cos(ang)
            y = yc + ry * math.sin(ang)
            # Front of neck is -Y in Blender (ang = 3*pi/2 -> sin = -1, cos = 0)
            front_mid = max(0.0, -math.sin(ang)) ** 6
            y -= 0.0055 * adams_z * front_mid
            # Collarbone ridge runs left/right across upper chest front (-Y, |cos| > 0.2)
            clav_side = max(0.0, -math.sin(ang)) ** 2 * (abs(math.cos(ang)) ** 0.7)
            y -= 0.0060 * clav_z * clav_side
            v = bm.verts.new((x, y, z))
            if t <= 0.45:
                w_sp = 1.0 - (t / 0.45)
                v[dlayer][vg_spine2] = w_sp
                v[dlayer][vg_neck] = 1.0 - w_sp
            elif t <= 0.78:
                v[dlayer][vg_neck] = 1.0
            else:
                w_hd = (t - 0.78) / 0.22
                v[dlayer][vg_neck] = 1.0 - w_hd
                v[dlayer][vg_head] = w_hd
            rv.append(v)
        ring_verts.append(rv)

    for ri in range(rings - 1):
        for si in range(segs):
            sn = (si + 1) % segs
            v0 = ring_verts[ri][si]
            v1 = ring_verts[ri][sn]
            v2 = ring_verts[ri + 1][sn]
            v3 = ring_verts[ri + 1][si]
            f = bm.faces.new((v0, v1, v2, v3))
            f.material_index = 0
            f.smooth = True
            if uv_layer is not None:
                for loop in f.loops:
                    loop[uv_layer].uv = skin_uv

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()
    print(f"  Added sculpted skin neck + traps + clavicle ({segs*(rings-1)} quads) at Z=[{z_bot:.3f},{z_top:.3f}]")


def sculpt_adams_apple_on_neck(mesh_obj):
    """Add a subtle anatomical Adam's apple contour to Okarun_Turbo_01's existing sculpted neck."""
    nudged = 0
    for v in mesh_obj.data.vertices:
        # Front throat area: |X| < 0.020, Y < -0.025 (front), Z in [1.485, 1.535]
        if abs(v.co.x) < 0.022 and v.co.y < -0.022 and 1.485 <= v.co.z <= 1.535:
            wx = math.exp(-((v.co.x) / 0.011) ** 2)
            wz = math.exp(-((v.co.z - 1.510) / 0.014) ** 2)
            v.co.y -= 0.0055 * wx * wz
            nudged += 1
    mesh_obj.data.update()
    print(f"  Sculpted subtle Adam's apple on {nudged} existing neck verts")


# ============================================================
# Step 1: Extract Turbo Granny Backpack (mesh + bones) from Okarun_Turbo_02.blend
# ============================================================
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "Okarun_Turbo_02.blend"))
arm2 = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
mesh2 = [o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower()][0]

# Save cat bone definitions in armature local space
cat_bones_info = []
for bname in ("cat_1", "cat_2", "cat_3", "cat_4", "cat_5"):
    b = arm2.data.bones.get(bname)
    if b:
        cat_bones_info.append({
            "name": b.name,
            "parent": "Character1_Spine2" if bname == "cat_1" else b.parent.name,
            "head": tuple(b.head_local),
            "tail": tuple(b.tail_local),
            "roll": 0.0,
        })

# Create a temporary library .blend containing ONLY the cat backpack object (body + eyes + mouth)
cat_obj_data = mesh2.data.copy()
cat_obj = bpy.data.objects.new("TurboGrannyBackpack_Extract", cat_obj_data)
bpy.context.collection.objects.link(cat_obj)
for vg in mesh2.vertex_groups:
    cat_obj.vertex_groups.new(name=vg.name)

# Copy vertex weights
for v_src, v_dst in zip(mesh2.data.vertices, cat_obj.data.vertices):
    for g in v_src.groups:
        cat_obj.vertex_groups[g.group].add([v_dst.index], g.weight, 'REPLACE')

# Strip everything that is NOT weighted to cat_* OR is _Dissolve
cat_vg_ids = {vg.index for vg in cat_obj.vertex_groups if vg.name.lower().startswith("cat")}
dissolve_mats = {i for i, m in enumerate(cat_obj.data.materials) if m and "dissolve" in m.name.lower()}
bm = bmesh.new()
bm.from_mesh(cat_obj.data)
dlayer = bm.verts.layers.deform.active
del_faces = []
for f in bm.faces:
    if f.material_index in dissolve_mats:
        del_faces.append(f)
        continue
    is_cat = any(any(g in cat_vg_ids and w > 0.5 for g, w in v[dlayer].items()) for v in f.verts)
    if not is_cat:
        del_faces.append(f)
bmesh.ops.delete(bm, geom=del_faces, context='FACES')
# Clean loose verts
loose = [v for v in bm.verts if not v.link_faces]
if loose:
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
bm.to_mesh(cat_obj.data)
bm.free()
cat_obj.data.update()
print(f"Extracted Turbo Granny backpack: {len(cat_obj.data.polygons)} polys, {len(cat_obj.data.vertices)} verts")

# Rename materials uniquely so they don't collide on append
for m in cat_obj.data.materials:
    if m and not m.name.startswith("TGBackpack_"):
        m.name = "TGBackpack_" + m.name

CAT_LIB_BLEND = os.path.join(BACKUP_DIR, "tg_backpack_lib.blend")
bpy.data.libraries.write(CAT_LIB_BLEND, {cat_obj}, fake_user=True)


def graft_cat_backpack(mesh_obj, arm_obj, dy_offset=0.0, dz_offset=0.0):
    """Append cat_1..cat_5 bones and backpack mesh into target Okarun_Turbo model."""
    # 1. Add cat_1..cat_5 bones to armature
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_obj.data.edit_bones
    for bi in cat_bones_info:
        if bi["name"] in ebones:
            continue
        eb = ebones.new(bi["name"])
        eb.head = (bi["head"][0], bi["head"][1] + dy_offset, bi["head"][2] + dz_offset)
        eb.tail = (bi["tail"][0], bi["tail"][1] + dy_offset, bi["tail"][2] + dz_offset)
        p = ebones.get(bi["parent"])
        if p:
            eb.parent = p
    bpy.ops.object.mode_set(mode="OBJECT")

    # 2. Append cat mesh object
    with bpy.data.libraries.load(CAT_LIB_BLEND, link=False) as (data_from, data_to):
        data_to.objects = ["TurboGrannyBackpack_Extract"]
    cat_inst = data_to.objects[0]
    bpy.context.collection.objects.link(cat_inst)

    # Shift cat vertices by (0, dy_offset, dz_offset)
    if abs(dy_offset) > 1e-5 or abs(dz_offset) > 1e-5:
        for v in cat_inst.data.vertices:
            v.co.y += dy_offset
            v.co.z += dz_offset
        cat_inst.data.update()

    # Ensure target mesh has cat_1..cat_5 vertex groups
    for bi in cat_bones_info:
        if mesh_obj.vertex_groups.get(bi["name"]) is None:
            mesh_obj.vertex_groups.new(name=bi["name"])

    # Join cat_inst into mesh_obj
    bpy.ops.object.select_all(action="DESELECT")
    cat_inst.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.join()

    # Ensure every TGBackpack_* material has proper VRM MToon shader settings (copied from mat 0)
    # so the VRM exporter exports VRM/MToon instead of dark VRM_USE_GLTFSHADER!
    mat0 = mesh_obj.data.materials[0]
    for mi, m in enumerate(mesh_obj.data.materials):
        if m is None or not m.name.startswith("TGBackpack_"):
            continue
        # Find the image used by this TGBackpack material
        cat_img = None
        if m.use_nodes and m.node_tree:
            for nd in m.node_tree.nodes:
                if nd.type == "TEX_IMAGE" and nd.image is not None:
                    cat_img = nd.image
                    break
        # Clone mat0 (which has valid VRM/MToon extension properties!) and swap its texture to cat_img
        new_m = mat0.copy()
        new_m.name = m.name + "_MToon"
        if cat_img is not None and new_m.use_nodes and new_m.node_tree:
            for nd in new_m.node_tree.nodes:
                if nd.type == "TEX_IMAGE":
                    nd.image = cat_img
        # Also update VRM MToon1 extension texture if present
        try:
            ext = new_m.vrm_addon_extension.mtoon1
            if cat_img is not None:
                ext.pbr_metallic_roughness.base_color_texture.index.source = cat_img
                ext.extensions.vrmc_materials_mtoon.shade_multiply_texture.index.source = cat_img
        except Exception:
            pass
        mesh_obj.data.materials[mi] = new_m
    print(f"  Grafted Turbo Granny backpack (dy={dy_offset:+.3f}, dz={dz_offset:+.3f}) with VRM/MToon materials")


def split_turbo01_black_neck_collar(mesh_obj):
    """Move Okarun_Turbo_01's black neck collar triangles (not skin!) onto a separate NeckCollar material slot."""
    mat0 = mesh_obj.data.materials[0]
    collar_mat = mat0.copy()
    collar_mat.name = "Okarun_Turbo_01_NeckCollar"
    mesh_obj.data.materials.append(collar_mat)
    collar_mat_idx = len(mesh_obj.data.materials) - 1

    # Also find the image pixels so we only split the dark/black collar polys in the neck region
    img = None
    if mat0 and mat0.use_nodes:
        for nd in mat0.node_tree.nodes:
            if nd.type == "TEX_IMAGE" and nd.image is not None and nd.image.size[0] > 0:
                img = nd.image
                break
    w, h = img.size[0], img.size[1]
    px = img.pixels[:]
    uv_layer = mesh_obj.data.uv_layers.active

    # Mask_all / Mask_half / Glasses_MaskOff stay on mat 0 (handled by bone scale)
    skip_vgs = {vg.index for vg in mesh_obj.vertex_groups if vg.name.startswith("Mask_all") or vg.name.startswith("Mask_half") or vg.name == "Glasses_MaskOff"}
    collar_vgs = {vg.index for vg in mesh_obj.vertex_groups if vg.name.startswith("MaskCollar")}

    moved = 0
    for poly in mesh_obj.data.polygons:
        if poly.material_index != 0:
            continue
        verts = [mesh_obj.data.vertices[vi] for vi in poly.vertices]
        # Skip mask/glasses bones
        if any(any(g.group in skip_vgs and g.weight > 0.5 for g in v.groups) for v in verts):
            continue
        # Move MaskCollar_* spikes directly
        if any(any(g.group in collar_vgs and g.weight > 0.3 for g in v.groups) for v in verts):
            poly.material_index = collar_mat_idx
            moved += 1
            continue
        # Check neck/upper-chest black fur collar region: Z in [1.36, 1.59], |X| < 0.17
        cz = sum(v.co.z for v in verts) / len(verts)
        cx = sum(v.co.x for v in verts) / len(verts)
        if 1.36 <= cz <= 1.59 and abs(cx) < 0.17:
            # Sample UV color at polygon center
            u = sum(uv_layer.data[li].uv.x for li in poly.loop_indices) / len(poly.loop_indices)
            v = sum(uv_layer.data[li].uv.y for li in poly.loop_indices) / len(poly.loop_indices)
            # In Okarun_Turbo_01_diff.png: black/red collar is at U in [0.65, 1.0], Blender_V in [0.28, 0.62] (glTF_V in [0.38, 0.72])
            ix = max(0, min(w - 1, int(u * w)))
            iy = max(0, min(h - 1, int(v * h)))
            idx = (iy * w + ix) * 4
            r, g, b = px[idx], px[idx + 1], px[idx + 2]
            luma = 0.299 * r + 0.587 * g + 0.114 * b
            if luma < 0.30 and u > 0.60:
                poly.material_index = collar_mat_idx
                moved += 1

    mesh_obj.data.update()
    print(f"  Split {moved} black neck-collar polys into Okarun_Turbo_01_NeckCollar")


def export_patched_vrm(name):
    blend_path = os.path.join(VRM_DIR, f"{name}.blend")
    vrm_path = os.path.join(VRM_DIR, f"{name}.vrm")
    arm_obj = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for m in mesh_objs:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    res = bpy.ops.export_scene.vrm(
        filepath=vrm_path,
        armature_object_name=arm_obj.name,
        ignore_warning=True,
    )
    print(f"EXPORTED {name}.vrm: {res} ({os.path.getsize(vrm_path)/1024:.1f} KB)")


def rebuild_clean_half_mask(mesh_obj):
    """Replace #COMPASS's shifted Mask_half with a clean center-split copy of Mask_all (same side as original Mask_half, keeping both glasses lenses)."""
    vg_all1 = mesh_obj.vertex_groups.get("Mask_all_1")
    vg_all2 = mesh_obj.vertex_groups.get("Mask_all_2")
    vg_half1 = mesh_obj.vertex_groups.get("Mask_half_1")
    vg_half2 = mesh_obj.vertex_groups.get("Mask_half_2")
    if not vg_all1 or not vg_half1:
        return

    all_ids = {vg_all1.index} | ({vg_all2.index} if vg_all2 else set())
    half_ids = {vg_half1.index} | ({vg_half2.index} if vg_half2 else set())

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    dlayer = bm.verts.layers.deform.active
    if dlayer is None:
        bm.free()
        return

    # Determine which X side the original Mask_half sits on (excluding centered glasses frames)
    half_xs = []
    old_half_faces = []
    all_mask_faces = []
    for f in bm.faces:
        if all(any(g in half_ids and w > 0.5 for g, w in v[dlayer].items()) for v in f.verts):
            old_half_faces.append(f)
            cx = sum(v.co.x for v in f.verts) / len(f.verts)
            cz = sum(v.co.z for v in f.verts) / len(f.verts)
            if cz < 1.59:  # lower mask part (not centered glasses)
                half_xs.append(cx)
        elif all(any(g in all_ids and w > 0.5 for g, w in v[dlayer].items()) for v in f.verts):
            all_mask_faces.append(f)

    if not all_mask_faces:
        bm.free()
        return

    keep_pos_x = (sum(half_xs) / len(half_xs) > 0.0) if half_xs else False

    # Delete old shifted Mask_half faces
    if old_half_faces:
        bmesh.ops.delete(bm, geom=old_half_faces, context='FACES')

    # Duplicate Mask_all faces to form the clean split Mask_half
    res = bmesh.ops.duplicate(bm, geom=all_mask_faces)
    dup_faces = [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]
    dup_verts = [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]

    # Remap weights from Mask_all_1/2 -> Mask_half_1/2 on duplicated verts
    for v in dup_verts:
        dl = v[dlayer]
        w1 = dl.get(vg_all1.index, 0.0)
        w2 = dl.get(vg_all2.index, 0.0) if vg_all2 else 0.0
        if vg_all1.index in dl:
            del dl[vg_all1.index]
        if vg_all2 and vg_all2.index in dl:
            del dl[vg_all2.index]
        if w1 > 0.0:
            dl[vg_half1.index] = w1
        if w2 > 0.0 and vg_half2:
            dl[vg_half2.index] = w2

    # Keep BOTH glasses lenses (Z >= 1.585 and front of face Y < -0.095), and split the mask cleanly at X = 0
    drop_faces = []
    for f in dup_faces:
        cx = sum(v.co.x for v in f.verts) / len(f.verts)
        cy = sum(v.co.y for v in f.verts) / len(f.verts)
        cz = sum(v.co.z for v in f.verts) / len(f.verts)
        is_glasses = (cz >= 1.582 and cy < -0.092)
        if is_glasses:
            continue
        if keep_pos_x:
            if cx < -0.002:
                drop_faces.append(f)
        else:
            if cx > 0.002:
                drop_faces.append(f)

    if drop_faces:
        bmesh.ops.delete(bm, geom=drop_faces, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()
    kept = len(dup_faces) - len(drop_faces)
    print(f"  Rebuilt clean center-split Mask_half (keep_pos_x={keep_pos_x}, kept={kept} faces, dropped={len(drop_faces)})")


def remove_dissolve_polys(mesh_obj, label):
    dissolve_idx = {i for i, m in enumerate(mesh_obj.data.materials) if m and "dissolve" in m.name.lower()}
    if not dissolve_idx:
        return
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    del_f = [f for f in bm.faces if f.material_index in dissolve_idx]
    if del_f:
        bmesh.ops.delete(bm, geom=del_f, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bm.to_mesh(mesh_obj.data)
        mesh_obj.data.update()
        print(f"  Removed {len(del_f)} _Dissolve polys from {label}")
    bm.free()


# ============================================================
# Step 2: Patch Okarun_Turbo_00 (Outfit 1) — original jacket/collar untouched, clean Half Mask + MToon Backpack
# ============================================================
print("\n=== Patching Okarun_Turbo_00 ===")
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "Okarun_Turbo_00.blend"))
arm0 = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
mesh0 = [o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower()][0]
rebuild_clean_half_mask(mesh0)
graft_cat_backpack(mesh0, arm0, dy_offset=-0.095, dz_offset=-0.020)
add_collar(mesh0, "00")
export_patched_vrm("Okarun_Turbo_00")

# ============================================================
# Step 3: Patch Okarun_Turbo_01 (Outfit 2)
# ============================================================
print("\n=== Patching Okarun_Turbo_01 ===")
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "Okarun_Turbo_01.blend"))
arm1 = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
mesh1 = [o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower()][0]
# Keep Okarun_Turbo_01's exact seamless clavicle+neck geometry (zero hole!), split it into
# Okarun_Turbo_01_NeckCollar so the plugin swaps it to clean skin-matched MToon when Mask is Off!
split_turbo01_black_neck_collar(mesh1)
rebuild_clean_half_mask(mesh1)
sculpt_adams_apple_on_neck(mesh1)
graft_cat_backpack(mesh1, arm1, dy_offset=-0.140, dz_offset=-0.040)
export_patched_vrm("Okarun_Turbo_01")

# ============================================================
# Step 4: Patch Okarun_Turbo_02 (Outfit 3) — original hoodie/collar untouched, clean Half Mask
# ============================================================
print("\n=== Patching Okarun_Turbo_02 ===")
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "Okarun_Turbo_02.blend"))
arm2 = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
mesh2 = [o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower()][0]
rebuild_clean_half_mask(mesh2)
add_collar(mesh2, "02")
export_patched_vrm("Okarun_Turbo_02")
print("\nALL_TURBO_PATCHES_DONE")
