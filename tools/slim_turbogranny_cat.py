import os
import bpy
import bmesh
from mathutils import Vector

VRM_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output"
BACKUP_DIR = r"C:\Users\Beyon\.t3\userdata\providers\antigravity\ac0a3dfd6dddb20962cecff6ee5fe65e19d3923be20e52c5ab52ff877f7e4c32\antigravity-acp\brain\0fbf3f97-3577-4442-a24a-e2945652a4ae\scratch\vrm_backups"

# Start from the original crisp-textured, seamlessly-rigged TurboGranny_Cat.blend
bpy.ops.wm.open_mainfile(filepath=os.path.join(BACKUP_DIR, "TurboGranny_Cat.blend"))
arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
meshes = [o for o in bpy.data.objects if o.type == "MESH"]

def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)

def head_islands(obj):
    # The jaw reaches .261, below the upper edge of the arms (.286).
    # Follow the original mesh edges from above the collar before scaling.
    links = [[] for _ in obj.data.vertices]
    for a, b in (e.vertices for e in obj.data.edges):
        links[a].append(b)
        links[b].append(a)
    head = {v.index for v in obj.data.vertices if v.co.z > .305}
    stack = list(head)
    while stack:
        for i in links[stack.pop()]:
            if i not in head:
                head.add(i)
                stack.append(i)
    return head


head_indices = {obj.name: head_islands(obj) for obj in meshes}


def reshape_point(p, rigid_head=False):
    """Smoothly reshape original TurboGranny_Cat (H=0.580) to cute, compact slim proportions:
    - Zero Z-slope kink or width step at the bottom of the torso (keeps her belly/bottom 100% round!)
    - Compact slim torso with arms lowered cleanly below the collar (zero shoulder-into-face!)
    - Crisp proportional head (100% rigid Head bone weights)
    """
    x, y, z = p.x, p.y, p.z
    if not rigid_head and z <= 0.305:
        # Uniform smooth Z across legs + round belly (zero angular crease at z=0.115!)
        nz = z
        t = z / 0.305
        st = smoothstep(t)
        # Uniformly slim legs & round belly: 0.72 at feet -> 0.74 at mid-belly -> 0.72 at neck
        sx = 0.72 + 0.02 * (4.0 * t * (1.0 - t))
        sy = 0.73 + 0.02 * (4.0 * t * (1.0 - t))
        # Blend into the arm scale instead of introducing a vertical step
        # through the lower belly at |x|=.095, z=.145.
        arm = smoothstep((abs(x)-.080)/.040) * smoothstep((z-.17)/.045)
        if arm:
            sign = 1.0 if x >= 0.0 else -1.0
            nx = sign * (.095*sx + (abs(x)-.095)*1.12)
            return Vector((x*sx + arm*(nx-x*sx), y*(sy+arm*(.80-sy)), nz-.026*arm))
    else:
        t = (z - 0.305) / (0.580 - 0.305)
        nz = 0.305 + t * (0.545 - 0.305)
        sx, sy = 0.85, 0.85
    return Vector((x * sx, y * sy, nz))

# Apply identical smooth deformation to ALL meshes (including ALL shape keys so BlinkOverlay stays hidden inside the head at Basis and aligns 100% with the reshaped eyes on Blink!)
for mobj in meshes:
    if mobj.data.shape_keys and mobj.data.shape_keys.key_blocks:
        for kb in mobj.data.shape_keys.key_blocks:
            for i, pt in enumerate(kb.data):
                pt.co = reshape_point(pt.co, i in head_indices[mobj.name])
    for v in mobj.data.vertices:
        v.co = reshape_point(v.co, v.index in head_indices[mobj.name])
    mobj.data.update()

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
for eb in arm.data.edit_bones:
    eb.head = reshape_point(eb.head)
    eb.tail = reshape_point(eb.tail)
# Seat arm pivots dead-center inside the actual arm mesh (avg z=0.228, y=0.023) in a straight horizontal T-pose!
# Connect ForeArm -> Arm and Hand -> ForeArm so elbow/wrist never detach or tear during posing!
for side, sx in (("Left", 1.0), ("Right", -1.0)):
    b_arm = arm.data.edit_bones.get(f"Character1_{side}Arm")
    b_fore = arm.data.edit_bones.get(f"Character1_{side}ForeArm")
    b_hand = arm.data.edit_bones.get(f"Character1_{side}Hand")
    if b_arm:
        b_arm.head = Vector((sx * 0.068, 0.023, 0.228))
        b_arm.tail = Vector((sx * 0.112, 0.023, 0.228))
        b_arm.roll = 0.0
    if b_fore:
        b_fore.head = Vector((sx * 0.112, 0.023, 0.228))
        b_fore.tail = Vector((sx * 0.148, 0.023, 0.228))
        b_fore.use_connect = True
        b_fore.roll = 0.0
    if b_hand:
        b_hand.head = Vector((sx * 0.148, 0.023, 0.228))
        b_hand.tail = Vector((sx * 0.185, 0.023, 0.228))
        b_hand.use_connect = True
        b_hand.roll = 0.0

