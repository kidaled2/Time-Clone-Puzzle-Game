"""Builds the pushable crate: a slatted wooden box with bolted steel corners, modelled and textured by this script.

Run:  blender --background --factory-startup --python Tools/Blender/build_crate.py
Writes Crate.obj and Crate.png to Assets/Models/Mechanics. Wood grain and ambient occlusion are baked into the texture.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Models", "Mechanics")
W, H = 0.97, 1.10
def lin(h): return [((int(h[i:i+2],16)/255+0.055)/1.055)**2.4 for i in (0,2,4)]

class Crate:
    def __init__(s, seed): s.bm=bmesh.new(); s.r=random.Random(seed); s.t=s.bm.loops.layers.float_color.new("Tint"); s.g=s.bm.loops.layers.uv.new("Grain")
    def add(s, bm, m, col, kind, vary=0.08, edge=1.22, bevel=0.012):
        k=1+s.r.uniform(-vary,vary); warm=s.r.uniform(-vary,vary)*.35; c=lin(col); c=[c[0]*k*(1+warm),c[1]*k,c[2]*k*(1-warm)]
        ext=[max(v.co[i] for v in bm.verts)-min(v.co[i] for v in bm.verts) for i in range(3)]; L=ext.index(max(ext)); off=(s.r.random()*9,s.r.random()*9)
        fresh=set()
        if bevel: fresh=set(bmesh.ops.bevel(bm,geom=[e for e in bm.edges if e.calc_face_angle(0)>.5],offset=bevel,segments=1,affect='EDGES',profile=.5)['faces'])
        vs={v:s.bm.verts.new(m@v.co) for v in bm.verts}
        for f in bm.faces:
            n=f.normal; a=[i for i in range(3) if i!=L]; ac=a[0] if abs(n[a[1]])>=abs(n[a[0]]) else a[1]
            nf=s.bm.faces.new([vs[v] for v in f.verts]); nf.material_index=kind; q=edge if f in fresh else 1
            for lo,src in zip(nf.loops,f.loops): lo[s.t]=(c[0]*q,c[1]*q,c[2]*q,1); lo[s.g].uv=(src.vert.co[L]+off[0],src.vert.co[ac]+off[1]) if abs(n[L])<.7 else (src.vert.co[a[0]]*.3+off[0],src.vert.co[a[1]]+off[1])
        bm.free()
    def box(s, c, d, col, kind=0, m=Matrix(), **k):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=Matrix.Diagonal((*d,1))); s.add(bm,m@Matrix.Translation(c),col,kind,**k)
    def disc(s, c, r, h, col, kind=0, m=Matrix(), n=20, **k):
        bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=n,radius1=r,radius2=r,depth=h); s.add(bm,m@Matrix.Translation(c),col,kind,**k)
# side(i): local x = along the side, local y = up from the floor, local z = outwards from the crate's axis
def side(i): return Matrix.Rotation(i*math.pi/2,4,'Z')@Matrix.Rotation(math.pi/2,4,'X')
def slatted():
    """Honey-coloured slats with gaps, corner posts and bolted steel corners."""
    k=Crate(3); wood,post,steel,bolt='C6905A','AE7744','56607A','AEB9CC'
    k.box((0,0,H/2),(W-.16,W-.16,H-.06),'3A2416',bevel=0)
    for i in range(4):
        m=side(i)
        for j in range(5): k.box((0,.125+j*.2125,W/2-.055),(W-.20,.180,.05),wood,0,m,vary=.11)
        k.box((W/2-.065,H/2,W/2-.065),(.13,H-.01,.13),post,0,m,bevel=.016)
        for y in (.09,H-.09):
            k.box((-W/2+.09,y,W/2+.001),(.18,.18,.018),steel,1,m,bevel=.006); k.box((W/2-.09,y,W/2+.001),(.18,.18,.018),steel,1,m,bevel=.006)
            for x in (-W/2+.10,W/2-.10): k.disc((x,y,W/2+.014),.026,.018,bolt,1,m,n=8,bevel=0)
    for j in range(5): k.box(((j-2)*.171,0,H-.032),(.150,W-.03,.05),wood,0,vary=.11)
    for y in (-1,1): k.box((0,y*(W/2-.048),H-.036),(W-.03,.10,.076),post,0)
    for x in (-1,1):
        for y in (-1,1): k.box((x*(W/2-.085),y*(W/2-.085),H+.004),(.17,.17,.014),steel,1,bevel=.005); k.disc((x*(W/2-.10),y*(W/2-.10),H+.013),.026,.014,bolt,1,n=8,bevel=0)
    return k

def material(kind):
    m=bpy.data.materials.new("Wood" if kind==0 else "Steel"); m.use_nodes=True; N=m.node_tree.nodes; L=m.node_tree.links; N.clear()
    n=lambda t,**i:(lambda x:([x.inputs.__getitem__(a).__setattr__('default_value',v) for a,v in i.items()],x)[1])(N.new(t))
    tint=N.new('ShaderNodeVertexColor'); tint.layer_name="Tint"; uv=N.new('ShaderNodeUVMap'); uv.uv_map="Grain"
    mp=N.new('ShaderNodeMapping'); L.new(uv.outputs[0],mp.inputs[0]); mp.inputs['Scale'].default_value=(1.4,15,1) if kind==0 else (3,3,1)
    noise=n('ShaderNodeTexNoise',Scale=1.0,Detail=2.0,Distortion=.6 if kind==0 else 0); L.new(mp.outputs[0],noise.inputs['Vector'])
    ramp=N.new('ShaderNodeValToRGB'); L.new(noise.outputs[0],ramp.inputs[0]); e=ramp.color_ramp.elements
    if kind==0:
        e[0].position=.36; e[0].color=(.70,.66,.62,1); e[1].position=.47; e[1].color=(.97,.97,.97,1); x=e.new(.66); x.color=(1.10,1.09,1.07,1)
    else: e[0].color=(.93,.93,.93,1); e[1].color=(1.07,1.07,1.07,1)
    ao=n('ShaderNodeAmbientOcclusion',Distance=.16); ao.samples=32
    p=n('ShaderNodeMath'); p.operation='POWER'; p.inputs[1].default_value=1.25; L.new(ao.outputs['AO'],p.inputs[0])
    def mul(a,b):
        x=N.new('ShaderNodeVectorMath'); x.operation='MULTIPLY'; L.new(a,x.inputs[0]); L.new(b,x.inputs[1]); return x.outputs[0]
    em=N.new('ShaderNodeEmission'); L.new(mul(mul(tint.outputs[0],ramp.outputs[0]),p.outputs[0]),em.inputs[0]); o=N.new('ShaderNodeOutputMaterial'); L.new(em.outputs[0],o.inputs[0])
    im=N.new('ShaderNodeTexImage'); N.active=im; return m,im

def drop_hidden(bm):
    """Removes faces nobody can see: the underside and everything covered by other parts."""
    tree=BVHTree.FromBMesh(bm); dirs=[]
    for i in range(160):
        z=(i+.5)/160; a=i*2.39996; q=math.sqrt(1-z*z); dirs.append(Vector((q*math.cos(a),q*math.sin(a),z)))
    def seen(f):
        if f.calc_area()>.3 and f.normal.z>-.5: return True  # the dark core shows through the gaps between the slats
        pts=[f.calc_center_median()]; pts+=[pts[0].lerp(v.co,.9) for v in f.verts]
        return any(d.dot(f.normal)>.02 and tree.ray_cast(p+f.normal*1e-4,d)[0] is None for p in pts for d in dirs)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if not seen(f)],context='FACES')

bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=32
k=slatted(); bmesh.ops.recalc_face_normals(k.bm,faces=k.bm.faces); drop_hidden(k.bm)
k.bm.transform(Matrix.Diagonal((.965,.965,.985,1)))  # fits one cell, so crates side by side never touch
me=bpy.data.meshes.new("Crate"); k.bm.to_mesh(me); ob=bpy.data.objects.new("Crate",me); sc.collection.objects.link(ob)
img=bpy.data.images.new("Crate",1024,1024)
for kind in (0,1):
    m,im=material(kind); im.image=img; me.materials.append(m)
me.uv_layers.new(name="UV"); me.uv_layers.active=me.uv_layers["UV"]; me.uv_layers["UV"].active_render=True
bpy.context.view_layer.objects.active=ob; ob.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.0,island_margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.bake(type='EMIT',margin=6); img.filepath_raw=os.path.join(OUT,"Crate.png"); img.file_format='PNG'; img.save()
me.uv_layers.remove(me.uv_layers["Grain"]); me.materials.clear(); me.materials.append(bpy.data.materials.new("Crate"))
bpy.ops.wm.obj_export(filepath=os.path.join(OUT,"Crate.obj"),export_selected_objects=True,export_materials=False,forward_axis='NEGATIVE_Z',up_axis='Y',export_triangulated_mesh=True)
print("CRATE tris",sum(len(p.vertices)-2 for p in me.polygons),[round(c,3) for c in ob.dimensions])
