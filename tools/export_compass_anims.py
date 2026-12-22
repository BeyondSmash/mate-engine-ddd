import os
import struct
import sys
import bpy
from mathutils import Matrix, Vector

# Unity HumanBodyBones enum integer IDs (exact UnityEngine.HumanBodyBones values)
BONE_MAP = [
    (0,  "Character1_Hips",            -1),
    (1,  "Character1_LeftUpLeg",        0),
    (2,  "Character1_RightUpLeg",       0),
    (3,  "Character1_LeftLeg",          1),
    (4,  "Character1_RightLeg",         2),
    (5,  "Character1_LeftFoot",         3),
    (6,  "Character1_RightFoot",        4),
    (7,  "Character1_Spine",            0),
    (8,  "Character1_Spine1",           7),
    (9,  "Character1_Neck",            54),  # fallback to Spine1 if Spine2 absent
    (10, "Character1_Head",             9),
    (11, "Character1_LeftShoulder",    54),
    (12, "Character1_RightShoulder",   54),
    (13, "Character1_LeftArm",         11),
    (14, "Character1_RightArm",        12),
    (15, "Character1_LeftForeArm",     13),
    (16, "Character1_RightForeArm",    14),
    (17, "Character1_LeftHand",        15),
    (18, "Character1_RightHand",       16),
    (19, "Character1_LeftToeBase",      5),
    (20, "Character1_RightToeBase",     6),
    (54, "Character1_Spine2",           8),  # UpperChest = 54 in Unity HumanBodyBones
    # Fingers (24..53 in Unity HumanBodyBones)
    (24, "Character1_LeftHandThumb1",  17),
    (25, "Character1_LeftHandThumb2",  24),
    (26, "Character1_LeftHandThumb3",  25),
    (27, "Character1_LeftHandIndex1",  17),
    (28, "Character1_LeftHandIndex2",  27),
    (29, "Character1_LeftHandIndex3",  28),
    (30, "Character1_LeftHandMiddle1", 17),
    (31, "Character1_LeftHandMiddle2", 30),
    (32, "Character1_LeftHandMiddle3", 31),
    (33, "Character1_LeftHandRing1",   17),
    (34, "Character1_LeftHandRing2",   33),
    (35, "Character1_LeftHandRing3",   34),
    (36, "Character1_LeftHandPinky1",  17),
    (37, "Character1_LeftHandPinky2",  36),
    (38, "Character1_LeftHandPinky3",  37),
    (39, "Character1_RightHandThumb1", 18),
    (40, "Character1_RightHandThumb2", 39),
    (41, "Character1_RightHandThumb3", 40),
    (42, "Character1_RightHandIndex1", 18),
    (43, "Character1_RightHandIndex2", 42),
    (44, "Character1_RightHandIndex3", 43),
    (45, "Character1_RightHandMiddle1",18),
    (46, "Character1_RightHandMiddle2",45),
    (47, "Character1_RightHandMiddle3",46),
    (48, "Character1_RightHandRing1",  18),
    (49, "Character1_RightHandRing2",  48),
    (50, "Character1_RightHandRing3",  49),
    (51, "Character1_RightHandPinky1", 18),
    (52, "Character1_RightHandPinky2", 51),
    (53, "Character1_RightHandPinky3", 52),
]

# Blender World -> Unity VRM 0.x orthogonal reflection matrix:
# ux = -bx, uy = bz, uz = -by
M_B2U = Matrix((
    (-1.0,  0.0,  0.0),
    ( 0.0,  0.0,  1.0),
    ( 0.0, -1.0,  0.0),
))
M_B2U_T = M_B2U.transposed()


