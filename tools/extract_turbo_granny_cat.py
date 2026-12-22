import json
import os
import shutil
import numpy as np

ROOT = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
SRC_DIR = os.path.join(ROOT, "vrm_work", "Okarun_Turbo_02")
OUT_DIR = os.path.join(ROOT, "vrm_work", "TurboGranny_Cat")
TARGET_HEIGHT = 0.72  # Comfortable height in meters for MateEngineX desktop pet framing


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
    # (they sit in the red flame/hood UV regions: u in [0.59, 0.64], v in [0.46, 0.55] and u in [0.81, 0.84], v in [0.58, 0.63])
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

    new_verts = verts[used_verts].copy()
    new_normals = normals[used_verts].copy()
    new_uv0 = uv0[used_verts].copy()
    new_tris = old_to_new[cat_tris_old]
    new_tri_mats = np.zeros(len(new_tris), dtype=np.int32)

    # Check which way her face points (cat eye UVs are near u < 0.06, v > 0.50 in ch_sprinter_29_03_T.png)
    eye_mask = (new_uv0[:, 0] < 0.06) & (new_uv0[:, 1] > 0.50)
    center_x = 0.5 * (new_verts[:, 0].min() + new_verts[:, 0].max())
    center_z = 0.5 * (new_verts[:, 2].min() + new_verts[:, 2].max())
    min_y = new_verts[:, 1].min()
    max_y = new_verts[:, 1].max()
    orig_h = max(1e-4, float(max_y - min_y))

    # Recenter at X=0, Y>=0, Z=0
    new_verts[:, 0] -= center_x
    new_verts[:, 1] -= min_y
    new_verts[:, 2] -= center_z

    if eye_mask.sum() > 0:
        eye_z = float(new_verts[eye_mask, 2].mean())
        print(f"Detected {int(eye_mask.sum())} cat eye verts, mean Z={eye_z:.4f}")
        if eye_z < 0.0:
            print("Cat is facing -Z in Unity space; rotating 180 deg around Y to face +Z (front)!")
            new_verts[:, 0] = -new_verts[:, 0]
            new_verts[:, 2] = -new_verts[:, 2]
            new_normals[:, 0] = -new_normals[:, 0]
            new_normals[:, 2] = -new_normals[:, 2]
    else:
        new_verts[:, 0] = -new_verts[:, 0]
        new_verts[:, 2] = -new_verts[:, 2]
        new_normals[:, 0] = -new_normals[:, 0]
        new_normals[:, 2] = -new_normals[:, 2]

    # Pitch forward ~22 deg around X-axis so she looks straight ahead instead of tilting up from Okarun's hood
    pitch = np.radians(22.0)
    cp, sp = np.cos(pitch), np.sin(pitch)
    cy = 0.5 * (new_verts[:, 1].min() + new_verts[:, 1].max())
    dy = new_verts[:, 1] - cy
    dz = new_verts[:, 2]
    new_verts[:, 1] = cy + dy * cp - dz * sp
    new_verts[:, 2] = dy * sp + dz * cp
    ny, nz = new_normals[:, 1].copy(), new_normals[:, 2].copy()
    new_normals[:, 1] = ny * cp - nz * sp
    new_normals[:, 2] = ny * sp + nz * cp

    # Re-ground bottom at Y=0 and recenter Z
    new_verts[:, 1] -= new_verts[:, 1].min()
    new_verts[:, 2] -= 0.5 * (new_verts[:, 2].min() + new_verts[:, 2].max())
    orig_h = max(1e-4, float(new_verts[:, 1].max() - new_verts[:, 1].min()))

    # Scale to TARGET_HEIGHT
    scale = TARGET_HEIGHT / orig_h
    new_verts *= scale
    h = TARGET_HEIGHT

    # Minimal valid VRM 0.x humanoid bone set (all 15 required bones in Unity space)
    # Weight the cat mesh cleanly to Character1_Spine (lower body) & Character1_Head (upper head/ears)
    # so she tilts/nods gently without tearing her chubby Maneki-neko silhouette!
    bones = [
        {"index": 0,  "pid": 1,  "name": "Character1_Hips",         "parent_pid": 0,  "parent_name": None,                     "world_pos": [0.0,    h * 0.25, 0.0]},
        {"index": 1,  "pid": 2,  "name": "Character1_Spine",        "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": [0.0,    h * 0.35, 0.0]},
        {"index": 2,  "pid": 3,  "name": "Character1_Spine1",       "parent_pid": 2,  "parent_name": "Character1_Spine",       "world_pos": [0.0,    h * 0.48, 0.0]},
        {"index": 3,  "pid": 4,  "name": "Character1_Neck",         "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": [0.0,    h * 0.60, 0.0]},
        {"index": 4,  "pid": 5,  "name": "Character1_Head",         "parent_pid": 4,  "parent_name": "Character1_Neck",        "world_pos": [0.0,    h * 0.72, 0.0]},
        {"index": 5,  "pid": 6,  "name": "Character1_LeftArm",      "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": [ 0.12,  h * 0.50, 0.0]},
        {"index": 6,  "pid": 7,  "name": "Character1_LeftForeArm",  "parent_pid": 6,  "parent_name": "Character1_LeftArm",     "world_pos": [ 0.20,  h * 0.48, 0.0]},
        {"index": 7,  "pid": 8,  "name": "Character1_LeftHand",     "parent_pid": 7,  "parent_name": "Character1_LeftForeArm", "world_pos": [ 0.26,  h * 0.48, 0.0]},
        {"index": 8,  "pid": 9,  "name": "Character1_RightArm",     "parent_pid": 3,  "parent_name": "Character1_Spine1",      "world_pos": [-0.12,  h * 0.50, 0.0]},
        {"index": 9,  "pid": 10, "name": "Character1_RightForeArm", "parent_pid": 9,  "parent_name": "Character1_RightArm",    "world_pos": [-0.20,  h * 0.48, 0.0]},
        {"index": 10, "pid": 11, "name": "Character1_RightHand",    "parent_pid": 10, "parent_name": "Character1_RightForeArm","world_pos": [-0.26,  h * 0.48, 0.0]},
        {"index": 11, "pid": 12, "name": "Character1_LeftUpLeg",    "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": [ 0.07,  h * 0.22, 0.0]},
        {"index": 12, "pid": 13, "name": "Character1_LeftLeg",      "parent_pid": 12, "parent_name": "Character1_LeftUpLeg",   "world_pos": [ 0.07,  h * 0.11, 0.0]},
        {"index": 13, "pid": 14, "name": "Character1_LeftFoot",     "parent_pid": 13, "parent_name": "Character1_LeftLeg",     "world_pos": [ 0.07,  0.02,     0.0]},
        {"index": 14, "pid": 15, "name": "Character1_RightUpLeg",   "parent_pid": 1,  "parent_name": "Character1_Hips",        "world_pos": [-0.07,  h * 0.22, 0.0]},
        {"index": 15, "pid": 16, "name": "Character1_RightLeg",     "parent_pid": 15, "parent_name": "Character1_RightUpLeg",  "world_pos": [-0.07,  h * 0.11, 0.0]},
        {"index": 16, "pid": 17, "name": "Character1_RightFoot",    "parent_pid": 16, "parent_name": "Character1_RightLeg",    "world_pos": [-0.07,  0.02,     0.0]},
    ]

    # Bind entire cat cleanly to Character1_Hips (index 0) so her rigid lucky-cat statue body never distorts
    # while still bobbing/moving/sitting with MateEngineX's animations!
    n_v = len(new_verts)
    new_bi = np.zeros((n_v, 4), dtype=np.int32)
    new_bw = np.zeros((n_v, 4), dtype=np.float32)
    new_bw[:, 0] = 1.0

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
    print(f"Extracted TurboGranny_Cat: {n_v} verts, {len(new_tris)} tris, height={orig_h:.3f}m -> {h:.3f}m")


if __name__ == "__main__":
    main()
