import json
import os
import sys
import numpy as np
import UnityPy
from UnityPy.export.MeshExporter import MeshHandler


def mat4_to_np(m):
    return np.array([
        [m.e00, m.e01, m.e02, m.e03],
        [m.e10, m.e11, m.e12, m.e13],
        [m.e20, m.e21, m.e22, m.e23],
        [m.e30, m.e31, m.e32, m.e33],
    ], dtype=np.float64)


def extract_bundle(bundle_path, out_dir, target_go=None):
    os.makedirs(out_dir, exist_ok=True)
    tex_dir = os.path.join(out_dir, "textures")
    os.makedirs(tex_dir, exist_ok=True)

    env = UnityPy.load(bundle_path)

    # Export all Texture2D
    tex_map = {}
    for obj in env.objects:
        if obj.type.name == "Texture2D":
            t = obj.read()
            tname = t.m_Name
            out_png = os.path.join(tex_dir, f"{tname}.png")
            if not os.path.exists(out_png):
                t.image.save(out_png)
            tex_map[tname] = out_png

    # Collect all Transforms by path_id -> (name, parent_path_id, local_pos)
    transforms = {}
    for obj in env.objects:
        if obj.type.name == "Transform":
            tr = obj.read()
            go = tr.m_GameObject.read() if tr.m_GameObject and tr.m_GameObject.path_id else None
            name = go.m_Name if go else f"tr_{obj.path_id}"
            parent_pid = tr.m_Father.path_id if tr.m_Father and tr.m_Father.path_id else 0
            lp = tr.m_LocalPosition
            transforms[obj.path_id] = {
                "name": name,
                "parent_pid": parent_pid,
                "local_pos": [float(lp.x), float(lp.y), float(lp.z)],
            }

    # Find SkinnedMeshRenderers
    smrs = []
    for obj in env.objects:
        if obj.type.name == "SkinnedMeshRenderer":
            d = obj.read()
            go = d.m_GameObject.read().m_Name if d.m_GameObject and d.m_GameObject.path_id else ""
            if target_go and go != target_go:
                continue
            # Skip BigHands unless explicitly requested
            if not target_go and go in ("LeftBigHand", "RightBigHand"):
                continue
            smrs.append((go, d))

    if not smrs:
        raise RuntimeError(f"No matching SkinnedMeshRenderer found in {bundle_path} (target_go={target_go})")

    # Pick the largest SMR if multiple and target_go not set
    if not target_go:
        smrs.sort(key=lambda pair: pair[1].m_Mesh.read().m_VertexData.m_VertexCount if pair[1].m_Mesh.path_id else 0, reverse=True)
        smrs = [smrs[0]]

    go_name, smr = smrs[0]
    mesh = smr.m_Mesh.read()
    handler = MeshHandler(mesh)
    handler.process()

    verts = np.array(handler.m_Vertices, dtype=np.float32)  # (N, 3)
    normals = np.array(handler.m_Normals, dtype=np.float32) if handler.m_Normals else np.zeros_like(verts)
    uv0 = np.array(handler.m_UV0, dtype=np.float32) if handler.m_UV0 else np.zeros((len(verts), 2), dtype=np.float32)
    bone_indices = np.array(handler.m_BoneIndices, dtype=np.int32)
    bone_weights = np.array(handler.m_BoneWeights, dtype=np.float32)

    submesh_tris = handler.get_triangles()
    all_tris = []
    tri_mat_indices = []
    for mat_i, tris in enumerate(submesh_tris):
        for tri in tris:
            all_tris.append(tri)
            tri_mat_indices.append(mat_i)
    all_tris = np.array(all_tris, dtype=np.int32)
    tri_mat_indices = np.array(tri_mat_indices, dtype=np.int32)

    # Materials
    materials = []
    for mref in smr.m_Materials:
        if not mref.path_id:
            materials.append({"name": "default", "main_tex": None})
            continue
        mat = mref.read()
        main_tex = None
        for k, tex_env in mat.m_SavedProperties.m_TexEnvs:
            if k == "_MainTex" and tex_env.m_Texture and tex_env.m_Texture.path_id:
                tname = tex_env.m_Texture.read().m_Name
                main_tex = tex_map.get(tname)
        materials.append({"name": mat.m_Name, "main_tex": main_tex})

    # Bones used by mesh (aligned with bindposes)
    num_bp = len(mesh.m_BindPose)
    bone_list = []
    pid_to_bone_idx = {}
    for i in range(num_bp):
        bp = mesh.m_BindPose[i]
        bref = smr.m_Bones[i] if i < len(smr.m_Bones) else None
        pid = bref.path_id if bref else 0
        if pid and pid in transforms:
            bname = transforms[pid]["name"]
            parent_pid = transforms[pid]["parent_pid"]
        else:
            bname = f"bone_{i}"
            parent_pid = 0
        m = mat4_to_np(bp)
        try:
            inv = np.linalg.inv(m)
            world_pos = [float(inv[0, 3]), float(inv[1, 3]), float(inv[2, 3])]
        except np.linalg.LinAlgError:
            world_pos = [0.0, 0.0, 0.0]
        bone_list.append({
            "index": i,
            "pid": int(pid),
            "name": bname,
            "parent_pid": int(parent_pid),
            "world_pos": world_pos,
        })
        if pid:
            pid_to_bone_idx[pid] = i

    # Resolve parent bone index (walk up transform chain if intermediate transform isn't in bone_list)
    for b in bone_list:
        p = b["parent_pid"]
        parent_name = None
        visited = set()
        while p and p not in visited:
            visited.add(p)
            if p in pid_to_bone_idx:
                parent_name = bone_list[pid_to_bone_idx[p]]["name"]
                break
            if p in transforms:
                p = transforms[p]["parent_pid"]
            else:
                break
        b["parent_name"] = parent_name

    # Deduplicate bone names if any (append _dupN)
    seen = {}
    for b in bone_list:
        n = b["name"]
        if n in seen:
            seen[n] += 1
            b["name"] = f"{n}_dup{seen[n]}"
        else:
            seen[n] = 0

    npz_path = os.path.join(out_dir, "mesh_data.npz")
    np.savez_compressed(
        npz_path,
        verts=verts,
        normals=normals,
        uv0=uv0,
        tris=all_tris,
        tri_mat_indices=tri_mat_indices,
        bone_indices=bone_indices,
        bone_weights=bone_weights,
    )

    meta = {
        "bundle": os.path.basename(bundle_path),
        "go_name": go_name,
        "mesh_name": mesh.m_Name,
        "materials": materials,
        "bones": bone_list,
    }
    meta_path = os.path.join(out_dir, "meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2, ensure_ascii=False)

    print(f"Extracted {go_name} ({mesh.m_Name}): verts={len(verts)}, tris={len(all_tris)}, bones={len(bone_list)}, mats={len(materials)}")


if __name__ == "__main__":
    bundle_path = sys.argv[1]
    out_dir = sys.argv[2]
    target_go = sys.argv[3] if len(sys.argv) > 3 else None
    extract_bundle(bundle_path, out_dir, target_go)
