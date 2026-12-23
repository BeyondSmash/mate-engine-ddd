import json
import os
import sys
import numpy as np
import bpy
from mathutils import Vector


# Unity (x, y, z) -> Blender VRM 0.x (-x, -z, y)
def u2b(v):
    return Vector((-float(v[0]), -float(v[2]), float(v[1])))


HUMAN_BONE_MAP = {
    "hips": ["Character1_Hips"],
    "spine": ["Character1_Spine"],
    "chest": ["Character1_Spine1"],
    "upperChest": ["Character1_Spine2"],
    "neck": ["Character1_Neck"],
    "head": ["Character1_Head"],
    "leftShoulder": ["Character1_LeftShoulder"],
    "leftUpperArm": ["Character1_LeftArm"],
    "leftLowerArm": ["Character1_LeftForeArm"],
    "leftHand": ["Character1_LeftHand"],
    "rightShoulder": ["Character1_RightShoulder"],
    "rightUpperArm": ["Character1_RightArm"],
    "rightLowerArm": ["Character1_RightForeArm"],
    "rightHand": ["Character1_RightHand"],
    "leftUpperLeg": ["Character1_LeftUpLeg"],
    "leftLowerLeg": ["Character1_LeftLeg"],
    "leftFoot": ["Character1_LeftFoot"],
    "leftToes": ["Character1_LeftToeBase"],
    "rightUpperLeg": ["Character1_RightUpLeg"],
    "rightLowerLeg": ["Character1_RightLeg"],
    "rightFoot": ["Character1_RightFoot"],
    "rightToes": ["Character1_RightToeBase"],
    "leftThumbProximal": ["Character1_LeftHandThumb1"],
    "leftThumbIntermediate": ["Character1_LeftHandThumb2"],
    "leftThumbDistal": ["Character1_LeftHandThumb3"],
    "leftIndexProximal": ["Character1_LeftHandIndex1"],
    "leftIndexIntermediate": ["Character1_LeftHandIndex2"],
    "leftIndexDistal": ["Character1_LeftHandIndex3"],
    "leftMiddleProximal": ["Character1_LeftHandMiddle1"],
    "leftMiddleIntermediate": ["Character1_LeftHandMiddle2"],
    "leftMiddleDistal": ["Character1_LeftHandMiddle3"],
    "leftRingProximal": ["Character1_LeftHandRing1"],
    "leftRingIntermediate": ["Character1_LeftHandRing2"],
    "leftRingDistal": ["Character1_LeftHandRing3"],
    "leftLittleProximal": ["Character1_LeftHandPinky1"],
    "leftLittleIntermediate": ["Character1_LeftHandPinky2"],
    "leftLittleDistal": ["Character1_LeftHandPinky3"],
    "rightThumbProximal": ["Character1_RightHandThumb1"],
    "rightThumbIntermediate": ["Character1_RightHandThumb2"],
    "rightThumbDistal": ["Character1_RightHandThumb3"],
    "rightIndexProximal": ["Character1_RightHandIndex1"],
    "rightIndexIntermediate": ["Character1_RightHandIndex2"],
    "rightIndexDistal": ["Character1_RightHandIndex3"],
    "rightMiddleProximal": ["Character1_RightHandMiddle1"],
    "rightMiddleIntermediate": ["Character1_RightHandMiddle2"],
    "rightMiddleDistal": ["Character1_RightHandMiddle3"],
    "rightRingProximal": ["Character1_RightHandRing1"],
    "rightRingIntermediate": ["Character1_RightHandRing2"],
    "rightRingDistal": ["Character1_RightHandRing3"],
    "rightLittleProximal": ["Character1_RightHandPinky1"],
    "rightLittleIntermediate": ["Character1_RightHandPinky2"],
    "rightLittleDistal": ["Character1_RightHandPinky3"],
}

SPRING_KEYWORDS = (
    "hair", "ribbon", "earring", "skirt", "coat", "scarf", "tie",
    "wing", "tail", "sleeve", "collar", "cloth", "cape", "chain",
)

