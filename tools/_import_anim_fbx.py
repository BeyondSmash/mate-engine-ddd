import bpy, sys, os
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
