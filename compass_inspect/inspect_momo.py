import bpy, addon_utils

bpy.ops.wm.read_factory_settings(use_empty=True)
fbx = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_exported\dm00_00_home\FBX_Animator\dm00_home_00\dm00_home_00.fbx"
bpy.ops.import_scene.fbx(filepath=fbx)

print("=== OBJECTS ===")
for obj in bpy.data.objects:
    dims = tuple(round(x, 3) for x in obj.dimensions)
    print(f"  {obj.type:10s} | {obj.name} | parent={obj.parent.name if obj.parent else None} | dims={dims}")
    if obj.type == "MESH":
        print(f"    mats: {[m.name if m else None for m in obj.data.materials]}")
        sk = [k.name for k in obj.data.shape_keys.key_blocks] if obj.data.shape_keys else []
        print(f"    shapekeys ({len(sk)}): {sk[:20]}")
        print(f"    verts={len(obj.data.vertices)} vgroups={len(obj.vertex_groups)}")
    elif obj.type == "ARMATURE":
        print(f"    bones ({len(obj.data.bones)}):")
        for b in obj.data.bones:
            h = tuple(round(x, 3) for x in b.head_local)
            p = b.parent.name if b.parent else None
            print(f"      {b.name:36s} parent={str(p):30s} head={h}")

print("=== IMAGES ===")
for img in bpy.data.images:
    print(f"  {img.name} -> {img.filepath}")

print("=== ENABLE VRM ===")
addon_utils.enable("bl_ext.user_default.vrm", default_set=False, persistent=False)
print("  export_scene.vrm exists:", hasattr(bpy.ops.export_scene, "vrm"))
