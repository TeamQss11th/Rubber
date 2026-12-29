"""Blender 5.2 • build from the playable Normal duck, in millimetres.
Run from project root: blender -b --factory-startup -P output/duck_collection/build.py
"""
from pathlib import Path
import bpy, bmesh, random, sys
import numpy as np
from math import sin,cos,tau,pi,radians,sqrt
from mathutils import Vector as V, Matrix as M, Euler
from mathutils.bvhtree import BVHTree

out=Path(__file__).resolve().parent
art=out.parents[1]/'Assets/_Project/Art/RubberDuckModels'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
bpy.context.preferences.filepaths.save_version=0
bpy.ops.import_scene.fbx(filepath=str(art/'Models/RubberDuck.fbx'))
source=bpy.context.view_layer.objects.active or next(iter(scene.objects))
assert len(source.data.vertices)==25952
base=source.data
base.transform(M.Rotation(pi/2,4,'Z') @ M.Scale(1509.434,4) @ source.matrix_world)
indices=np.empty(len(base.polygons),dtype=np.int32)
base.polygons.foreach_get('material_index',indices)
base.materials.clear()
base.update()
bvh=BVHTree.FromPolygons([v.co for v in base.vertices],[p.vertices[:] for p in base.polygons])
# FBX import leaves the beak as two material slots. Save the face indices before replacing them.
bpy.data.objects.remove(source,do_unlink=True)
rng=random.Random(821)
X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1))
def rot(rx=0,ry=0,rz=0):return Euler(tuple(map(radians,(rx,ry,rz)))).to_matrix()
def orient(v):return V(v).to_track_quat('Z','Y').to_matrix()
def vec(p):return V(p)
def lin(c):
    x=int(c,16)/255
    return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
materials={}
def mat(code):
    if code in materials:return materials[code]
    kind=code[6:]
    rgb=tuple(lin(code[k:k+2]) for k in (0,2,4))
    m=bpy.data.materials.new(code)
    m.use_nodes=True
    m.diffuse_color=(*rgb,1)
    m.metallic={'M':.73,'S':.94}.get(kind,0)
    m.roughness={'M':.27,'D':.8,'S':.20}.get(kind,.375)
    node=m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value=m.diffuse_color
    node.inputs['Metallic'].default_value=m.metallic
    node.inputs['Roughness'].default_value=m.roughness
    materials[code]=m
    return m

ink='211B27';ivory='FFF5DF';white='FFFEFA';yellow='FFDA39';gold='FFB735M';dark='223147M'
chrome='C2D5E4M';red='F12A40';jade='248855';sky='29DCFA';blue='2260E8';mint='63E3B6';violet='7144DB'
def add(name,me,col=None,smooth=True):
    obj=bpy.data.objects.new(name,me)
    collection.objects.link(obj)
    obj.parent=root
    if col:me.materials.append(mat(col))
    if smooth:
        me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),dtype=bool))
    return obj

def geo(name,vs,fs,c,smooth=True):
    me=bpy.data.meshes.new(name)
    me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free()
    return add(name,me,c,smooth)
def sphere(name,p,size,c,R=None,n=16):
    R=R if R is not None else M.Identity(3)
    bm=bmesh.new()
    bmesh.ops.create_uvsphere(bm,u_segments=n,v_segments=max(n//2,6),radius=1)
    me=bpy.data.meshes.new(name);bm.to_mesh(me);bm.free()
    me.transform(M.Translation(p) @ R.to_4x4() @ M.Diagonal((*size,1)))
    return add(name,me,c)
def block(name,p,size,c,b=2,R=None):
    R=R if R is not None else M.Identity(3)
    bm=bmesh.new();bmesh.ops.create_cube(bm,size=1)
    bmesh.ops.scale(bm,vec=size,verts=list(bm.verts))
    if b:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=b,segments=3,affect='EDGES',profile=.5)
    me=bpy.data.meshes.new(name);bm.to_mesh(me);bm.free()
    me.transform(M.Translation(p) @ R.to_4x4())
    o=add(name,me,c)
    o.modifiers.new('Soft edges','WEIGHTED_NORMAL')
    return o

def bridge(rows,steps):
    return [(j*steps+i,j*steps+(i+1)%steps,(j+1)*steps+(i+1)%steps,(j+1)*steps+i)
            for j in range(rows-1) for i in range(steps)]
def lathe(name,p,profile,c,R=None,n=40,oval=1,smooth=True):
    R=R if R is not None else M.Identity(3)
    vs=[V(p)+R@V((r*cos(i*tau/n),oval*r*sin(i*tau/n),z)) for z,r in profile for i in range(n)]
    fs=bridge(len(profile),n)
    fs += [tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))]
    return geo(name,vs,fs,c,smooth)