# #COMPASS 16-row facial atlas presets (offset_t = -row / 16.0)
# Note: Blink is handled separately via snappy 0.83-threshold closed-eye overlay Shape Key!
FACIAL_PRESETS = [
    ("Blink_L", "blink_l", 3,  None),
    ("Blink_R", "blink_r", 3,  None),
    ("Joy",     "joy",     11, 2),
    ("Fun",     "fun",     11, 3),
    ("Angry",   "angry",   4,  10),
    ("Sorrow",  "sorrow",  7,  5),
    ("A",       "a",       None, 2),
    ("I",       "i",       None, 3),
    ("U",       "u",       None, 13),
    ("E",       "e",       None, 6),
    ("O",       "o",       None, 4),
]


# TurboGranny_Cat uses Okarun's texture atlas which only has 8 cat eye rows (0..7) & 5 cat mouth rows (0..4)
CAT_FACIAL_PRESETS = [
    ("Blink_L", "blink_l", 2, None),
    ("Blink_R", "blink_r", 2, None),
    ("Joy",     "joy",     1, 1),
    ("Fun",     "fun",     3, 1),
    ("Angry",   "angry",   5, 3),
    ("Sorrow",  "sorrow",  7, 4),
    ("A",       "a",       None, 1),
    ("I",       "i",       None, 2),
    ("U",       "u",       None, 4),
    ("E",       "e",       None, 3),
    ("O",       "o",       None, 4),
]


def make_mtoon_material(name, tex_path, alpha_mode="OPAQUE"):
    mat = bpy.data.materials.new(name=name)
    mtoon = mat.vrm_addon_extension.mtoon1
    mtoon.enabled = True
    if tex_path and os.path.exists(tex_path):
        img = bpy.data.images.load(tex_path, check_existing=True)
        img.pack()
        mtoon.pbr_metallic_roughness.base_color_texture.index.source = img
        mtoon.extensions.vrmc_materials_mtoon.shade_multiply_texture.index.source = img
    mtoon.pbr_metallic_roughness.base_color_factor = (1.0, 1.0, 1.0, 1.0)
    mtoon.extensions.vrmc_materials_mtoon.shade_color_factor = (0.82, 0.80, 0.85)
    mtoon.extensions.vrmc_materials_mtoon.shading_shift_factor = -0.1
    mtoon.extensions.vrmc_materials_mtoon.shading_toony_factor = 0.85
    mtoon.alpha_mode = alpha_mode
    if alpha_mode == "MASK":
        mtoon.alpha_cutoff = 0.5
    mat.use_backface_culling = False
    return mat


