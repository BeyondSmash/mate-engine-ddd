import json
import os
import shutil
from collections import defaultdict, deque
import numpy as np

ROOT = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
SRC_DIR = os.path.join(ROOT, "vrm_work", "Okarun_Turbo_02")
OUT_DIR = os.path.join(ROOT, "vrm_work", "TurboGranny_Cat")
TARGET_HEIGHT = 0.72  # Comfortable chibi height in meters for MateEngineX


def rot_matrix_from_a_to_b(a, b):
    """Rodrigues rotation matrix mapping unit vector a -> unit vector b."""
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    v = np.cross(a, b)
    c = float(np.dot(a, b))
    s = float(np.linalg.norm(v))
    if s < 1e-6:
        return np.eye(3) if c > 0 else -np.eye(3)
    vx = np.array([
        [0.0, -v[2], v[1]],
        [v[2], 0.0, -v[0]],
        [-v[1], v[0], 0.0],
    ], dtype=np.float64)
    return np.eye(3) + vx + (vx @ vx) * ((1.0 - c) / (s * s))


def find_components(n_verts, tris):
    adj = defaultdict(set)
    for a, b, c in tris:
        adj[int(a)].update((int(b), int(c)))
        adj[int(b)].update((int(a), int(c)))
        adj[int(c)].update((int(a), int(b)))
    vis = set()
    comps = []
    for i in range(n_verts):
        if i not in vis:
            q = deque([i])
            vis.add(i)
            comp = []
            while q:
                u = q.popleft()
                comp.append(u)
                for w in adj[u]:
                    if w not in vis:
                        vis.add(w)
                        q.append(w)
            comps.append(np.array(comp, dtype=np.int32))
    return comps


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    tex_out = os.path.join(OUT_DIR, "textures")
    os.makedirs(tex_out, exist_ok=True)

    with open(os.path.join(SRC_DIR, "meta.json"), "r", encoding="utf-8") as f:
        meta = json.load(f)
    data = np.load(os.path.join(SRC_DIR, "mesh_data.npz"))

    verts = data["verts"]
    normals = data["normals"]
    uv0 = data["uv0"]
    tris = data["tris"]
    tri_mat_indices = data["tri_mat_indices"]
    bone_indices = data["bone_indices"]
    bone_weights = data["bone_weights"]

    cat_bone_ids = {b["index"] for b in meta["bones"] if "cat" in b["name"].lower()}
    if not cat_bone_ids:
        raise RuntimeError("No cat_* bones found in Okarun_Turbo_02")

    # Select vertices whose summed weight on cat_* bones is >= 0.5
    cat_weight_sum = np.zeros(len(verts), dtype=np.float32)
    for k in range(bone_indices.shape[1]):
        m = np.isin(bone_indices[:, k], list(cat_bone_ids))
        cat_weight_sum += np.where(m, bone_weights[:, k], 0.0)
    cat_v_mask = cat_weight_sum >= 0.5

    # Keep only material 0 (opaque main texture) triangles where all 3 verts belong to the cat
    tri_mask = (tri_mat_indices == 0) & np.all(cat_v_mask[tris], axis=1)
    cat_tris_old = tris[tri_mask]

    # Remove the 4 jagged red hood-rim islands from Okarun's collar that overlap cat_1 weights
    u_all = uv0[:, 0]
    v_all = uv0[:, 1]
    is_red_hood = (
        ((u_all >= 0.59) & (u_all <= 0.64) & (v_all >= 0.46) & (v_all <= 0.55)) |
        ((u_all >= 0.81) & (u_all <= 0.84) & (v_all >= 0.58) & (v_all <= 0.63))
    )
    hood_tri_mask = np.any(is_red_hood[cat_tris_old], axis=1)
    if hood_tri_mask.any():
        print(f"Removed {int(hood_tri_mask.sum())} red hood-rim triangles from Okarun's collar")
        cat_tris_old = cat_tris_old[~hood_tri_mask]

    used_verts = np.unique(cat_tris_old.flatten())
    old_to_new = np.full(len(verts), -1, dtype=np.int32)
    old_to_new[used_verts] = np.arange(len(used_verts), dtype=np.int32)

    new_verts = verts[used_verts].astype(np.float64).copy()
    new_normals = normals[used_verts].astype(np.float64).copy()
    new_uv0 = uv0[used_verts].copy()
    new_tris = old_to_new[cat_tris_old]
    new_tri_mats = np.zeros(len(new_tris), dtype=np.int32)

    # Recenter at X=0, Y>=0, Z=0
    new_verts[:, 0] -= 0.5 * (new_verts[:, 0].min() + new_verts[:, 0].max())
    new_verts[:, 1] -= new_verts[:, 1].min()
    new_verts[:, 2] -= 0.5 * (new_verts[:, 2].min() + new_verts[:, 2].max())

    # Ensure facing +Z in Unity space (eyes at +Z)
    eye_mask = (new_uv0[:, 0] < 0.06) & (new_uv0[:, 1] > 0.50)
    if eye_mask.sum() > 0 and float(new_verts[eye_mask, 2].mean()) < 0.0:
        new_verts[:, 0] = -new_verts[:, 0]
        new_verts[:, 2] = -new_verts[:, 2]
        new_normals[:, 0] = -new_normals[:, 0]
        new_normals[:, 2] = -new_normals[:, 2]

    # Pitch forward 16 deg around X-axis so she looks level while keeping legs balanced under torso
    pitch = np.radians(16.0)
    cp, sp = np.cos(pitch), np.sin(pitch)
    cy = 0.5 * (new_verts[:, 1].min() + new_verts[:, 1].max())
    dy = new_verts[:, 1] - cy
    dz = new_verts[:, 2]
    new_verts[:, 1] = cy + dy * cp - dz * sp
    new_verts[:, 2] = dy * sp + dz * cp
    ny, nz = new_normals[:, 1].copy(), new_normals[:, 2].copy()
    new_normals[:, 1] = ny * cp - nz * sp
    new_normals[:, 2] = ny * sp + nz * cp

    # Re-ground bottom at Y=0, recenter Z, and scale to TARGET_HEIGHT
    new_verts[:, 1] -= new_verts[:, 1].min()
    new_verts[:, 2] -= 0.5 * (new_verts[:, 2].min() + new_verts[:, 2].max())
    orig_h = max(1e-4, float(new_verts[:, 1].max() - new_verts[:, 1].min()))
    scale = TARGET_HEIGHT / orig_h
    new_verts *= scale
    h = TARGET_HEIGHT

    # Classify connected components into body parts for T-posing + clean humanoid skinning
    # Unity space: +Z forward, +Y up, -X = LEFT, +X = RIGHT
    comps = find_components(len(new_verts), new_tris)
    part_of_vert = np.full(len(new_verts), "torso", dtype=object)

    left_arm_verts = []
    right_arm_verts = []
    left_leg_verts = []
    right_leg_verts = []
    head_verts = []
    coin_verts = []
    collar_verts = []
    tail_verts = []

    for c in comps:
        pts = new_verts[c]
        uvs = new_uv0[c]
        cx = float(pts[:, 0].mean())
        ymin, ymax = float(pts[:, 1].min()), float(pts[:, 1].max())
        zmin, zmax = float(pts[:, 2].min()), float(pts[:, 2].max())
        u_mean, v_mean = float(uvs[:, 0].mean()), float(uvs[:, 1].mean())

        # Front arms + front paw pads: extend far forward (zmax > 0.14) in mid-height (0.28..0.52) and off-center (|cx| > 0.06)
        if zmax > 0.13 and ymin > 0.25 and ymax < 0.54 and abs(cx) > 0.06:
            if cx < 0:
                left_arm_verts.extend(c.tolist())
                part_of_vert[c] = "left_arm"
            else:
                right_arm_verts.extend(c.tolist())
                part_of_vert[c] = "right_arm"
        # Back legs + back paw pads: bottom of model (ymax < 0.23, ymin < 0.05)
        elif ymax < 0.24 and ymin < 0.05:
            if cx < 0:
                left_leg_verts.extend(c.tolist())
                part_of_vert[c] = "left_leg"
            else:
                right_leg_verts.extend(c.tolist())
                part_of_vert[c] = "right_leg"
        # Gold coin (千万両): UV around (0.61..0.75, 0.89..0.95), front chest
        elif 0.57 <= u_mean <= 0.77 and v_mean >= 0.86 and ymin < 0.36:
            coin_verts.extend(c.tolist())
            part_of_vert[c] = "coin"
        # Collar / bell / bib: Y around 0.29..0.42
        elif (ymin >= 0.29 and ymax <= 0.425 and (
            (0.50 <= u_mean <= 0.54 and v_mean >= 0.56) or
            (0.64 <= u_mean <= 0.68 and v_mean >= 0.94) or
            (0.84 <= u_mean <= 0.86 and v_mean <= 0.16)
        )):
            collar_verts.extend(c.tolist())
            part_of_vert[c] = "collar"
        # Little round tail in back
        elif zmax < -0.12 and ymin > 0.18 and ymax < 0.34 and abs(cx) < 0.05:
            tail_verts.extend(c.tolist())
            part_of_vert[c] = "tail"
        # Head + ears + eyes + mouth: ymax > 0.43
        elif ymax > 0.43:
            head_verts.extend(c.tolist())
            part_of_vert[c] = "head"
        else:
            part_of_vert[c] = "torso"

    print(f"Parts: head={len(head_verts)}, L_arm={len(left_arm_verts)}, R_arm={len(right_arm_verts)}, "
          f"L_leg={len(left_leg_verts)}, R_leg={len(right_leg_verts)}, coin={len(coin_verts)}, "
          f"collar={len(collar_verts)}, tail={len(tail_verts)}")

    # Compute torso shoulder socket reference from arm proximal ends (minimum Z vertices of each arm)
    def tpose_arm(arm_idx_list, side_sign):
        """Rotate arm (side_sign = -1 for Left/-X, +1 for Right/+X) into horizontal T-pose along side_sign * X,
        and shorten arm length by 0.52x for cute stubby Maneki-neko proportions."""
        if not arm_idx_list:
            return np.array([side_sign * 0.095, 0.34, -0.02]), np.array([side_sign * 0.22, 0.34, -0.02])
        idx = np.array(arm_idx_list, dtype=np.int32)
        pts = new_verts[idx]
        # Proximal shoulder end = average of back-most 15% vertices (smallest Z)
        z_order = np.argsort(pts[:, 2])
        k_end = max(6, len(pts) // 7)
        sh_pt = pts[z_order[:k_end]].mean(axis=0)
        tip_pt = pts[z_order[-k_end:]].mean(axis=0)
        axis = tip_pt - sh_pt
        arm_len = float(np.linalg.norm(axis))
        target_dir = np.array([float(side_sign), 0.0, 0.0], dtype=np.float64)
        R = rot_matrix_from_a_to_b(axis, target_dir)

        # Anchor shoulder slightly deeper into torso side (0.072) so clavicle blend stays seamless
        anchor = np.array([side_sign * 0.072, float(sh_pt[1]) + 0.005, -0.025], dtype=np.float64)
        rel = (pts - sh_pt) @ R.T
        # Shorten length along X (arm axis) by 0.52x while preserving paw thickness in Y/Z
        rel[:, 0] *= 0.52
        new_verts[idx] = rel + anchor
        new_normals[idx] = new_normals[idx] @ R.T
        tip_new = anchor + target_dir * (arm_len * 0.52)
        return anchor, tip_new

    l_sh, l_tip = tpose_arm(left_arm_verts, -1)
    r_sh, r_tip = tpose_arm(right_arm_verts, +1)

    # Shorten back legs vertically by 0.55x from the hip socket down for stubby cat proportions
    def shorten_leg(leg_idx_list, side_sign):
        if not leg_idx_list:
            return np.array([side_sign * 0.06, 0.19, -0.06]), np.array([side_sign * 0.06, 0.09, -0.06])
        idx = np.array(leg_idx_list, dtype=np.int32)
        pts = new_verts[idx]
        hip_y_top = float(pts[:, 1].max())
        pts[:, 1] = hip_y_top - (hip_y_top - pts[:, 1]) * 0.55
        new_verts[idx] = pts
        cx = float(pts[:, 0].mean())
        cz = float(pts[:, 2].mean())
        return np.array([cx, hip_y_top - 0.012, cz]), np.array([cx, float(pts[:, 1].min()) + 0.015, cz])

    l_hip, l_foot = shorten_leg(left_leg_verts, -1)
    r_hip, r_foot = shorten_leg(right_leg_verts, +1)

    # Push gold coin slightly forward (+1.5cm in +Z) so it never clips through the belly when leaning forward
    if coin_verts:
        new_verts[np.array(coin_verts, dtype=np.int32), 2] += 0.015

    # Shift legs forward slightly to align with torso center Z if pitch moved them behind -0.08
    torso_mask = part_of_vert == "torso"
    torso_z = float(new_verts[torso_mask, 2].mean()) if torso_mask.any() else -0.03
    leg_z = 0.5 * (l_hip[2] + r_hip[2])
    dz_leg = (torso_z - leg_z) * 0.55
    if abs(dz_leg) > 0.005:
        for lst in (left_leg_verts, right_leg_verts):
            if lst:
                new_verts[np.array(lst, dtype=np.int32), 2] += dz_leg
        l_hip[2] += dz_leg; l_foot[2] += dz_leg
        r_hip[2] += dz_leg; r_foot[2] += dz_leg

    # Cap the geometric hole on the back of the torso (just above the tail, Z < -0.10, |X| < 0.06)
    from collections import Counter
    pos_keys = {}
    weld_remap = np.zeros(len(new_verts), dtype=int)
    weld_repr = []
    for i, p in enumerate(new_verts):
        k = (round(float(p[0]) * 2000), round(float(p[1]) * 2000), round(float(p[2]) * 2000))
        if k not in pos_keys:
            pos_keys[k] = len(weld_repr)
            weld_repr.append(i)
        weld_remap[i] = pos_keys[k]
    ec = Counter()
    for a, b, c in new_tris:
        ra, rb, rc = weld_remap[a], weld_remap[b], weld_remap[c]
        for u, w in ((ra, rb), (rb, rc), (rc, ra)):
            if u != w:
                ec[(min(u, w), max(u, w))] += 1
    badj = defaultdict(list)
    for (u, w), cnt in ec.items():
        if cnt == 1:
            badj[u].append(w); badj[w].append(u)
    bvis = set()
    cap_tris = []
    cap_verts = []
    cap_norms = []
    cap_uvs = []
    cap_parts = []
    for start in list(badj.keys()):
        if start in bvis:
            continue
        stk = [start]; bvis.add(start); loop = []
        while stk:
            u = stk.pop(); loop.append(u)
            for w in badj[u]:
                if w not in bvis:
                    bvis.add(w); stk.append(w)
        orig_idxs = [weld_repr[u] for u in loop]
        pts = new_verts[orig_idxs]
        # Match the back hole above the tail (8..16 verts, behind Z < -0.10, mid-back Y in 0.20..0.38, centered |X| < 0.07)
        if 6 <= len(loop) <= 18 and pts[:, 2].max() < -0.10 and abs(pts[:, 0].mean()) < 0.03 and 0.20 < pts[:, 1].mean() < 0.38:
            ctr = pts.mean(axis=0)
            ctr[2] -= 0.008  # slight outward back-curve bulge
            # Order loop vertices clockwise in XY (so normal points -Z, outward from back)
            angles = np.arctan2(pts[:, 1] - ctr[1], pts[:, 0] - ctr[0])
            order = np.argsort(angles)
            ordered_v = [orig_idxs[k] for k in order]
            center_vi = len(new_verts) + len(cap_verts)
            cap_verts.append(ctr)
            cap_norms.append(np.array([0.0, 0.0, -1.0], dtype=np.float64))
            # Use exact mean UV of the surrounding rim vertices so the cap blends seamlessly with zero texture artifact
            rim_uv_mean = new_uv0[ordered_v].mean(axis=0).astype(np.float32)
            cap_uvs.append(rim_uv_mean)
            cap_parts.append("torso")
            for k in range(len(ordered_v)):
                v0 = ordered_v[k]
                v1 = ordered_v[(k + 1) % len(ordered_v)]
                # Check winding so normal points -Z (outward back)
                p0, p1 = new_verts[v0], new_verts[v1]
                nrm = np.cross(p1 - ctr, p0 - ctr)
                if nrm[2] < 0:
                    cap_tris.append([center_vi, v1, v0])
                else:
                    cap_tris.append([center_vi, v0, v1])
            print(f"Capped back hole above tail ({len(ordered_v)} rim verts, {len(ordered_v)} new tris)")

    if cap_verts:
        new_verts = np.vstack([new_verts, np.array(cap_verts, dtype=np.float64)])
        new_normals = np.vstack([new_normals, np.array(cap_norms, dtype=np.float64)])
        new_uv0 = np.vstack([new_uv0, np.array(cap_uvs, dtype=np.float32)])
        new_tris = np.vstack([new_tris, np.array(cap_tris, dtype=np.int32)])
        new_tri_mats = np.zeros(len(new_tris), dtype=np.int32)
        part_of_vert = np.concatenate([part_of_vert, np.array(cap_parts, dtype=object)])

    # Pitch head forward an extra 18 deg around neck pivot so she looks straight ahead instead of upward
    if head_verts:
        h_idx = np.array(head_verts, dtype=np.int32)
        neck_piv = np.array([0.0, float(0.5 * (l_sh[1] + r_sh[1])) + 0.045, float(0.5 * (l_sh[2] + r_sh[2]))], dtype=np.float64)
        hp = np.radians(18.0)
        ch, sh_s = np.cos(hp), np.sin(hp)
        rel_h = new_verts[h_idx] - neck_piv
        hy, hz = rel_h[:, 1].copy(), rel_h[:, 2].copy()
        rel_h[:, 1] = hy * ch - hz * sh_s
        rel_h[:, 2] = hy * sh_s + hz * ch
        new_verts[h_idx] = rel_h + neck_piv
        nhy, nhz = new_normals[h_idx, 1].copy(), new_normals[h_idx, 2].copy()
        new_normals[h_idx, 1] = nhy * ch - nhz * sh_s
        new_normals[h_idx, 2] = nhy * sh_s + nhz * ch

    # Re-ground bottom at Y=0 and normalize final height to 0.58m (true Maneki-neko cat scale vs Momo's 1.625m!)
    min_y_final = float(new_verts[:, 1].min())
    new_verts[:, 1] -= min_y_final
    l_sh[1] -= min_y_final; l_tip[1] -= min_y_final
    r_sh[1] -= min_y_final; r_tip[1] -= min_y_final
    l_hip[1] -= min_y_final; l_foot[1] -= min_y_final
    r_hip[1] -= min_y_final; r_foot[1] -= min_y_final

    FINAL_VRM_HEIGHT = 0.58
    cur_h = max(1e-4, float(new_verts[:, 1].max() - new_verts[:, 1].min()))
    k_final = FINAL_VRM_HEIGHT / cur_h
    new_verts *= k_final
    l_sh *= k_final; l_tip *= k_final
    r_sh *= k_final; r_tip *= k_final
    l_hip *= k_final; l_foot *= k_final
    r_hip *= k_final; r_foot *= k_final
    h = FINAL_VRM_HEIGHT

    # Build anatomically accurate VRM 0.x humanoid skeleton (Unity coords: -X=Left, +X=Right, +Y=Up, +Z=Front)
    hip_y = float(0.5 * (l_hip[1] + r_hip[1]))
    hip_z = float(0.5 * (l_hip[2] + r_hip[2]))
    sh_y = float(0.5 * (l_sh[1] + r_sh[1]))
    sh_z = float(0.5 * (l_sh[2] + r_sh[2]))
    neck_y = sh_y + 0.055 * k_final
    head_y = neck_y + 0.065 * k_final
    spine_y = hip_y + 0.065 * k_final

    l_elbow = l_sh + (l_tip - l_sh) * 0.48
    l_hand = l_sh + (l_tip - l_sh) * 0.82
    r_elbow = r_sh + (r_tip - r_sh) * 0.48
    r_hand = r_sh + (r_tip - r_sh) * 0.82

    l_knee = 0.5 * (l_hip + l_foot)
    r_knee = 0.5 * (r_hip + r_foot)

    bones = [
        {"index": 0,  "pid": 1,  "name": "Character1_Hips",         "parent_pid": 0,  "parent_name": None,                     "world_pos": [0.0,            hip_y,          hip_z]},
        {"index": 1,  "pid": 2,  "name": "Character1_Spine",        "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": [0.0,            spine_y,        0.5 * (hip_z + sh_z)]},
        {"index": 2,  "pid": 3,  "name": "Character1_Spine1",       "parent_pid": 2,  "parent_name": "Character1_Spine",       "world_pos": [0.0,            sh_y,           sh_z]},
        {"index": 3,  "pid": 4,  "name": "Character1_Neck",         "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": [0.0,            neck_y,         sh_z]},
        {"index": 4,  "pid": 5,  "name": "Character1_Head",         "parent_pid": 4,  "parent_name": "Character1_Neck",        "world_pos": [0.0,            head_y,         sh_z]},
        {"index": 5,  "pid": 6,  "name": "Character1_LeftArm",      "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": l_sh.tolist()},
        {"index": 6,  "pid": 7,  "name": "Character1_LeftForeArm",  "parent_pid": 6,  "parent_name": "Character1_LeftArm",     "world_pos": l_elbow.tolist()},
        {"index": 7,  "pid": 8,  "name": "Character1_LeftHand",     "parent_pid": 7,  "parent_name": "Character1_LeftForeArm", "world_pos": l_hand.tolist()},
        {"index": 8,  "pid": 9,  "name": "Character1_RightArm",     "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": r_sh.tolist()},
        {"index": 9,  "pid": 10, "name": "Character1_RightForeArm", "parent_pid": 9,  "parent_name": "Character1_RightArm",    "world_pos": r_elbow.tolist()},
        {"index": 10, "pid": 11, "name": "Character1_RightHand",    "parent_pid": 10, "parent_name": "Character1_RightForeArm","world_pos": r_hand.tolist()},
        {"index": 11, "pid": 12, "name": "Character1_LeftUpLeg",    "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": l_hip.tolist()},
        {"index": 12, "pid": 13, "name": "Character1_LeftLeg",      "parent_pid": 12, "parent_name": "Character1_LeftUpLeg",   "world_pos": l_knee.tolist()},
        {"index": 13, "pid": 14, "name": "Character1_LeftFoot",     "parent_pid": 13, "parent_name": "Character1_LeftLeg",     "world_pos": l_foot.tolist()},
        {"index": 14, "pid": 15, "name": "Character1_RightUpLeg",   "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": r_hip.tolist()},
        {"index": 15, "pid": 16, "name": "Character1_RightLeg",     "parent_pid": 15, "parent_name": "Character1_RightUpLeg",  "world_pos": r_knee.tolist()},
        {"index": 16, "pid": 17, "name": "Character1_RightFoot",    "parent_pid": 16, "parent_name": "Character1_RightLeg",    "world_pos": r_foot.tolist()},
    ]

    # Smooth skin weighting per body part
    n_v = len(new_verts)
    new_bi = np.zeros((n_v, 4), dtype=np.int32)
    new_bw = np.zeros((n_v, 4), dtype=np.float32)

    def set_w(vi, b0, w0, b1=0, w1=0.0):
        s = w0 + w1
        if s <= 1e-6:
            new_bi[vi, 0] = b0; new_bw[vi, 0] = 1.0
        else:
            new_bi[vi, 0] = b0; new_bw[vi, 0] = w0 / s
            new_bi[vi, 1] = b1; new_bw[vi, 1] = w1 / s

    def smoothstep(t):
        t = max(0.0, min(1.0, float(t)))
        return t * t * (3.0 - 2.0 * t)

    for vi in range(n_v):
        p = part_of_vert[vi]
        x, y, z = new_verts[vi]
        if p == "head":
            set_w(vi, 4, 1.0)  # Head
        elif p == "collar":
            set_w(vi, 2, 0.85, 3, 0.15)  # Spine1 / Neck
        elif p == "coin":
            set_w(vi, 2, 1.0)  # Rigid on upper chest/Spine1 (hangs cleanly from bell without belly clipping)
        elif p == "tail":
            set_w(vi, 0, 1.0)  # Hips
        elif p == "left_arm":
            t = (l_sh[0] - x) / max(1e-4, l_sh[0] - l_tip[0])
            if t < 0.38:
                # Smoothly blend proximal shoulder into Spine1 (clavicle/chest) so there's no hard crease
                f = smoothstep(t / 0.38)
                set_w(vi, 2, (1.0 - f) * 0.85, 5, 0.15 + f * 0.85)
            elif t < 0.68:
                f = smoothstep((t - 0.38) / 0.30)
                set_w(vi, 5, 1.0 - f, 6, f)  # LeftArm -> LeftForeArm
            elif t < 0.86:
                f = smoothstep((t - 0.68) / 0.18)
                set_w(vi, 6, 1.0 - f, 7, f)  # LeftForeArm -> LeftHand
            else:
                set_w(vi, 7, 1.0)  # LeftHand
        elif p == "right_arm":
            t = (x - r_sh[0]) / max(1e-4, r_tip[0] - r_sh[0])
            if t < 0.38:
                # Smoothly blend proximal shoulder into Spine1 (clavicle/chest) so there's no hard crease
                f = smoothstep(t / 0.38)
                set_w(vi, 2, (1.0 - f) * 0.85, 8, 0.15 + f * 0.85)
            elif t < 0.68:
                f = smoothstep((t - 0.38) / 0.30)
                set_w(vi, 8, 1.0 - f, 9, f)  # RightArm -> RightForeArm
            elif t < 0.86:
                f = smoothstep((t - 0.68) / 0.18)
                set_w(vi, 9, 1.0 - f, 10, f)  # RightForeArm -> RightHand
            else:
                set_w(vi, 10, 1.0)  # RightHand
        elif p == "left_leg":
            t = (l_hip[1] - y) / max(1e-4, l_hip[1] - l_foot[1])
            if t < 0.35:
                set_w(vi, 11, 1.0)  # LeftUpLeg
            elif t < 0.72:
                f = smoothstep((t - 0.35) / 0.37)
                set_w(vi, 11, 1.0 - f, 12, f)  # LeftUpLeg -> LeftLeg
            else:
                f = smoothstep((t - 0.72) / 0.28)
                set_w(vi, 12, 1.0 - f, 13, f)  # LeftLeg -> LeftFoot
        elif p == "right_leg":
            t = (r_hip[1] - y) / max(1e-4, r_hip[1] - r_foot[1])
            if t < 0.35:
                set_w(vi, 14, 1.0)  # RightUpLeg
            elif t < 0.72:
                f = smoothstep((t - 0.35) / 0.37)
                set_w(vi, 14, 1.0 - f, 15, f)  # RightUpLeg -> RightLeg
            else:
                f = smoothstep((t - 0.72) / 0.28)
                set_w(vi, 15, 1.0 - f, 16, f)  # RightLeg -> RightFoot
        else:  # torso: smooth vertical gradient Hips -> Spine -> Spine1
            t = (y - hip_y) / max(1e-4, sh_y - hip_y)
            if t < 0.5:
                f = smoothstep(t / 0.5)
                set_w(vi, 0, 1.0 - f, 1, f)
            else:
                f = smoothstep((t - 0.5) / 0.5)
                set_w(vi, 1, 1.0 - f, 2, f)

    # Copy main texture
    src_tex = meta["materials"][0]["main_tex"]
    dst_tex = os.path.join(tex_out, os.path.basename(src_tex))
    shutil.copy2(src_tex, dst_tex)

    new_meta = {
        "go_name": "TurboGranny_Cat",
        "mesh_name": "TurboGranny_Cat_Mesh",
        "materials": [{"name": "TurboGranny_Cat_Mat", "main_tex": dst_tex}],
        "bones": bones,
    }
    with open(os.path.join(OUT_DIR, "meta.json"), "w", encoding="utf-8") as f:
        json.dump(new_meta, f, indent=2)

    np.savez_compressed(
        os.path.join(OUT_DIR, "mesh_data.npz"),
        verts=new_verts.astype(np.float32),
        normals=new_normals.astype(np.float32),
        uv0=new_uv0.astype(np.float32),
        tris=new_tris.astype(np.int32),
        tri_mat_indices=new_tri_mats.astype(np.int32),
        bone_indices=new_bi,
        bone_weights=new_bw,
    )
    print(f"Extracted T-posed humanoid TurboGranny_Cat: {n_v} verts, {len(new_tris)} tris, height={h:.3f}m")


if __name__ == "__main__":
    main()