def disk(name,p,r,d,c,R=None,b=1,n=32):
    b=min(b,d*.45,r*.45)
    h=d*.5
    return lathe(name,p,[(-h,r-b),(-h+b*.28,r-b*.28),(-h+b,r),(h-b,r),(h-b*.28,r-b*.28),(h,r-b)],c,R,n)
def tube(name,path,r,c,n=10):
    vs=[];path=list(map(V,path));k=len(path)
    for i,p in enumerate(path):
        tg=(path[min(i+1,k-1)]-path[max(i-1,0)]).normalized()
        u=tg.orthogonal().normalized() if i==0 else (u-tg*u.dot(tg)).normalized()
        v=tg.cross(u)
        rad=r[i] if isinstance(r,list) else r
        for h in range(n):vs.append(p+rad*(u*cos(h*tau/n)+v*sin(h*tau/n)))
    return geo(name,vs,bridge(k,n)+[tuple(range(n)),tuple(range(len(vs)-n,len(vs)))],c)
def ring(name,p,r,w,c,R=None,oval=1,n=42):
    R=R if R is not None else M.Identity(3)
    return tube(name,[V(p)+R@V((r*cos(i*tau/n),oval*r*sin(i*tau/n),0)) for i in range(n+1)],w,c)
def petal(name,p,d,w,c,up=Z,bend=0):
    # A folded leaf with a curved tip and a raised central vein.
    d=V(d);p=V(p);side=d.cross(up).normalized();normal=side.cross(d).normalized()
    vs=[]
    for t in [0,.18,.45,.68,.86,1]:
        center=p+t*d+normal*(bend*t*t)
        r=w*(.018+sin(t*pi)**.79)
        vs.extend([center+side*r,center+normal*r*.43,center-side*r,center-normal*r*.32])
    return geo(name,vs,bridge(6,4)+[(0,1,2,3),(20,21,22,23)],c)
def flower(p,normal,r,c,center='FFAC22',k=8):
    R=orient(normal);p=V(p)
    for j in range(k):
        Q=R@rot(0,0,j*360/k)
        sphere('Petal',p+Q@V((r*.58,0,0)),(r*.49,r*.235,r*.155),c,Q@rot(0,-11),12)
    sphere('Pollen',p+R@Z*r*.14,(r*.36,r*.36,r*.25),center,R)
def star(name,p,r,c,R=None,inner=.5,k=5,d=3):
    R=R if R is not None else rot(90)
    vs=[]
    for z in [-d,d]:
        for i in range(k*2):
            a=i*pi/k;rad=r*(inner if i%2 else 1)
            vs.append(V(p)+R@V((rad*sin(a),rad*cos(a),z)))
    o=geo(name,vs,bridge(2,2*k)+[tuple(range(k*2)),tuple(range(k*2,k*4))],c,False)
    m=o.modifiers.new('Polish','BEVEL');m.width=.8;m.segments=2
    return o
def head(direction):
    c=V((0,-48,175));n=V(direction).normalized()
    return bvh.ray_cast(c+n*170,-n,180)[0]
def duck(color=yellow,bill='FB8524',lower='D85421',scale=1,dz=0):
    me=base.copy()
    me.materials.append(mat(color));me.materials.append(mat(bill));me.materials.append(mat(lower))
    me.polygons.foreach_set('material_index',indices)
    me.transform(M.Translation(Z*dz)@M.Scale(scale,4))
    body=add('RubberDuck • '+root.name,me)
    for s in (-1,1):
        # Eye centres sampled from RD14's UV atlas. The lacquered eyes are real meshes.
        R=rot(84,0,38*s);p=V((50*s,-110,185))*scale+Z*dz
        sphere('Eye',p,(15*scale,16*scale,4*scale),ink,R,28)
        sphere('Catchlight',p+R@V((-4,5,3.65))*scale,(4*scale,4.5*scale,1.2*scale),white,R,16)
    return body

for script in ('designs.py','finish.py'):
    exec(compile((out/script).read_text(encoding='utf-8'),script,'exec'))
