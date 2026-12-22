import bpy, addon_utils
bpy.ops.wm.read_factory_settings(use_empty=True)
addon_utils.enable("bl_ext.user_default.vrm", default_set=False, persistent=False)
arm_data = bpy.data.armatures.new("TestArm")
arm = bpy.data.objects.new("TestArm", arm_data)
bpy.context.collection.objects.link(arm)
vrm_ext = arm_data.vrm_addon_extension
print("spec_version:", vrm_ext.spec_version)
print("vrm0 attrs:", [a for a in dir(vrm_ext.vrm0) if not a.startswith("_")])
print("vrm0.humanoid attrs:", [a for a in dir(vrm_ext.vrm0.humanoid) if not a.startswith("_")])
print("vrm0.meta attrs:", [a for a in dir(vrm_ext.vrm0.meta) if not a.startswith("_")])
mat = bpy.data.materials.new("TestMat")
print("mat vrm_addon_extension:", [a for a in dir(mat.vrm_addon_extension) if not a.startswith("_")])
print("export_scene.vrm rna:", [p.identifier for p in bpy.ops.export_scene.vrm.get_rna_type().properties])
