"""Bridge the two open #COMPASS collar loops. Run with Blender + VRM add-on."""
from pathlib import Path
from math import sin, cos, pi
import bpy
import bmesh
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
# Vertex IDs in the extracted Unity bundles, starting at the front, winding CCW
# in Blender. UV seams split the source indices. Use the live mesh for weights.
RIMS = {
    "00": (
        [2875,2874,2871,2841,2840,2835,2836,2996,3000,3001,3011,
         3012,3018,3019,3149,3151,3156,3160,3190,3194,3195],
        [2471,2477,2478,2487,2490,2493,2526,2525,11754,11756,11758,11760,
         11762,11766,11770,2037,2458,2461,2462,2465,2467,2469]),
    "02": (
        list(range(15516,15489,-2)) + list(range(15542,15519,-2)),
        [10267,10273,10274,10283,10286,10289,10521,10520,3858,3860,3862,3864,
         3866,3870,3874,3881,10255,10257,10258,10261,10263,10265])
}


def add_collar(obj, outfit):
    name = 'Okarun_Turbo_' + outfit
    assert not any('InnerCollar' in m.name for m in obj.data.materials if m)
    raw = np.load(ROOT/'vrm_work'/name/'mesh_data.npz')['verts']
    source = raw[:, [0,2,1]] * [-1,-1,1]
    # A separate small packed cloth strip keeps the existing diffuse/face and AO
    # atlases intact. The top section matches the graphite neck on Turbo 01.
    mat = obj.data.materials[0].copy()
    mat.name = name + '_InnerCollar'
    image = bpy.data.images.new(mat.name, width=128, height=128, alpha=False)
    y, x = np.mgrid[0:128,0:128]/127.
    shade = .84 + .16*np.cos(2*pi*x) - .17*np.exp(-((y-.04)/.12)**2)
    shade += .025*np.cos(2*pi*x*20)*np.exp(-((y-.43)/.12)**2)
    base = np.where(y<.55, 57 if outfit=='00' else 219, 40)
    base = base * np.interp(y,[0,.32,.42,.48,.515,.55,.64,.78,1],[.81,1,.82,1.12,.97,.79,1,1,.64])
    col = base*shade/255
    image.pixels.foreach_set(np.stack([col*.97,col,col*1.03,np.ones_like(col)],axis=-1).astype('f').ravel())
    image.pack()
    ext = mat.vrm_addon_extension.mtoon1
    ext.pbr_metallic_roughness.base_color_texture.index.source = image
    ext.extensions.vrmc_materials_mtoon.shade_multiply_texture.index.source = image
    mat.use_backface_culling = True
    obj.data.materials.append(mat)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    dl = bm.verts.layers.deform.active
    spine, neck, head = [obj.vertex_groups['Character1_'+b].index for b in ('Spine2','Neck','Head')]
    lookup = {}
    for v in bm.verts:
        if v[dl].get(spine,0) > .95 or v[dl].get(head,0) > .8:
            lookup[tuple(v.co)] = v
    def original(indices):
        return [lookup[tuple(Vector(source[i]))] for i in indices]
    lower, upper = map(original,RIMS[outfit])
    rings = [(lower,.025)]
    # Front is -Y. Rise at back follows the jacket rim. Keep the lower band
    # anchored to the chest and ease into the moving jaw at the last two rings.
    def section(rx,ry,cy,zfront,zback,wneck,whead,v):
        line = []
        for i in range(32):
            a = i*pi/16
            z = zfront + (zback-zfront)*(.5-.5*cos(a))
            p = bm.verts.new((rx*sin(a),cy-ry*cos(a),z))
            for bone,w in [(spine,1-wneck-whead),(neck,wneck),(head,whead)]:
                if w>1e-6: p[dl][bone]=w
            line.append(p)
        rings.append((line,v))
    z = 1.49 if outfit=='00' else 1.466
    section(.054,.052,.004,z-.009,1.523,.16,0,.31)
    section(.049,.048,.004,z+.002,1.527,.32,0,.416)
    section(.049,.048,.004,z+.008,1.53,.37,0,.48)
    section(.044,.043,.004,z+.008,1.53,.37,0,.524)
    section(.043,.042,.004,z+.009,1.531,.40,0,.59)
    section(.040,.040,.002,1.508,1.541,.73,.14,.73)
    section(.041,.041,-.003,1.518,1.551,.46,.54,.86)
    rings.append((upper,.98))
    # Zip rings with unequal sample counts, sharing the original boundaries.
    # Each edge is used once in each direction, including the V's short placket.
    for (a,va),(b,vb) in zip(rings,rings[1:]):
        i=j=0
        while i<len(a) or j<len(b):
            ai,bj = i/len(a),j/len(b)
            an,bn = (i+1)/len(a),(j+1)/len(b)
            tri=[(a[i%len(a)],ai,va)]
            if an<=bn:
                i+=1
                tri.append((a[i%len(a)],an,va))
            else:
                tri.append((b[(j+1)%len(b)],bn,vb))
            tri.append((b[j%len(b)],bj,vb))
            if an>bn: j+=1
            f=bm.faces.new([p for p,u,v in tri])
            f.material_index=len(obj.data.materials)-1
            f.smooth=True
            for loop,(_,u,v) in zip(f.loops,tri): loop[uv].uv=(u,v)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


if __name__ == '__main__':
    import sys
    for outfit in RIMS:
        name='Okarun_Turbo_'+outfit
        src=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else ROOT/'vrm_output'
        bpy.ops.wm.open_mainfile(filepath=str((src/(name+'.blend')).resolve()))
        add_collar(bpy.data.objects[name],outfit)
        arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
        bpy.context.view_layer.objects.active=arm
        bpy.ops.object.select_all(action='SELECT')
        out=ROOT/'vrm_output'/name
        bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')))
        assert 'FINISHED' in bpy.ops.export_scene.vrm(filepath=str(out.with_suffix('.vrm')),
            armature_object_name=arm.name,ignore_warning=True)
