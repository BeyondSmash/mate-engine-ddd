import bpy

bpy.ops.wm.read_factory_settings(use_empty=True)
fbx = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\compass_inspect\dm00_00_patched_fbx\FBX_Animator\dm00_home_00\dm00_home_00.fbx"
bpy.ops.wm.fbx_import(filepath=fbx, global_scale=100.0)

for o in bpy.data.objects:
    if o.type in ("ARMATURE", "MESH"):
        print(f"  {o.type:8s} {o.name:20s} scale={tuple(round(x,3) for x in o.scale)} dims={tuple(round(x,3) for x in o.dimensions)}")

out_blend = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output\Momo_Ayase_00_Full_Animated.blend"
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=out_blend)
print("Saved:", out_blend)
