# Blender: glb -> npz (вершини, трикутники) після злиття швів
import bpy,sys,numpy as np
from mathutils import Matrix
for u in sys.argv[sys.argv.index('--')+1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=u+'.glb')
    ob=[o for o in bpy.data.objects if o.type=='MESH'][0]; bpy.context.view_layer.objects.active=ob; ob.select_set(True)
    mw=ob.matrix_world.copy(); ob.parent=None; ob.matrix_world=Matrix(); ob.data.transform(mw)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
    me=ob.data; me.calc_loop_triangles(); V=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',V); T=np.empty(len(me.loop_triangles)*3,int); me.loop_triangles.foreach_get('vertices',T); np.savez(u+'_mesh.npz',V=V.reshape(-1,3),T=T.reshape(-1,3)); print('MESH',u,len(me.vertices))
