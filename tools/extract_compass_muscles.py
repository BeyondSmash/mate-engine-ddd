import glob
import math
import os
import struct
import UnityPy


def decode_streamed_clip(streamed_data, curve_count):
    """Decode Unity StreamedClip binary uint32 stream into per-curve keyframe lists."""
    # streamed_data is a list of uint32
    raw = struct.pack(f"<{len(streamed_data)}I", *streamed_data)
    frames = []  # list of (time, {curve_idx: (c0, c1, c2, c3)})
    pos = 0
    n = len(raw)
    while pos + 8 <= n:
        t, count = struct.unpack_from("<fi", raw, pos)
        pos += 8
        if count < 0 or pos + count * 20 > n:
            break
        keys = {}
        for _ in range(count):
            cidx, c0, c1, c2, c3 = struct.unpack_from("<iffff", raw, pos)
            pos += 20
            keys[cidx] = (c0, c1, c2, c3)
        frames.append((t, keys))

    # Build sorted per-curve timeline: curve_idx -> [(time, c0, c1, c2, c3), ...]
    per_curve = [[] for _ in range(curve_count)]
    for t, keys in frames:
        for cidx, coeffs in keys.items():
            if 0 <= cidx < curve_count:
                per_curve[cidx].append((t, coeffs[0], coeffs[1], coeffs[2], coeffs[3]))
    return per_curve


def eval_streamed_curve(keys, t):
    if not keys:
        return 0.0
    if t <= keys[0][0]:
        return keys[0][4]  # c3 at dt=0
    # Find last key with key.time <= t
    lo, hi = 0, len(keys) - 1
    while lo < hi:
        mid = (lo + hi + 1) // 2
        if keys[mid][0] <= t:
            lo = mid
        else:
            hi = mid - 1
    kt, c0, c1, c2, c3 = keys[lo]
    dt = t - kt
    return ((c0 * dt + c1) * dt + c2) * dt + c3


def eval_dense_curve(dense_clip, curve_idx, t):
    fc = dense_clip.m_FrameCount
    cc = dense_clip.m_CurveCount
    if fc <= 0 or cc <= 0:
        return 0.0
    sr = dense_clip.m_SampleRate if dense_clip.m_SampleRate > 0 else 30.0
    fpos = (t - dense_clip.m_BeginTime) * sr
    if fpos <= 0.0:
        return dense_clip.m_SampleArray[curve_idx]
    if fpos >= fc - 1:
        return dense_clip.m_SampleArray[(fc - 1) * cc + curve_idx]
    f0 = int(fpos)
    f1 = min(f0 + 1, fc - 1)
    frac = fpos - f0
    v0 = dense_clip.m_SampleArray[f0 * cc + curve_idx]
    v1 = dense_clip.m_SampleArray[f1 * cc + curve_idx]
    return v0 + (v1 - v0) * frac