# Add dedicated Cat_Bell and Cat_Coin bones under Character1_Spine1 for posing & colliders!
sp1_eb = arm.data.edit_bones.get("Character1_Spine1")
for bname, head_pt, tail_pt in (
    ("Cat_Bell", Vector((0.0, -0.042, 0.276)), Vector((0.0, -0.052, 0.238))),
    ("Cat_Coin", Vector((0.0, -0.028, 0.246)), Vector((0.0, -0.025, 0.095))),
):
    eb = arm.data.edit_bones.get(bname) or arm.data.edit_bones.new(bname)
    eb.parent = sp1_eb
    eb.use_connect = False
    eb.head = head_pt
    eb.tail = tail_pt
    eb.roll = 0.0

bpy.ops.object.mode_set(mode="OBJECT")

# Keep the full skull and face rigid, including the jaw below the collar.
for mobj in meshes:
    l_arm_ids = {vg.index for vg in mobj.vertex_groups if any(k in vg.name for k in ("LeftArm", "LeftForeArm", "LeftHand"))}
    r_arm_ids = {vg.index for vg in mobj.vertex_groups if any(k in vg.name for k in ("RightArm", "RightForeArm", "RightHand"))}
    head_vg = mobj.vertex_groups.get("Character1_Head")
    neck_vg = mobj.vertex_groups.get("Character1_Neck")
    sp1 = mobj.vertex_groups.get("Character1_Spine1")
    l_arm_vg = mobj.vertex_groups.get("Character1_LeftArm")
    l_fore_vg = mobj.vertex_groups.get("Character1_LeftForeArm")
    l_hand_vg = mobj.vertex_groups.get("Character1_LeftHand")
    r_arm_vg = mobj.vertex_groups.get("Character1_RightArm")
    r_fore_vg = mobj.vertex_groups.get("Character1_RightForeArm")
    r_hand_vg = mobj.vertex_groups.get("Character1_RightHand")
    neck_head_ids = {vg.index for vg in (head_vg, neck_vg) if vg is not None}

    for vi, v in enumerate(mobj.data.vertices):
        ax = abs(v.co.x)
        z = v.co.z
        if vi in head_indices[mobj.name]:
            assert head_vg is not None
            for group_index in [g.group for g in v.groups]:
                mobj.vertex_groups[group_index].remove([vi])
            head_vg.add([vi], 1.0, 'REPLACE')
            continue

        # Keep the red collar, green bib, bell, and upper torso 100% attached to Spine1 (never pulled by Neck/Head!)
        if sp1 and neck_head_ids:
            rem_nh = 0.0
            for g in list(v.groups):
                if g.group in neck_head_ids:
                    rem_nh += g.weight
                    mobj.vertex_groups[g.group].remove([vi])
            if rem_nh > 0.0:
                sp1.add([vi], rem_nh, 'ADD')

        # 2. Smooth C1 shoulder -> upper arm -> forearm -> paw weight falloff ONLY on actual arm/paw islands
        # (NEVER weight torso/armpit vertices to the arm bones!)
    # Identify connected arm/paw islands vs torso island on this mesh
    bm_a = bmesh.new()
    bm_a.from_mesh(mobj.data)
    bm_a.verts.ensure_lookup_table()
    vis_a = set()
    arm_island_verts = set()
    torso_island_verts = set()
    for bv in bm_a.verts:
        if bv.index in vis_a:
            continue
        comp = []
        st = [bv]
        vis_a.add(bv.index)
        while st:
            cur = st.pop()
            comp.append(cur)
            for e in cur.link_edges:
                nb = e.other_vert(cur)
                if nb.index not in vis_a:
                    vis_a.add(nb.index)
                    st.append(nb)
        xs = [c.co.x for c in comp]
        zs = [c.co.z for c in comp]
        if len(comp) > 1000:
            torso_island_verts.update(c.index for c in comp)
        elif (max(xs) > 0.12 or min(xs) < -0.12) and min(zs) >= 0.16 and max(zs) <= 0.29:
            arm_island_verts.update(c.index for c in comp)
    bm_a.free()

    if sp1:
        # Strip ALL arm weights from torso vertices so arms NEVER pull under the armpit!
        for vi in torso_island_verts:
            v = mobj.data.vertices[vi]
            rem = 0.0
            for g in list(v.groups):
                if g.group in l_arm_ids or g.group in r_arm_ids:
                    rem += g.weight
                    mobj.vertex_groups[g.group].remove([vi])
            if rem > 0.0:
                sp1.add([vi], rem, 'ADD')

        # Smoothly weight ONLY the arm & paw islands from shoulder socket -> paw
        for vi in arm_island_verts:
            v = mobj.data.vertices[vi]
            ax = abs(v.co.x)
            is_left = v.co.x >= 0.0
            arm_ids = l_arm_ids if is_left else r_arm_ids
            u_vg = l_arm_vg if is_left else r_arm_vg
            f_vg = l_fore_vg if is_left else r_fore_vg
            h_vg = l_hand_vg if is_left else r_hand_vg
            if u_vg and f_vg and h_vg:
                for g in list(v.groups):
                    mobj.vertex_groups[g.group].remove([vi])
                if ax < 0.088:
                    t_a = smoothstep((ax - 0.052) / (0.088 - 0.052))
                    if t_a < 1.0:
                        sp1.add([vi], 1.0 - t_a, 'REPLACE')
                    if t_a > 0.0:
                        u_vg.add([vi], t_a, 'REPLACE')
                elif ax < 0.134:
                    t_f = smoothstep((ax - 0.094) / (0.134 - 0.094))
                    if t_f < 1.0:
                        u_vg.add([vi], 1.0 - t_f, 'REPLACE')
                    if t_f > 0.0:
                        f_vg.add([vi], t_f, 'REPLACE')
                elif ax < 0.158:
                    t_h = smoothstep((ax - 0.134) / (0.158 - 0.134))
                    if t_h < 1.0:
                        f_vg.add([vi], 1.0 - t_h, 'REPLACE')
                    if t_h > 0.0:
                        h_vg.add([vi], t_h, 'REPLACE')
                else:
                    h_vg.add([vi], 1.0, 'REPLACE')