def add_mesh_to_armature(arm_obj, extracted_dir, mesh_label=None):
    with open(os.path.join(extracted_dir, "meta.json"), "r", encoding="utf-8") as f:
        meta = json.load(f)
    data = np.load(os.path.join(extracted_dir, "mesh_data.npz"))

    verts_u = data["verts"]
    uv0 = data["uv0"]
    tris = data["tris"]
    tri_mat_indices = data["tri_mat_indices"]
    bone_indices = data["bone_indices"]
    bone_weights = data["bone_weights"]
    bones_meta = meta["bones"]

    obj_name = mesh_label or meta["go_name"]
    mesh_data = bpy.data.meshes.new(obj_name)
    mesh_obj = bpy.data.objects.new(obj_name, mesh_data)
    bpy.context.collection.objects.link(mesh_obj)

    b_verts = [(-float(v[0]), -float(v[2]), float(v[1])) for v in verts_u]
    b_faces = [(int(t[0]), int(t[2]), int(t[1])) for t in tris]

    mesh_data.from_pydata(b_verts, [], b_faces)
    mesh_data.update()
    mesh_data.polygons.foreach_set("use_smooth", [True] * len(mesh_data.polygons))

    uv_layer = mesh_data.uv_layers.new(name="UVMap")
    for poly in mesh_data.polygons:
        for loop_idx in poly.loop_indices:
            v_idx = mesh_data.loops[loop_idx].vertex_index
            uv_layer.data[loop_idx].uv = (float(uv0[v_idx][0]), float(uv0[v_idx][1]))

    # Create base materials
    base_mats = []
    for m_info in meta["materials"]:
        mname = m_info["name"]
        lname = mname.lower()
        if any(k in lname for k in ("translucent", "dissolve", "handl", "handr")):
            amode = "BLEND"
        elif any(k in lname for k in ("wing_a", "alpha", "cutout")):
            amode = "MASK"
        else:
            amode = "OPAQUE"
        mat = make_mtoon_material(f"{obj_name}_{mname}", m_info["main_tex"], alpha_mode=amode)
        mesh_data.materials.append(mat)
        base_mats.append((mat, m_info["main_tex"]))

    # Assign initial material indices
    for poly_i, mat_i in enumerate(tri_mat_indices):
        if poly_i < len(mesh_data.polygons) and mat_i < len(mesh_data.materials):
            mesh_data.polygons[poly_i].material_index = int(mat_i)

    # Detect #COMPASS 16-row facial atlas on material 0 (Eyes: u<0.25, v>0.935; Mouth: 0.25<=u<0.50, v>0.935)
    eye_polys = []
    mouth_polys = []
    for poly in mesh_data.polygons:
        if poly.material_index != 0:
            continue
        us = [uv_layer.data[li].uv[0] for li in poly.loop_indices]
        vs = [uv_layer.data[li].uv[1] for li in poly.loop_indices]
        cu = sum(us) / len(us)
        cv = sum(vs) / len(vs)
        if cv > 0.935:
            if 0.0 <= cu < 0.25:
                eye_polys.append(poly.index)
            elif 0.25 <= cu < 0.50:
                mouth_polys.append(poly.index)

    face_eye_mat = None
    face_mouth_mat = None
    blink_overlay_obj = None
    if len(eye_polys) >= 4 and base_mats and base_mats[0][1]:
        face_eye_mat = make_mtoon_material(f"{obj_name}_Face_Eyes", base_mats[0][1], alpha_mode="OPAQUE")
        eye_slot = len(mesh_data.materials)
        mesh_data.materials.append(face_eye_mat)
        for pi in eye_polys:
            mesh_data.polygons[pi].material_index = eye_slot

        # Build snappy-blink closed-eye overlay mesh with Shape Key:
        # Basis sits +2.5mm inside head (+Y in Blender VRM space); Blink key moves -3.0mm (-Y forward),
        # so it crosses in front of open eyes only at weight >= 0.83 (natural snappy blink, zero UV sliding!).
        used_v_set = set()
        for pi in eye_polys:
            for vi in mesh_data.polygons[pi].vertices:
                used_v_set.add(vi)
        old_to_new = {old_vi: new_vi for new_vi, old_vi in enumerate(sorted(used_v_set))}
        ov_verts_basis = []
        ov_verts_blink = []
        for old_vi in sorted(used_v_set):
            co = mesh_data.vertices[old_vi].co
            ov_verts_basis.append((co.x, co.y + 0.0025, co.z))
            ov_verts_blink.append((co.x, co.y - 0.0005, co.z))
        ov_faces = []
        ov_uvs = []
        for pi in eye_polys:
            poly = mesh_data.polygons[pi]
            ov_faces.append(tuple(old_to_new[vi] for vi in poly.vertices))
            for li in poly.loop_indices:
                u, v = uv_layer.data[li].uv
                ov_uvs.append((u, v - 2.0 / 16.0))  # Row 2 = closed eyes

        ov_mesh = bpy.data.meshes.new(f"{obj_name}_BlinkOverlay")
        blink_overlay_obj = bpy.data.objects.new(f"{obj_name}_BlinkOverlay", ov_mesh)
        bpy.context.collection.objects.link(blink_overlay_obj)
        ov_mesh.from_pydata(ov_verts_basis, [], ov_faces)
        ov_mesh.update()
        ov_mesh.polygons.foreach_set("use_smooth", [True] * len(ov_mesh.polygons))

        ov_uv_layer = ov_mesh.uv_layers.new(name="UVMap")
        for li, uv_val in enumerate(ov_uvs):
            ov_uv_layer.data[li].uv = uv_val

        ov_mat = make_mtoon_material(f"{obj_name}_Face_EyesClosed", base_mats[0][1], alpha_mode="OPAQUE")
        ov_mesh.materials.append(ov_mat)

        # Shape keys: Basis -> Blink
        sk_basis = blink_overlay_obj.shape_key_add(name="Basis", from_mix=False)
        sk_blink = blink_overlay_obj.shape_key_add(name="Blink", from_mix=False)
        for new_vi, bco in enumerate(ov_verts_blink):
            sk_blink.data[new_vi].co = Vector(bco)

        # Copy skin weights for overlay vertices
        arm_bone_names_ov = set(arm_obj.data.bones.keys())
        ov_vgroups = [blink_overlay_obj.vertex_groups.new(name=b["name"]) if b["name"] in arm_bone_names_ov else None for b in bones_meta]
        for old_vi, new_vi in old_to_new.items():
            for bi, bw in zip(bone_indices[old_vi], bone_weights[old_vi]):
                w = float(bw)
                if w > 1e-5 and 0 <= int(bi) < len(ov_vgroups) and ov_vgroups[int(bi)] is not None:
                    ov_vgroups[int(bi)].add([new_vi], w, "ADD")

        blink_overlay_obj.parent = arm_obj
        ov_mod = blink_overlay_obj.modifiers.new(name="Armature", type="ARMATURE")
        ov_mod.object = arm_obj

    if len(mouth_polys) >= 4 and base_mats and base_mats[0][1]:
        face_mouth_mat = make_mtoon_material(f"{obj_name}_Face_Mouth", base_mats[0][1], alpha_mode="OPAQUE")
        mouth_slot = len(mesh_data.materials)
        mesh_data.materials.append(face_mouth_mat)
        for pi in mouth_polys:
            mesh_data.polygons[pi].material_index = mouth_slot

    # Vertex groups (map bone names to armature bones)
    arm_bone_names = set(arm_obj.data.bones.keys())
    vgroups = []
    for b in bones_meta:
        bname = b["name"]
        if bname in arm_bone_names:
            vgroups.append(mesh_obj.vertex_groups.new(name=bname))
        else:
            vgroups.append(None)

    # For Momo Outfit 2 (red hoodie), smoothly blend lower front coat-hem vertices (Y < 0.87m) onto LeftUpLeg/RightUpLeg
    # (0% at waist Y=0.87m -> 52% at hem Y=0.70m) so the lower jacket drapes naturally over her lap when sitting
    # without folding into her stomach or clipping through her upper thighs!
    coat_l_front = {"Coat_LA1", "Coat_LA2", "Coat_LA3", "Coat_LB1", "Coat_LB2", "Coat_LB3", "Coat_LC1", "Coat_LC2", "Coat_LC3"}
    coat_r_front = {"Coat_RA1", "Coat_RA2", "Coat_RA3", "Coat_RB1", "Coat_RB2", "Coat_RB3", "Coat_RC1", "Coat_RC2", "Coat_RC3"}
    is_momo_01_mesh = "momo_outfit_01" in obj_name.lower()
    vg_l_leg = mesh_obj.vertex_groups.get("Character1_LeftUpLeg") if is_momo_01_mesh else None
    vg_r_leg = mesh_obj.vertex_groups.get("Character1_RightUpLeg") if is_momo_01_mesh else None

    for v_idx in range(len(verts_u)):
        idxs = bone_indices[v_idx]
        wts = bone_weights[v_idx]
        if is_momo_01_mesh and (vg_l_leg is not None or vg_r_leg is not None):
            vy = float(verts_u[v_idx][1])
            if vy < 0.87:
                is_lf = False
                is_rf = False
                for bi, bw in zip(idxs, wts):
                    if float(bw) > 0.05 and 0 <= int(bi) < len(bones_meta):
                        bn = bones_meta[int(bi)]["name"]
                        if bn in coat_l_front:
                            is_lf = True
                        elif bn in coat_r_front:
                            is_rf = True
                if is_lf or is_rf:
                    # Smooth ramp: 0% at Y=0.87m up to 52% at Y=0.68m
                    t_hem = max(0.0, min(1.0, (0.87 - vy) / 0.19))
                    t_hem = t_hem * t_hem * (3.0 - 2.0 * t_hem)
                    leg_w = 0.52 * t_hem
                    keep_scale = 1.0 - leg_w
                    for bi, bw in zip(idxs, wts):
                        w = float(bw) * keep_scale
                        if w > 1e-5 and 0 <= int(bi) < len(vgroups) and vgroups[int(bi)] is not None:
                            vgroups[int(bi)].add([v_idx], w, "ADD")
                    target_vg = vg_l_leg if is_lf else vg_r_leg
                    if target_vg is not None and leg_w > 1e-5:
                        target_vg.add([v_idx], leg_w, "ADD")
                    continue
        for bi, bw in zip(idxs, wts):
            w = float(bw)
            if w > 1e-5 and 0 <= int(bi) < len(vgroups) and vgroups[int(bi)] is not None:
                vgroups[int(bi)].add([v_idx], w, "ADD")

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj

    return mesh_obj, face_eye_mat, face_mouth_mat, blink_overlay_obj


