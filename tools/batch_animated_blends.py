import glob
import os
import subprocess
import UnityPy

ROOT = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame"
BUNDLES = os.path.join(ROOT, "dandadan_bundles")
PATCHED = os.path.join(ROOT, "compass_inspect", "patched_bundles")
FBX_OUT = os.path.join(ROOT, "compass_inspect", "patched_fbx")
ANIM_OUT = os.path.join(ROOT, "animated_blends")
CLI = os.path.join(ROOT, "tools", "AssetStudioModCLI", "AssetStudioModCLI.exe")
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"

os.makedirs(PATCHED, exist_ok=True)
os.makedirs(FBX_OUT, exist_ok=True)
os.makedirs(ANIM_OUT, exist_ok=True)

BLENDER_SCRIPT = os.path.join(ROOT, "tools", "_import_anim_fbx.py")
with open(BLENDER_SCRIPT, "w", encoding="utf-8") as f:
    f.write('''import bpy, sys, os
argv = sys.argv[sys.argv.index("--") + 1:]
fbx_path, out_blend = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=fbx_path, global_scale=100.0)
scene = bpy.context.scene
scene.display_settings.display_device = "sRGB"
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
scene.view_settings.exposure = 0.0
scene.view_settings.gamma = 1.0
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=out_blend)
print(f"Saved {os.path.basename(out_blend)}: actions={len(bpy.data.actions)}")
''')

NAME_MAP = {
    "dm00_00_home": "Momo_Ayase_00",
    "dm00_01_home": "Momo_Ayase_01",
    "dm00_02_home": "Momo_Ayase_02",
    "do00_00_home": "Okarun_00",
    "do00_01_home": "Okarun_01",
    "do00_02_home": "Okarun_02",
    "bd00_172_home": "TurboGranny_Bugdoll",
    "at00_172_home": "Collab_at00_172",
    "bg00_172_home": "Collab_bg00_172",
    "cm00_172_home": "Collab_cm00_172",
    "gg00_172_home": "Collab_gg00_172",
}

for bpath in sorted(glob.glob(os.path.join(BUNDLES, "*_home.prefab*.bundle"))):
    key = os.path.basename(bpath).split(".prefab")[0]
    pretty = NAME_MAP.get(key, key)
    # Patch m_Bones if any SMR has len(m_Bones) > len(m_BindPose)
    env = UnityPy.load(bpath)
    needs_patch = False
    for obj in env.objects:
        if obj.type.name == "SkinnedMeshRenderer":
            d = obj.read()
            mesh = d.m_Mesh.read() if d.m_Mesh.path_id else None
            if mesh and len(d.m_Bones) > len(mesh.m_BindPose):
                d.m_Bones = d.m_Bones[:len(mesh.m_BindPose)]
                d.save()
                needs_patch = True
    src_for_cli = bpath
    if needs_patch:
        pfile = os.path.join(PATCHED, f"{key}.bundle")
        with open(pfile, "wb") as f:
            f.write(env.file.save())
        src_for_cli = pfile

    fdir = os.path.join(FBX_OUT, key)
    subprocess.run([CLI, src_for_cli, "-m", "animator", "-g", "none", "-o", fdir], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

    fbxs = sorted(glob.glob(os.path.join(fdir, "**", "*.fbx"), recursive=True))
    for fbx in fbxs:
        sub = os.path.splitext(os.path.basename(fbx))[0]
        suffix = "_Turbo" if sub.endswith("_sub") else (f"_{sub}" if len(fbxs) > 1 and not sub.endswith(key.split("_")[1]) else "")
        out_blend = os.path.join(ANIM_OUT, f"{pretty}{suffix}_Animated.blend")
        r = subprocess.run([BLENDER, "--factory-startup", "--background", "--python", BLENDER_SCRIPT, "--", fbx, out_blend], capture_output=True, text=True)
        line = [l for l in r.stdout.splitlines() if l.startswith("Saved ")]
        print(f"[OK] {line[0]}" if line else f"[WARN] {pretty}{suffix}: rc={r.returncode}")