def export_blend_anims(blend_path, out_dir, sample_fps=30.0):
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=blend_path)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        print(f"No armature in {blend_path}")
        return

    arm_w3 = arm.matrix_world.to_3x3().normalized()
    arm_w4 = arm.matrix_world

    # Resolve available bones
    present_ids = set()
    id_to_bname = {}
    id_to_parent = {}
    for bid, bname, pid in BONE_MAP:
        if bname in arm.data.bones:
            present_ids.add(bid)
            id_to_bname[bid] = bname
            id_to_parent[bid] = pid

    # Fix parent fallback if Spine2 (54) is missing -> use Spine1 (8)
    for bid in list(id_to_parent.keys()):
        p = id_to_parent[bid]
        while p != -1 and p not in present_ids:
            if p == 54:
                p = 8
            else:
                p = -1
        id_to_parent[bid] = p

    # Sort bones so parents come before children
    ordered_ids = sorted(present_ids, key=lambda x: (0 if x == 0 else (1 if x in (7, 8, 54, 9, 10) else 2), x))

    # Precompute rest world 3x3 rotations and rest Hips world pos
    rest_w3 = {}
    for bid in ordered_ids:
        b = arm.data.bones[id_to_bname[bid]]
        rest_w3[bid] = (arm_w3 @ b.matrix_local.to_3x3()).normalized()

    hips_rest_pos_w = arm_w4 @ arm.data.bones[id_to_bname[0]].head_local

    scene = bpy.context.scene
    scene_fps = scene.render.fps / scene.render.fps_base
    if scene_fps <= 0:
        scene_fps = 30.0

    if arm.animation_data is None:
        arm.animation_data_create()

    actions = sorted([a for a in bpy.data.actions if not a.name.startswith("__")], key=lambda x: x.name)
    print(f"Exporting {len(actions)} actions from {os.path.basename(blend_path)} (scene_fps={scene_fps:.1f}, bones={len(ordered_ids)}) -> {out_dir}")

    for act in actions:
        arm.animation_data.action = act
        # Blender 5.x action slot support
        if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
            for s in act.slots:
                if s.target_id_type == "OBJECT":
                    arm.animation_data.action_slot = s
                    break

        f_start, f_end = act.frame_range
        if f_end <= f_start:
            f_end = f_start + 1.0
        duration = (f_end - f_start) / scene_fps
        num_frames = max(2, int(round(duration * sample_fps)) + 1)
        step = (f_end - f_start) / max(1, num_frames - 1)

        out_path = os.path.join(out_dir, f"{act.name}.cpose")
        with open(out_path, "wb") as f:
            # Header: magic "CPOS", version=1, fps(f32), duration(f32), num_frames(i32), num_bones(i32), bone_ids[num_bones](i32)
            f.write(b"CPOS")
            f.write(struct.pack("<Iffii", 1, float(sample_fps), float(duration), num_frames, len(ordered_ids)))
            for bid in ordered_ids:
                f.write(struct.pack("<i", bid))

            for fi in range(num_frames):
                frame_val = f_start + fi * step
                f_int = int(frame_val)
                f_sub = frame_val - f_int
                scene.frame_set(f_int, subframe=f_sub)
                deps = bpy.context.evaluated_depsgraph_get()
                arm_eval = arm.evaluated_get(deps)

                # Compute world-space delta rotation for every bone in Unity space
                delta_u = {}
                for bid in ordered_ids:
                    pb = arm_eval.pose.bones[id_to_bname[bid]]
                    pose_w3 = (arm_w3 @ pb.matrix.to_3x3()).normalized()
                    # World-space delta in Blender: R_delta_b = R_pose_w @ R_rest_w^T
                    r_delta_b = pose_w3 @ rest_w3[bid].transposed()
                    # Convert to Unity VRM space: R_delta_u = M @ R_delta_b @ M^T
                    r_delta_u = M_B2U @ r_delta_b @ M_B2U_T
                    delta_u[bid] = r_delta_u

                # Hips world position delta in Unity space
                pb_hips = arm_eval.pose.bones[id_to_bname[0]]
                hips_pos_w = arm_w4 @ pb_hips.matrix.translation
                dp_b = hips_pos_w - hips_rest_pos_w
                dp_u = M_B2U @ dp_b
                f.write(struct.pack("<fff", float(dp_u.x), float(dp_u.y), float(dp_u.z)))

                # Local VRM rotations: R_local_u(b) = R_delta_u(parent)^T @ R_delta_u(b)
                for bid in ordered_ids:
                    pid = id_to_parent[bid]
                    if pid == -1:
                        r_loc = delta_u[bid]
                    else:
                        r_loc = delta_u[pid].transposed() @ delta_u[bid]
                    q = r_loc.to_quaternion()
                    f.write(struct.pack("<ffff", float(q.x), float(q.y), float(q.z), float(q.w)))

        print(f"  -> {act.name}.cpose ({num_frames} frames, {duration:.2f}s, {os.path.getsize(out_path)//1024} KB)")


if __name__ == "__main__":
    root = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
    jobs = [
        (os.path.join(root, "animated_blends", "Momo_Ayase_00_Animated.blend"), os.path.join(root, "compass_anims", "momo")),
        (os.path.join(root, "animated_blends", "Okarun_00_Animated.blend"), os.path.join(root, "compass_anims", "okarun")),
        (os.path.join(root, "animated_blends", "Okarun_00_Turbo_Animated.blend"), os.path.join(root, "compass_anims", "okarun_turbo")),
    ]
    for bpath, odir in jobs:
        if os.path.exists(bpath):
            export_blend_anims(bpath, odir, sample_fps=30.0)
    print("ALL DONE!")