def round_belly(obj):
    # Work only on the continuous torso island containing the lowest midline
    # point. Legs, coin, tail, face and their separate UVs must stay unchanged.
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    seed = min(bm.verts, key=lambda v: (v.co - Vector((0,.058,.061))).length)
    assert (seed.co - Vector((0,.058,.061))).length < .004
    torso = set()
    stack = [seed]
    while stack:
        v = stack.pop()
        if v in torso:
            continue
        torso.add(v)
        stack.extend(e.other_vert(v) for e in v.link_edges)
    assert 150 < len(torso) < 250
    edges = {e for v in torso for e in v.link_edges if min(p.co.z for p in e.verts) < .18}
    for v in bm.verts: v.tag = v not in torso
    bmesh.ops.subdivide_edges(bm, edges=list(edges), cuts=3, use_grid_fill=True)
    dl = bm.verts.layers.deform.active
    hip = obj.vertex_groups['Character1_Hips'].index
    spine = obj.vertex_groups['Character1_Spine'].index
    center = Vector((0,.054,.145))
    radii = Vector((.080,.070,.084))
    for v in bm.verts:
        if v.tag or v.co.z >= .193:
            continue
        z = v.co.z
        d = v.co-center
        r = sum((d[i]/radii[i])**2 for i in range(3))**.5
        v.co = v.co.lerp(center+d/r, 1-smoothstep((z-.145)/.048))
        # A single smooth weight field on both sides of every UV seam.
        w = smoothstep((v.co.z-.112)/.065)
        v[dl].clear()
        if w < 1: v[dl][hip] = 1-w
        if w > 0: v[dl][spine] = w
    assert min(v.co.z for v in bm.verts) < .005, "Paws changed"
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def brighten_body_fur(obj):
    # Match body white-fur brightness (~0.733 in #COMPASS texture) to head white-fur (~0.820)
    # and soften MToon shade band so her round belly never looks dimmer than her head!
    import numpy as np
    img = bpy.data.images.get("ch_sprinter_29_03_T.png") or next((i for i in bpy.data.images if i.size[0] >= 512), None)
    if img is not None:
        W, H = img.size
        px = np.array(img.pixels[:], dtype=np.float32).reshape((H, W, 4))
        uv = obj.data.uv_layers.active.data
        mask = np.zeros((H, W), dtype=bool)
        # The underside of the jaw also reaches below 30 cm. Exclude its entire island.
        head = head_islands(obj)
        for p in obj.data.polygons:
            if p.material_index != 0:
                continue
            if p.center.z >= 0.30 or any(i in head for i in p.vertices):
                continue
            us = [uv[li].uv.x for li in p.loop_indices]
            vs = [uv[li].uv.y for li in p.loop_indices]
            x0 = max(0, int(min(us) * W) - 2)
            x1 = min(W - 1, int(max(us) * W) + 2)
            y0 = max(0, int(min(vs) * H) - 2)
            y1 = min(H - 1, int(max(vs) * H) + 2)
            mask[y0:y1 + 1, x0:x1 + 1] = True
        # Only lift neutral white/gray fur pixels inside body UVs (skip gold coin, red collar/ears, green bib)
        rgb = px[:, :, :3]
        cmin = rgb.min(axis=2)
        cmax = rgb.max(axis=2)
        white_fur = mask & (cmin > 0.42) & ((cmax - cmin) < 0.14)
        # Smoothly lift from ~0.733 toward ~0.835 without clipping
        px[white_fur, :3] = np.clip(px[white_fur, :3] * 1.13 + 0.015, 0.0, 0.96)
        img.pixels.foreach_set(px.ravel())
        img.pack()
        print(f"BRIGHTENED_BODY_FUR: {int(white_fur.sum())} px")

    for mat in obj.data.materials:
        ext = getattr(mat, "vrm_addon_extension", None)
        mtoon = getattr(ext, "mtoon1", None) if ext else None
        if mtoon is not None:
            m = mtoon.extensions.vrmc_materials_mtoon
            m.shade_color_factor = (0.90, 0.89, 0.92)
            m.shading_shift_factor = -0.22