def extract_bundle_clips(bundle_path, out_dir, sample_fps=30.0):
    os.makedirs(out_dir, exist_ok=True)
    env = UnityPy.load(bundle_path)
    exported = 0

    for obj in env.objects:
        if obj.type.name != "AnimationClip":
            continue
        d = obj.read()
        name = d.m_Name
        if not name or name.startswith("__"):
            continue

        mc = d.m_MuscleClip
        cbc = d.m_ClipBindingConstant
        clip = mc.m_Clip.data
        sc_count = clip.m_StreamedClip.curveCount
        dc_count = clip.m_DenseClip.m_CurveCount
        const_data = clip.m_ConstantClip.data

        # Map Animator (typeID == 95) attribute -> flat curve index
        attr_to_curve = {}
        idx = 0
        for b in cbc.genericBindings:
            dim = (4 if b.attribute == 2 else 3) if b.typeID == 4 else 1
            if b.typeID == 95:
                attr_to_curve[b.attribute] = idx
            idx += dim

        # Need at least some humanoid muscles (attrs 42..136)
        muscle_attrs = [a for a in attr_to_curve if 42 <= a <= 136]
        if len(muscle_attrs) < 10:
            continue

        streamed_curves = decode_streamed_clip(clip.m_StreamedClip.data, sc_count)

        def eval_attr(attr, t, default=0.0):
            if attr not in attr_to_curve:
                return default
            ci = attr_to_curve[attr]
            if ci < sc_count:
                return eval_streamed_curve(streamed_curves[ci], t)
            elif ci < sc_count + dc_count:
                return eval_dense_curve(clip.m_DenseClip, ci - sc_count, t)
            else:
                cci = ci - sc_count - dc_count
                return const_data[cci] if 0 <= cci < len(const_data) else default

        t_start = float(mc.m_StartTime)
        t_stop = float(mc.m_StopTime)
        duration = max(0.05, t_stop - t_start)
        num_frames = max(2, int(round(duration * sample_fps)) + 1)

        # Pre-sample all frames so we can trim dead frozen off-screen tails (e.g. menu_reaction04_do last 6s)
        sampled_rtq = []
        sampled_muscles = []
        for fi in range(num_frames):
            t = t_start + (duration * fi) / max(1, num_frames - 1)
            rx = eval_attr(7, t, 0.0)
            ry = eval_attr(8, t, 0.9)
            rz = eval_attr(9, t, 0.0)
            qx = eval_attr(10, t, 0.0)
            qy = eval_attr(11, t, 0.0)
            qz = eval_attr(12, t, 0.0)
            qw = eval_attr(13, t, 1.0)
            qlen = math.sqrt(qx*qx + qy*qy + qz*qz + qw*qw)
            if qlen > 1e-6:
                qx, qy, qz, qw = qx/qlen, qy/qlen, qz/qlen, qw/qlen
            else:
                qx, qy, qz, qw = 0.0, 0.0, 0.0, 1.0
            sampled_rtq.append((rx, ry, rz, qx, qy, qz, qw))
            sampled_muscles.append([eval_attr(42 + m, t, 0.0) for m in range(95)])

        # Trim trailing frozen frames (> 1.5s of zero muscle change at the end)
        last_moving = num_frames - 1
        while last_moving > 15:
            mdiff = max(abs(sampled_muscles[last_moving][k] - sampled_muscles[last_moving - 1][k]) for k in range(95))
            if mdiff < 1e-4:
                last_moving -= 1
            else:
                break
        if (num_frames - 1 - last_moving) > int(sample_fps * 1.5) and last_moving > 15:
            trimmed = (num_frames - 1) - last_moving
            num_frames = last_moving + 1
            duration = (num_frames - 1) / sample_fps
            sampled_rtq = sampled_rtq[:num_frames]
            sampled_muscles = sampled_muscles[:num_frames]
            print(f"    (trimmed {trimmed} frozen tail frames from {name} -> {duration:.2f}s)")

        out_path = os.path.join(out_dir, f"{name}.cmusc")
        with open(out_path, "wb") as f:
            # Header: magic "CMUS", version=1, fps(f32), duration(f32), num_frames(i32), muscle_count=95(i32)
            f.write(b"CMUS")
            f.write(struct.pack("<Iffii", 1, float(sample_fps), float(duration), num_frames, 95))

            for fi in range(num_frames):
                f.write(struct.pack("<fffffff", *sampled_rtq[fi]))
                f.write(struct.pack("<95f", *sampled_muscles[fi]))

        exported += 1
        print(f"  -> {name}.cmusc ({num_frames}f, {duration:.2f}s, {os.path.getsize(out_path)//1024} KB)")

    print(f"Exported {exported} muscle clips from {os.path.basename(bundle_path)} -> {out_dir}")


if __name__ == "__main__":
    root = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
    bdir = os.path.join(root, "dandadan_bundles")
    jobs = [
        ("dm00_00_home.prefab*.bundle", os.path.join(root, "compass_anims", "momo")),
        ("do00_00_home.prefab*.bundle", os.path.join(root, "compass_anims", "okarun")),
        ("do00_00_home_sub.prefab*.bundle", os.path.join(root, "compass_anims", "okarun_turbo")),
    ]
    for pat, odir in jobs:
        matches = glob.glob(os.path.join(bdir, pat))
        if matches:
            extract_bundle_clips(matches[0], odir, sample_fps=30.0)
    print("ALL MUSCLE CLIPS DONE!")
