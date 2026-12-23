import os
import bpy
import numpy as np

BLEND_PATH = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output\Momo_Ayase_01.blend"
OUT_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output"
BEFORE_IMG = os.path.join(OUT_DIR, "ao_ab_before.png")
AFTER_IMG = os.path.join(OUT_DIR, "ao_ab_after.png")
AO_PASS_IMG = os.path.join(OUT_DIR, "ao_ab_pass.png")
BAKED_TEX_IMG = os.path.join(OUT_DIR, "ao_ab_tex_baked.png")

bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
scene = bpy.context.scene
if scene.world is None:
    scene.world = bpy.data.worlds.new("ABWorld")

# Hide blink overlay & empties so they don't cast AO onto open eyes
for obj in list(bpy.data.objects):
    if "blink" in obj.name.lower() or obj.type == "EMPTY":
        obj.hide_render = True
        obj.hide_viewport = True

mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower())

cam_data = bpy.data.cameras.new("ABCam")
cam_data.lens = 55
cam_obj = bpy.data.objects.new("ABCam", cam_data)
scene.collection.objects.link(cam_obj)
cam_obj.location = (0.26, -1.58, 1.19)
cam_obj.rotation_euler = (1.55, 0.0, 0.16)
scene.camera = cam_obj

def render_flat(path):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "FLAT"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 840
    scene.render.film_transparent = False
    scene.world.color = (0.07, 0.07, 0.09)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

# 1. Render BEFORE (original texture)
render_flat(BEFORE_IMG)

# Find base texture
base_img = None
for mat in mesh_obj.data.materials:
    if mat and mat.use_nodes:
        for node in mat.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image is not None:
                base_img = node.image
                break
    if base_img is not None:
        break

w, h = base_img.size[0], base_img.size[1]
orig_pixels = np.array(base_img.pixels[:], dtype=np.float32).reshape((h, w, 4))

# 2. Bake crisp controlled-radius Ambient Occlusion via ShaderNodeAmbientOcclusion -> Emit
ao_img = bpy.data.images.new("BakedAO", width=w, height=h, alpha=False)
ao_img.colorspace_settings.name = "Non-Color"

ao_mat = bpy.data.materials.new("TempAOBakeMat")
ao_mat.use_nodes = True
nt = ao_mat.node_tree
nt.nodes.clear()
out_n = nt.nodes.new("ShaderNodeOutputMaterial")
emit_n = nt.nodes.new("ShaderNodeEmission")
ao_n = nt.nodes.new("ShaderNodeAmbientOcclusion")
ao_n.samples = 32
ao_n.only_local = True
ao_n.inputs["Distance"].default_value = 0.22
tex_n = nt.nodes.new("ShaderNodeTexImage")
tex_n.image = ao_img
nt.links.new(ao_n.outputs["AO"], emit_n.inputs["Color"])
nt.links.new(emit_n.outputs["Emission"], out_n.inputs["Surface"])
for n in nt.nodes:
    n.select = False
tex_n.select = True
nt.nodes.active = tex_n

# Temporarily swap materials to ao_mat for baking
orig_mats = list(mesh_obj.data.materials)
for i in range(len(mesh_obj.data.materials)):
    mesh_obj.data.materials[i] = ao_mat

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 32
scene.cycles.use_denoising = False
scene.render.bake.margin = 8
scene.render.bake.use_clear = True

bpy.ops.object.select_all(action="DESELECT")
mesh_obj.select_set(True)
bpy.context.view_layer.objects.active = mesh_obj
bpy.ops.object.bake(type="EMIT")

ao_img.filepath_raw = AO_PASS_IMG
ao_img.file_format = "PNG"
ao_img.save()

# Restore original materials
for i, m in enumerate(orig_mats):
    mesh_obj.data.materials[i] = m

# 3. Composite warm anime crease AO directly onto base_img in memory
ao_px = np.array(ao_img.pixels[:], dtype=np.float32).reshape((h, w, 4))
ao_val = ao_px[:, :, 0]

# Sharpen crevice contrast while keeping open surfaces clean (1.0)
ao_curved = np.clip((ao_val - 0.10) / 0.86, 0.0, 1.0) ** 1.45

# Keep eyes & mouth spritesheet (top strip v > 0.935) 100% clean
face_row_start = int(h * 0.935)
ao_curved[face_row_start:, :] = 1.0

# Soft warm-violet anime shadow tint (strength = 0.60)
strength = 0.60
tint = np.array([0.82, 0.72, 0.84], dtype=np.float32)
out_px = orig_pixels.copy()
for c in range(3):
    shadow_floor = (1.0 - strength) * tint[c]
    factor = shadow_floor + (1.0 - shadow_floor) * ao_curved
    out_px[:, :, c] = np.clip(orig_pixels[:, :, c] * factor, 0.0, 1.0)

# Save composited texture to disk (does NOT overwrite original source texture!)
baked_img = bpy.data.images.new("BakedBaseWithAO", width=w, height=h, alpha=True)
baked_img.pixels[:] = out_px.ravel().tolist()
baked_img.filepath_raw = BAKED_TEX_IMG
baked_img.file_format = "PNG"
baked_img.save()

# Update base_img pixels in-memory so Workbench renders the exact baked AO result
base_img.pixels[:] = out_px.ravel().tolist()
base_img.update()

render_flat(AFTER_IMG)
print("DONE_AO_AB_TEST")