def build_armature_from_metas(metas, title):
    # Merge all bones across metas (first occurrence wins for world_pos/parent)
    bone_dict = {}
    bone_order = []
    for meta in metas:
        for b in meta["bones"]:
            if b["name"] not in bone_dict:
                bone_dict[b["name"]] = b
                bone_order.append(b["name"])

    arm_data = bpy.data.armatures.new(f"{title}_Armature")
    arm_obj = bpy.data.objects.new(f"{title}_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones

    children_map = {}
    pos_map = {}
    for bname in bone_order:
        b = bone_dict[bname]
        pos_map[bname] = u2b(b["world_pos"])
        p = b["parent_name"]
        if p and p in bone_dict:
            children_map.setdefault(p, []).append(bname)

    created = {}
    for bname in bone_order:
        b = bone_dict[bname]
        eb = ebones.new(bname)
        head = pos_map[bname]
        eb.head = head
        kids = children_map.get(bname, [])
        tail = None
        if len(kids) == 1:
            cand = pos_map[kids[0]]
            if (cand - head).length > 0.005:
                tail = cand
        elif len(kids) > 1:
            for preferred in ("Spine", "Neck", "Head", "Middle", "Leg", "Arm", "ForeArm", "Hand", "Foot", "Toe"):
                for k in kids:
                    if preferred in k and (pos_map[k] - head).length > 0.005:
                        tail = pos_map[k]
                        break
                if tail is not None:
                    break
            if tail is None:
                avg = sum((pos_map[k] for k in kids), Vector((0, 0, 0))) / len(kids)
                if (avg - head).length > 0.005:
                    tail = avg
        if tail is None:
            p = b["parent_name"]
            if p and p in pos_map:
                d = head - pos_map[p]
                tail = head + (d.normalized() * 0.05 if d.length > 0.005 else Vector((0, 0, 0.05)))
            else:
                tail = head + Vector((0, 0, 0.08))
        eb.tail = tail
        created[bname] = eb

    for bname in bone_order:
        p = bone_dict[bname]["parent_name"]
        if p and p in created and bname in created and p != bname:
            created[bname].parent = created[p]

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def add_vrm_colliders(arm_obj, vrm0):
    collider_specs = [
        ("Character1_Head",       0.10, (0.0, 0.0, 0.07)),
        ("Character1_Spine2",     0.12, (0.0, 0.0, 0.04)),
        ("Character1_Hips",       0.13, (0.0, 0.0, 0.0)),
        ("Character1_LeftUpLeg",  0.075, (0.0, 0.0, -0.08)),
        ("Character1_RightUpLeg", 0.075, (0.0, 0.0, -0.08)),
    ]
    existing = set(arm_obj.data.bones.keys())
    cgroups = []
    for bname, radius, offset in collider_specs:
        if bname not in existing:
            continue
        cg = vrm0.secondary_animation.collider_groups.add()
        cg.node.bone_name = bname
        col = cg.colliders.add()
        empty = bpy.data.objects.new(f"Collider_{bname}", None)
        empty.empty_display_type = "SPHERE"
        empty.empty_display_size = radius
        bpy.context.collection.objects.link(empty)
        empty.parent = arm_obj
        empty.parent_type = "BONE"
        empty.parent_bone = bname
        empty.location = Vector(offset)
        col.bpy_object = empty
        cgroups.append(cg)
    return cgroups


def build_vrm(extracted_specs, out_vrm_path, title="Character", author="COMPASS_Dandadan"):
    """
    extracted_specs: list of (extracted_dir, mesh_label)
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.preferences.addon_enable(module="bl_ext.user_default.vrm")

    # Standard color management (anime textures stay crisp and accurate)
    scene = bpy.context.scene
    scene.display_settings.display_device = "sRGB"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0

    metas = []
    for ed, _ in extracted_specs:
        with open(os.path.join(ed, "meta.json"), "r", encoding="utf-8") as f:
            metas.append(json.load(f))

    arm_obj = build_armature_from_metas(metas, title)
    arm_data = arm_obj.data

    mesh_objs = []
    eye_mats = []
    mouth_mats = []
    blink_overlays = []
    for ed, label in extracted_specs:
        mobj, emat, mmat, bov = add_mesh_to_armature(arm_obj, ed, label)
        mesh_objs.append(mobj)
        if bov:
            mesh_objs.append(bov)
            blink_overlays.append(bov)
        if emat:
            eye_mats.append(emat)
        if mmat:
            mouth_mats.append(mmat)

    # Configure VRM 0.x
    vrm_ext = arm_data.vrm_addon_extension
    vrm_ext.spec_version = "0.0"
    vrm0 = vrm_ext.vrm0
    vrm0.meta.title = title
    vrm0.meta.version = "1.0"
    vrm0.meta.author = author
    vrm0.meta.allowed_user_name = "OnlyAuthor"

    existing_bone_names = set(arm_data.bones.keys())
    vrm0.humanoid.fixup_human_bones(arm_obj)
    assigned = 0
    for hb in vrm0.humanoid.human_bones:
        for cand in HUMAN_BONE_MAP.get(hb.bone, []):
            if cand in existing_bone_names:
                hb.node.bone_name = cand
                assigned += 1
                break

    if "Character1_Head" in existing_bone_names:
        vrm0.first_person.first_person_bone.bone_name = "Character1_Head"

    # Snappy Blink via 0.83-threshold closed-eye overlay Shape Key (is_binary = False)
    if blink_overlays:
        bsg_blink = vrm0.blend_shape_master.blend_shape_groups.add()
        bsg_blink.name = "Blink"
        bsg_blink.preset_name = "blink"
        bsg_blink.is_binary = False
        for bov in blink_overlays:
            bind = bsg_blink.binds.add()
            bind.mesh.bpy_object = bov
            bind.index = "Blink"
            bind.weight = 1.0
        print(f"  Wired snappy Blink shape-key overlay ({len(blink_overlays)} mesh(es))")

    # Facial UV Spritesheet BlendShapeGroups
    if eye_mats or mouth_mats:
        presets_to_use = CAT_FACIAL_PRESETS if "turbogranny_cat" in title.lower() else FACIAL_PRESETS
        for disp_name, preset, eye_row, mouth_row in presets_to_use:
            bsg = vrm0.blend_shape_master.blend_shape_groups.add()
            bsg.name = disp_name
            bsg.preset_name = preset
            bsg.is_binary = True
            if eye_row is not None:
                for em in eye_mats:
                    mv = bsg.material_values.add()
                    mv.material = em
                    mv.property_name = "_MainTex_ST"
                    mv.target_value_tiling_s = 1.0
                    mv.target_value_tiling_t = 1.0
                    mv.target_value_offset_s = 0.0
                    mv.target_value_offset_t = -float(eye_row) / 16.0
            if mouth_row is not None:
                for mm in mouth_mats:
                    mv = bsg.material_values.add()
                    mv.material = mm
                    mv.property_name = "_MainTex_ST"
                    mv.target_value_tiling_s = 1.0
                    mv.target_value_tiling_t = 1.0
                    mv.target_value_offset_s = 0.0
                    mv.target_value_offset_t = -float(mouth_row) / 16.0
        print(f"  Wired {len(FACIAL_PRESETS)} VRM facial UV expressions (eyes={len(eye_mats)}, mouths={len(mouth_mats)})")

    # VRM Colliders + Spring Bones
    cgroups = add_vrm_colliders(arm_obj, vrm0)
    thigh_bound_coat = {"coat_la1", "coat_lb1", "coat_lc1", "coat_ra1", "coat_rb1", "coat_rc1"}
    is_momo_01 = "momo_ayase_01" in title.lower() or "momo_ayase_alloutfits" in title.lower()
    spring_roots = []
    for b in arm_data.bones:
        lname = b.name.lower()
        if is_momo_01 and lname in thigh_bound_coat:
            continue
        if any(k in lname for k in SPRING_KEYWORDS):
            pname = b.parent.name.lower() if b.parent else ""
            if not any(k in pname for k in SPRING_KEYWORDS):
                if len(b.children) > 0:
                    spring_roots.append(b.name)
    if spring_roots:
        bg = vrm0.secondary_animation.bone_groups.add()
        bg.comment = "HairAndAccessories"
        bg.stiffiness = 1.2
        bg.gravity_power = 0.25
        bg.drag_force = 0.45
        bg.hit_radius = 0.02
        for sr in spring_roots:
            entry = bg.bones.add()
            entry.bone_name = sr
        for cg in cgroups:
            cg_ref = bg.collider_groups.add()
            cg_ref.collider_group_name = cg.name
        print(f"  Added {len(spring_roots)} spring bone chains + {len(cgroups)} body colliders")

    try:
        errs = vrm0.humanoid.error_messages()
    except TypeError:
        errs = vrm0.humanoid.error_messages(arm_obj)
    print(f"  Humanoid bones={assigned}, errors={len(errs)}: {errs}")

    # Save .blend
    blend_path = os.path.splitext(out_vrm_path)[0] + ".blend"
    os.makedirs(os.path.dirname(out_vrm_path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Export VRM 0.x
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for mobj in mesh_objs:
        mobj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    res = bpy.ops.export_scene.vrm(
        filepath=out_vrm_path,
        armature_object_name=arm_obj.name,
        ignore_warning=True,
    )
    print(f"  Exported VRM: {res} -> {os.path.basename(out_vrm_path)} ({os.path.getsize(out_vrm_path)/1024:.1f} KB)")

    # Quick front preview render (only show first mesh if multi-outfit pack)
    if len(mesh_objs) > 1:
        for mobj in mesh_objs[1:]:
            mobj.hide_render = True
    preview_path = os.path.splitext(out_vrm_path)[0] + "_preview.png"
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "FLAT"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = 480
    scene.render.resolution_y = 720
    scene.render.film_transparent = True
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, -2.7, 0.85)
    cam_obj.rotation_euler = (1.5708, 0.0, 0.0)
    scene.camera = cam_obj
    scene.render.filepath = preview_path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    # Usage: -- <spec1=dir:label> [spec2=dir:label ...] --out <out.vrm> --title <title>
    argv = sys.argv[sys.argv.index("--") + 1:]
    specs = []
    out_vrm = None
    title = "Character"
    i = 0
    while i < len(argv):
        if argv[i] == "--out":
            out_vrm = argv[i + 1]
            i += 2
        elif argv[i] == "--title":
            title = argv[i + 1]
            i += 2
        else:
            if "::" in argv[i]:
                d, lbl = argv[i].split("::", 1)
            else:
                d, lbl = argv[i], None
            specs.append((d, lbl))
            i += 1
    build_vrm(specs, out_vrm, title=title)
