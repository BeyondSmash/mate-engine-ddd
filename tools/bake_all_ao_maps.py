import os
import sys
import bpy
import numpy as np

VRM_DIR = r"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output"
AO_DIR = os.path.join(VRM_DIR, "ao_maps")
os.makedirs(AO_DIR, exist_ok=True)

MODELS = [
    "Momo_Ayase_00",
    "Momo_Ayase_01",
    "Momo_Ayase_02",
    "Okarun_Normal_00",
    "Okarun_Normal_01",
    "Okarun_Normal_02",
    "Okarun_Turbo_00",
    "Okarun_Turbo_01",
    "Okarun_Turbo_02",
    "TurboGranny_Cat",
]

# Optional CLI filter
if "--" in sys.argv:
    req = sys.argv[sys.argv.index("--") + 1:]
    if req:
        MODELS = req

for name in MODELS:
    blend_path = os.path.join(VRM_DIR, f"{name}.blend")
    if not os.path.exists(blend_path):
        print(f"SKIP {name}: {blend_path} not found")
        continue

    bpy.ops.wm.open_mainfile(filepath=blend_path)
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("AOWorld")

    # Hide blink overlays, empties, glasses lenses so they don't cast stray shadows on eyes
    for obj in list(bpy.data.objects):
        ln = obj.name.lower()
        if "blink" in ln or obj.type == "EMPTY":
            obj.hide_render = True
            obj.hide_viewport = True

    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH" and "blink" not in o.name.lower()]
    if not mesh_objs:
        print(f"SKIP {name}: no mesh found")
        continue
    mesh_obj = mesh_objs[0]

    # Remove non-body / overlapping submeshes (Dissolve aura/scarf, Translucent lenses,
    # Face_Eyes/Mouth strips, and alternate stacked Mask_half / Glasses_MaskOff geometry)
    # in memory so they don't overwrite body UVs or cast phantom shadows onto bare skin.
    import bmesh
    skip_mat_indices = set()
    for mi, mat in enumerate(mesh_obj.data.materials):
        if mat is None:
            continue
        ml = mat.name.lower()
        if any(k in ml for k in ("dissolve", "translucent", "face_eyes", "face_mouth")):
            skip_mat_indices.add(mi)
    skip_vg_indices = set()
    for vg in mesh_obj.vertex_groups:
        vl = vg.name.lower()
        if vl.startswith("mask_half") or vl == "glasses_maskoff":
            skip_vg_indices.add(vg.index)

    if skip_mat_indices or skip_vg_indices:
        bm = bmesh.new()
        bm.from_mesh(mesh_obj.data)
        dlayer = bm.verts.layers.deform.active
        del_faces = []
        for f in bm.faces:
            if f.material_index in skip_mat_indices:
                del_faces.append(f)
                continue
            if dlayer is not None and skip_vg_indices:
                # Delete face if all its verts are heavily weighted to an alternate hidden mask/glasses bone
                if all(any(g in skip_vg_indices and w > 0.5 for g, w in v[dlayer].items()) for v in f.verts):
                    del_faces.append(f)
        if del_faces:
            bmesh.ops.delete(bm, geom=del_faces, context='FACES')
            bm.to_mesh(mesh_obj.data)
            mesh_obj.data.update()
            print(f"  Stripped {len(del_faces)} non-body/overlap faces before AO bake ({name})")
        bm.free()

    # Detect base texture resolution
    w, h = 1024, 1024
    for mat in mesh_obj.data.materials:
        if mat and mat.use_nodes:
            for node in mat.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image is not None and node.image.size[0] > 0:
                    w, h = node.image.size[0], node.image.size[1]
                    break
            else:
                continue
            break

    ao_img = bpy.data.images.new(f"{name}_AO", width=w, height=h, alpha=False)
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
    ao_n.inputs["Distance"].default_value = 0.14 if "cat" in name.lower() else 0.22
    tex_n = nt.nodes.new("ShaderNodeTexImage")
    tex_n.image = ao_img
    nt.links.new(ao_n.outputs["AO"], emit_n.inputs["Color"])
    nt.links.new(emit_n.outputs["Emission"], out_n.inputs["Surface"])
    for n in nt.nodes:
        n.select = False
    tex_n.select = True
    nt.nodes.active = tex_n

    for i in range(len(mesh_obj.data.materials)):
        mesh_obj.data.materials[i] = ao_mat

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = False
    scene.render.bake.margin = 10
    scene.render.bake.use_clear = True

    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.bake(type="EMIT")

    ao_px = np.array(ao_img.pixels[:], dtype=np.float32).reshape((h, w, 4))
    ao_val = ao_px[:, :, 0]

    # Clean crevice curve: open surfaces = 1.0, crevices smoothly darken
    # (Eyes & mouth are separate materials skipped at runtime by DandadanMatePlugin, so no UV-strip seam!)
    ao_curved = np.clip((ao_val - 0.08) / 0.88, 0.0, 1.0) ** 1.35

    # Store clean grayscale AO map (RGB = ao_curved, A = 1)
    out_px = np.ones((h, w, 4), dtype=np.float32)
    out_px[:, :, 0] = ao_curved
    out_px[:, :, 1] = ao_curved
    out_px[:, :, 2] = ao_curved

    ao_img.pixels[:] = out_px.ravel().tolist()
    out_path = os.path.join(AO_DIR, f"{name}_ao.png")
    ao_img.filepath_raw = out_path
    ao_img.file_format = "PNG"
    ao_img.save()
    print(f"BAKED_AO_OK: {name} ({w}x{h}) -> {out_path}")
