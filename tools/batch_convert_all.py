import glob
import os
import subprocess
import sys

ROOT = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
BUNDLES = os.path.join(ROOT, "dandadan_bundles")
WORK = os.path.join(ROOT, "vrm_work")
OUT = os.path.join(ROOT, "vrm_output")
EXTRACT_PY = os.path.join(ROOT, "tools", "extract_compass_mesh.py")
BUILD_VRM_PY = os.path.join(ROOT, "tools", "build_vrm_in_blender.py")
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"


def find_bundle(prefix):
    matches = glob.glob(os.path.join(BUNDLES, f"{prefix}*.bundle"))
    if not matches:
        raise FileNotFoundError(f"Bundle not found for prefix: {prefix}")
    return matches[0]


# (key, bundle_prefix, target_go_or_None)
EXTRACTIONS = [
    ("Momo_00",           "dm00_00_home.prefab", "dm00_home_00"),
    ("Momo_01",           "dm00_01_home.prefab", "dm00_home_01"),
    ("Momo_02",           "dm00_02_home.prefab", "dm00_home_02"),
    ("Momo_LeftBigHand",  "dm00_00_home.prefab", "LeftBigHand"),
    ("Momo_RightBigHand", "dm00_00_home.prefab", "RightBigHand"),
    ("Okarun_Normal_00",  "do00_00_home.prefab", "do00_home_00"),
    ("Okarun_Turbo_00",   "do00_00_home.prefab", "do00_home_00_sub"),
    ("Okarun_Normal_01",  "do00_01_home.prefab", "do00_home_01"),
    ("Okarun_Turbo_01",   "do00_01_home.prefab", "do00_home_01_sub"),
    ("Okarun_Normal_02",  "do00_02_home.prefab", "do00_home_02"),
    ("Okarun_Turbo_02",   "do00_02_home.prefab", "do00_home_02_sub"),
    ("TurboGranny_Bugdoll", "bd00_172_home.prefab", "bd00_home_172"),
    ("Collab_at00_172",   "at00_172_home.prefab", "at00_home_172"),
    ("Collab_bg00_172",   "bg00_172_home.prefab", "bg00_home_172"),
    ("Collab_cm00_172",   "cm00_172_home.prefab", "cm00_home_172"),
    ("Collab_gg00_172",   "gg00_172_home.prefab", "gg00_home_172"),
]

# (out_name, title, [(work_key, mesh_label), ...])
VRM_BUILDS = [
    ("Momo_Ayase_00",        "Momo_Ayase_00",        [("Momo_00", "Momo_Outfit_00")]),
    ("Momo_Ayase_01",        "Momo_Ayase_01",        [("Momo_01", "Momo_Outfit_01")]),
    ("Momo_Ayase_02",        "Momo_Ayase_02",        [("Momo_02", "Momo_Outfit_02")]),
    ("Momo_Ayase_AllOutfits", "Momo_Ayase_AllOutfits", [
        ("Momo_00", "Momo_Outfit_00"),
        ("Momo_01", "Momo_Outfit_01"),
        ("Momo_02", "Momo_Outfit_02"),
        ("Momo_LeftBigHand", "LeftBigHand"),
        ("Momo_RightBigHand", "RightBigHand"),
    ]),
    ("Okarun_Normal_00",     "Okarun_Normal_00",     [("Okarun_Normal_00", "Okarun_Normal_00")]),
    ("Okarun_Turbo_00",      "Okarun_Turbo_00",      [("Okarun_Turbo_00", "Okarun_Turbo_00")]),
    ("Okarun_Normal_01",     "Okarun_Normal_01",     [("Okarun_Normal_01", "Okarun_Normal_01")]),
    ("Okarun_Turbo_01",      "Okarun_Turbo_01",      [("Okarun_Turbo_01", "Okarun_Turbo_01")]),
    ("Okarun_Normal_02",     "Okarun_Normal_02",     [("Okarun_Normal_02", "Okarun_Normal_02")]),
    ("Okarun_Turbo_02",      "Okarun_Turbo_02",      [("Okarun_Turbo_02", "Okarun_Turbo_02")]),
    ("Okarun_AllForms",      "Okarun_AllForms",      [
        ("Okarun_Normal_00", "Okarun_Normal_00"),
        ("Okarun_Turbo_00",  "Okarun_Turbo_00"),
        ("Okarun_Normal_01", "Okarun_Normal_01"),
        ("Okarun_Turbo_01",  "Okarun_Turbo_01"),
        ("Okarun_Normal_02", "Okarun_Normal_02"),
        ("Okarun_Turbo_02",  "Okarun_Turbo_02"),
    ]),
    ("TurboGranny_Bugdoll",  "TurboGranny_Bugdoll",  [("TurboGranny_Bugdoll", "TurboGranny_Bugdoll")]),
    ("Collab_at00_172",      "Collab_at00_172",      [("Collab_at00_172", "Collab_at00_172")]),
    ("Collab_bg00_172",      "Collab_bg00_172",      [("Collab_bg00_172", "Collab_bg00_172")]),
    ("Collab_cm00_172",      "Collab_cm00_172",      [("Collab_cm00_172", "Collab_cm00_172")]),
    ("Collab_gg00_172",      "Collab_gg00_172",      [("Collab_gg00_172", "Collab_gg00_172")]),
]


def main():
    print("=== PHASE 1: EXTRACTING MESHES FROM UNITY BUNDLES ===")
    for key, prefix, target_go in EXTRACTIONS:
        bpath = find_bundle(prefix)
        wdir = os.path.join(WORK, key)
        cmd = [sys.executable, EXTRACT_PY, bpath, wdir]
        if target_go:
            cmd.append(target_go)
        r = subprocess.run(cmd, capture_output=True, text=True)
        if r.returncode != 0:
            print(f"[FAIL] extract {key}: {r.stderr.strip()}")
        else:
            print(f"[OK] {r.stdout.strip()}")

    print("\n=== PHASE 2: BUILDING VRM 0.x + BLEND + PREVIEWS IN BLENDER 5.2 ===")
    for out_name, title, spec_list in VRM_BUILDS:
        out_vrm = os.path.join(OUT, f"{out_name}.vrm")
        args = [f"{os.path.join(WORK, k)}::{lbl}" for k, lbl in spec_list]
        cmd = [
            BLENDER, "--factory-startup", "--background",
            "--python", BUILD_VRM_PY, "--",
            *args, "--out", out_vrm, "--title", title,
        ]
        r = subprocess.run(cmd, capture_output=True, text=True)
        summary = [l for l in r.stdout.splitlines() if any(k in l for k in ("Wired ", "Added ", "Humanoid ", "Exported VRM"))]
        if r.returncode != 0 or not os.path.exists(out_vrm):
            print(f"[FAIL] {out_name}: rc={r.returncode}")
            for line in (r.stderr or r.stdout).splitlines()[-8:]:
                print("  ", line)
        else:
            print(f"[OK] {out_name}:")
            for s in summary:
                print(" ", s)


if __name__ == "__main__":
    main()
