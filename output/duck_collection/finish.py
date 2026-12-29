# Combine the FBX geometries, while the .blend retains all editable parts.
# Bake each enamel colour to a shared swatch, preserving metal/roughness as submeshes.
def export(roots):
    models=out/'export'
    models.mkdir(exist_ok=True)
    colors=list(materials)
    palette=bpy.data.images.new('DuckEnamel',width=256,height=256)
    pixels=np.ones((256,256,4),np.float32)
    swatch={}
    assert len(colors)<=256
    for j,key in enumerate(colors):
        y,x=divmod(j,16)
        pixels[y*16:y*16+16,x*16:x*16+16,:3]=[int(key[i:i+2],16)/255 for i in (0,2,4)]
        swatch[key]=((x+.5)/16,(y+.5)/16)
    palette.pixels.foreach_set(pixels.ravel())
    palette.filepath_raw=str(models/'DuckEnamel.png')
    palette.file_format='PNG';palette.save()
    surfaces=[bpy.data.materials.new(t) for t in ['DuckEnamel','DuckAlloy','DuckMatte','DuckSteel']]
    for m in surfaces:
        m.use_nodes=True
        graph=m.node_tree
        tex=graph.nodes.new('ShaderNodeTexImage')
        tex.image=palette;tex.location=(-320,300)
        graph.links.new(tex.outputs[0],graph.nodes.get('Principled BSDF').inputs['Base Color'])
    deps=bpy.context.evaluated_depsgraph_get()
    for root,coll in roots:
        vs=[];fs=[];ids=[]
        for obj in list(coll.objects):
            if obj.type!='MESH':continue
            o=obj.evaluated_get(deps)
            me=o.data
            base=len(vs)
            vs.extend(v.co*.001 for v in me.vertices)
            me.calc_loop_triangles()
            keys=[colors.index(m.name) for m in me.materials]
            for p in me.loop_triangles:
                i,j,k=p.vertices
                fs.append((base+i,base+j,base+k))
                ids.append(keys[p.material_index])
        me=bpy.data.meshes.new(root.name+'Duck')
        me.from_pydata(vs,[],fs)
        me.update()
        uv=me.uv_layers.new(name='Swatch')
        atlas=np.array([swatch[c] for c in colors],dtype=np.float32)[ids]
        uv.data.foreach_set('uv',np.repeat(atlas,3,axis=0).ravel())
        kinds=np.array([{'M':1,'D':2,'S':3}.get(c[6:],0) for c in colors])[ids]
        for kind in np.unique(kinds):
            me.materials.append(surfaces[kind])
        _,remap=np.unique(kinds,return_inverse=True)
        me.polygons.foreach_set('material_index',remap.astype(np.int32))
        me.polygons.foreach_set('use_smooth',np.ones(len(fs),dtype=bool))
        me.set_sharp_from_angle(angle=radians(46))
        object_out=bpy.data.objects.new(root.name+'Duck',me);scene.collection.objects.link(object_out)
        bpy.ops.object.select_all(action='DESELECT')
        object_out.select_set(True);bpy.context.view_layer.objects.active=object_out
        print(root.name,len(fs),'tris',len(me.materials),'surfaces',flush=True)
        bpy.ops.export_scene.fbx(filepath=str(models/(root.name+'Duck.fbx')),use_selection=True,object_types={'MESH'},
            apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,
            use_custom_props=False,path_mode='STRIP',use_triangles=True)
        bpy.data.objects.remove(object_out,do_unlink=True)
        bpy.data.meshes.remove(me)
    bpy.data.images.remove(palette,do_unlink=True)

def presentation(roots):
    for i,(root,coll) in enumerate(roots):
        root.location=((i%5-2)*.438,.60 if i<5 else -.60,0)
        root.rotation_euler.z=radians([-17,-29,-25,-28,-44,-39,-36,-22,-25,-24][i])
        for obj in coll.objects:
            if obj.type=='MESH':
                obj.data.transform(M.Scale(.001,4))
                for mod in obj.modifiers:
                    if mod.type=='SOLIDIFY':mod.thickness*=.001
                    if mod.type=='BEVEL':mod.width*=.001
    stage=bpy.data.collections.new('Studio')
    scene.collection.children.link(stage)
    def setup(name,data,xyz,target=(0,0,.155)):
        ob=bpy.data.objects.new(name,data);stage.objects.link(ob);ob.location=xyz
        ob.rotation_euler=(V(target)-V(xyz)).to_track_quat('-Z','Y').to_euler()
        return ob
    cam=bpy.data.cameras.new('Lineup')
    cam.type='ORTHO';cam.ortho_scale=2.19
    scene.camera=setup('Camera',cam,(0,-4.5,1.86))
    bpy.ops.mesh.primitive_plane_add(size=100,location=(0,0,-.001))
    floor=bpy.context.object;scene.collection.objects.unlink(floor);stage.objects.link(floor)
    floor.data.materials.append(mat('B4D9E5D'))
    for i,(xyz,energy,size,tint) in enumerate([((-2,-2,3),120,2.3,(1,.90,.79)),((2,-1,2),62,2.5,(.77,.89,1)),((.5,2,2.5),145,2,(1,.97,.9))]):
        light=bpy.data.lights.new('Softbox '+str(i+1),'AREA')
        light.energy=energy;light.shape='DISK';light.size=size;light.color=tint
        setup('Softbox',light,xyz)
    scene.world=bpy.data.worlds.new('Studio sky')
    scene.world.color=(.52,.59,.68)
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.render.engine='CYCLES'
    scene.cycles.use_denoising=True
    scene.cycles.samples=12;scene.cycles.max_bounces=4
    scene.render.resolution_x=2400;scene.render.resolution_y=1050;scene.render.resolution_percentage=100
    scene.render.filepath='//Lineup.png'
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=None
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active;space.overlay.show_overlays=False
                space.shading.color_type='MATERIAL'
                space.region_3d.view_perspective='CAMERA'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'DuckCollection.blend'),compress=True)
    scene.render.filepath=str(out/'Lineup.png')
    if '--preview' in sys.argv:
        scene.cycles.samples=4
        scene.render.resolution_percentage=65
    bpy.ops.render.render(write_still=True)

roots=[]
for j,fn in enumerate([Coconut,Grass,Flower,Stone,Magnet,Jet,Steel,Chef,Singer,Moonwalk]):
    collection=bpy.data.collections.new(f'{2024+j} • {fn.__name__}')
    scene.collection.children.link(collection)
    root=bpy.data.objects.new(fn.__name__,None);collection.objects.link(root)
    root.empty_display_size=.035
    fn()
    roots.append((root,collection))
    print(fn.__name__,len(collection.objects),'parts',flush=True)
bpy.context.view_layer.update()
if '--preview' not in sys.argv:export(roots)
presentation(roots)