body = max(meshes, key=lambda obj: len(obj.data.vertices))
assert sum(body.data.vertices[i].co.z < .302 for i in head_indices[body.name]) > 0
round_belly(body)

# Assign connected Bell & Coin mesh islands 100% rigidly to Cat_Bell and Cat_Coin!
def assign_bell_and_coin_bones(obj, arm_obj):
    bell_vg = obj.vertex_groups.get("Cat_Bell") or obj.vertex_groups.new(name="Cat_Bell")
    coin_vg = obj.vertex_groups.get("Cat_Coin") or obj.vertex_groups.new(name="Cat_Coin")
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    visited = set()
    bell_verts, coin_verts = [], []
    for v in bm.verts:
        if v.index in visited:
            continue
        comp = []
        stack = [v]
        visited.add(v.index)
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.link_edges:
                nb = e.other_vert(cur)
                if nb.index not in visited:
                    visited.add(nb.index)
                    stack.append(nb)
        xs = [c.co.x for c in comp]
        ys = [c.co.y for c in comp]
        zs = [c.co.z for c in comp]
        # Bell islands: small cluster in front of collar (|x| <= 0.025, y < -0.028, z in [0.225, 0.288])
        if min(xs) >= -0.025 and max(xs) <= 0.025 and max(ys) <= -0.028 and min(zs) >= 0.225 and max(zs) <= 0.288:
            bell_verts.extend(c.index for c in comp)
        # Coin islands: oval front/back/rim on chest (|x| <= 0.055, y <= 0.002, z in [0.075, 0.252], height > 0.10)
        elif min(xs) >= -0.055 and max(xs) <= 0.055 and max(ys) <= 0.002 and min(zs) >= 0.075 and max(zs) <= 0.252 and (max(zs) - min(zs)) > 0.10:
            coin_verts.extend(c.index for c in comp)
    bm.free()
    for vi in bell_verts:
        for g in list(obj.data.vertices[vi].groups):
            obj.vertex_groups[g.group].remove([vi])
        bell_vg.add([vi], 1.0, 'REPLACE')
    for vi in coin_verts:
        for g in list(obj.data.vertices[vi].groups):
            obj.vertex_groups[g.group].remove([vi])
        coin_vg.add([vi], 1.0, 'REPLACE')
    print(f"RIGGED_BELL_AND_COIN: bell={len(bell_verts)} verts, coin={len(coin_verts)} verts")

    # Transfer exact nearest-torso weights onto the green bib islands (z in [0.200, 0.268], y in [-0.025, 0.012], |x| <= 0.055)
    # so the bib moves 100% in lockstep with the chest underneath it (zero gap when Spine/Spine1 bends!)
    from mathutils.kdtree import KDTree
    bm2 = bmesh.new()
    bm2.from_mesh(obj.data)
    bm2.verts.ensure_lookup_table()
    vis2 = set()
    torso_verts, bib_verts = [], []
    for v in bm2.verts:
        if v.index in vis2:
            continue
        comp = []
        st = [v]
        vis2.add(v.index)
        while st:
            cur = st.pop()
            comp.append(cur)
            for e in cur.link_edges:
                nb = e.other_vert(cur)
                if nb.index not in vis2:
                    vis2.add(nb.index)
                    st.append(nb)
        xs = [c.co.x for c in comp]
        ys = [c.co.y for c in comp]
        zs = [c.co.z for c in comp]
        if len(comp) > 1000:
            torso_verts.extend(c.index for c in comp)
        elif 10 <= len(comp) <= 40 and min(xs) >= -0.055 and max(xs) <= 0.055 and min(ys) >= -0.026 and max(ys) <= 0.012 and min(zs) >= 0.200 and max(zs) <= 0.268:
            bib_verts.extend(c.index for c in comp)
    bm2.free()
    if torso_verts and bib_verts:
        kd = KDTree(len(torso_verts))
        for k_i, tvi in enumerate(torso_verts):
            kd.insert(obj.data.vertices[tvi].co, k_i)
        kd.balance()
        for bvi in bib_verts:
            _, k_i, _ = kd.find(obj.data.vertices[bvi].co)
            src_vi = torso_verts[k_i]
            for g in list(obj.data.vertices[bvi].groups):
                obj.vertex_groups[g.group].remove([bvi])
            for g in obj.data.vertices[src_vi].groups:
                obj.vertex_groups[g.group].add([bvi], g.weight, 'REPLACE')
        print(f"TRANSFERRED_BIB_WEIGHTS: {len(bib_verts)} bib verts matched to torso")

    # Add VRM0 secondary_animation torso colliders for Cat_Bell & Cat_Coin
    try:
        sec = arm_obj.data.vrm_addon_extension.vrm0.secondary_animation
        # Remove any previous Cat_Bell / Cat_Coin collider groups if re-running
        cg_belly = sec.collider_groups.add()
        cg_belly.node.bone_name = "Character1_Spine"
        c1 = cg_belly.colliders.add()
        c1.offset = (0.0, 0.032, 0.005)
        c1.radius = 0.068
        cg_chest = sec.collider_groups.add()
        cg_chest.node.bone_name = "Character1_Spine1"
        c2 = cg_chest.colliders.add()
        c2.offset = (0.0, 0.015, 0.010)
        c2.radius = 0.055
        print("ADDED_TORSO_COLLIDERS")
    except Exception as ex:
        print(f"COLLIDER_WARN: {ex}")

