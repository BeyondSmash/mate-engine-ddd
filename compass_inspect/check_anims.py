import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_exported\dm00_00_home\FBX_Animator\dm00_home_00\dm00_home_00.fbx")
print("Actions:", len(bpy.data.actions))
for a in bpy.data.actions[:10]:
    print(" ", a.name, "frame_range=", tuple(round(x,1) for x in a.frame_range))
    # Blender 5.2 layered actions / slots
    if hasattr(a, "layers") and a.layers:
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags[:2]:
                    print("    slot:", cb.slot.identifier, "fcurves:", len(cb.fcurves), "sample:", [fc.data_path for fc in cb.fcurves[:3]])