assign_bell_and_coin_bones(body, arm)
brighten_body_fur(body)
for obj in meshes:
    for i in head_islands(obj):
        weights = obj.data.vertices[i].groups
        assert len(weights) == 1 and weights[0].weight == 1.0
        assert obj.vertex_groups[weights[0].group].name == "Character1_Head"

# Save & export VRM 0.x
blend_out = os.path.join(VRM_DIR, "TurboGranny_Cat.blend")
vrm_out = os.path.join(VRM_DIR, "TurboGranny_Cat.vrm")
bpy.ops.wm.save_as_mainfile(filepath=blend_out)

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
for mobj in meshes:
    mobj.select_set(True)
bpy.context.view_layer.objects.active = arm

res = bpy.ops.export_scene.vrm(
    filepath=vrm_out,
    armature_object_name=arm.name,
    ignore_warning=True,
)
print(f"EXPORTED_RESHAPED_TG_CAT: {res} ({os.path.getsize(vrm_out)/1024:.1f} KB)")

# Render crisp updated preview (hide BlinkOverlay so preview shows open eyes cleanly)
for mobj in meshes:
    if "blink" in mobj.name.lower():
        mobj.hide_render = True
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
cam_obj.location = (0.0, -1.25, 0.30)
cam_obj.rotation_euler = (1.5708, 0.0, 0.0)
scene.camera = cam_obj
scene.render.filepath = os.path.join(VRM_DIR, "TurboGranny_Cat_preview.png")
bpy.ops.render.render(write_still=True)
print("RENDERED_RESHAPED_TG_PREVIEW")
