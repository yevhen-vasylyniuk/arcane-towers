"""Скелет, рухи й рендер 3D-голема для гри (запускається всередині Blender, див. render_golem.sh).

golem.glb — модель без скелета. Скрипт:
1) ділить вершини між кістками (таз, груди, голова, руки, ноги) за їхнім місцем на тілі;
2) рахує позу для кожного моменту ходи, удару й спокою; коліна згинаються так, щоб стопа стояла на землі;
3) малює кадри камерою арени (38° згори) з темним контуром, синю або червону команду.
Завдання: рух:поворот:нахил камери:розмір:кількість кадрів, наприклад walk:-45:38:384:20
"""
import bpy,sys,math,numpy as np
from mathutils import Vector,Matrix
a=sys.argv[sys.argv.index('--')+1:]; glb,out=a[:2]; RED='red' in out; shots=a[2:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
ob=[o for o in bpy.data.objects if o.type=='MESH'][0]; bpy.context.view_layer.objects.active=ob; ob.select_set(True)
mw=ob.matrix_world.copy(); ob.parent=None; ob.matrix_world=Matrix(); ob.data.transform(mw)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
me=ob.data
n0=len(me.vertices)
def add_gem():
    import bmesh
    v0=np.array([v.co[:] for v in me.vertices]); zc=.052; near=v0[(abs(v0[:,0])<.05)&(abs(v0[:,2]-zc)<.05)]; y0=near[:,1].min()
    b=bmesh.new(); b.from_mesh(me); hh,hw=.098,.058
    ring=[b.verts.new((x*hw,y0+.012,zc+z_*hh)) for x,z_ in((0,1),(-1,.36),(-1,-.36),(0,-1),(1,-.36),(1,.36))]
    top=[b.verts.new((x*hw*.5,y0-.034,zc+z_*hh*.56)) for x,z_ in((0,1),(-1,.36),(-1,-.36),(0,-1),(1,-.36),(1,.36))]
    for i in range(6):
        f=b.faces.new((ring[i],ring[(i+1)%6],top[(i+1)%6],top[i])); f.material_index=[2,4,6,6,4,2][i]
    f=b.faces.new(top); f.material_index=4
    bmesh.ops.recalc_face_normals(b,faces=[f for f in b.faces if f.material_index>0]); b.to_mesh(me); b.free()
add_gem()
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32))
n=len(me.vertices); V=np.empty(n*3); me.vertices.foreach_get('co',V); V=V.reshape(-1,3); print('VERTS',n)
# ---------- суглоби (права сторона — дзеркально)
P=dict(pelvis=(0,.02,-.12),chest=(0,.03,.02),head=(0,-.09,.25),
       sh=(.245,.01,.235),el=(.315,.0,.04),wr=(.375,-.03,-.17),hip=(.125,.01,-.15),kn=(.175,-.015,-.28),an=(.195,.02,-.41))
P={k:np.array(v,float) for k,v in P.items()}
def side(p,s): return p*np.array([s,1,1])
ss=lambda x,a,b: (lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
B=['pelvis','chest','head']+[f'{b}{s}' for s in 'LR' for b in('ua','fa','ha','th','sh','ft')]
W={b:np.zeros(n) for b in B}
x,y,z=V.T; ax=abs(x)
lim=.2+(.265-.2)*ss(-z,-.05,.1)
arm=ss(ax,lim-.012,lim+.012)*(z>-.36)
arm*= ~((z<-.12)&(ax<.262))
leg=(1-arm)*ss(-z,.125,.185)*ss(ax,.0,.05)
tor=1-arm-leg
hd=ss(-y,.085,.12)*ss(z,.13,.17)*(ax<.085)*(z<.36)
W['head']=tor*hd; t2=tor*(1-hd); up=ss(z,-.09,-.02); W['chest']=t2*up; W['pelvis']=t2*(1-up)
def along(p,q): d=q-p; return ((np.c_[ax,y,z]-p)@d)/(d@d)
tu=along(P['sh'],P['el']); tf=along(P['el'],P['wr'])
for s,m in(('L',x>0),('R',x<=0)):
    f=ss(tu,.9,1.12); h=ss(tf,.88,1.05); W['ua'+s]=arm*m*(1-f); W['fa'+s]=arm*m*f*(1-h); W['ha'+s]=arm*m*f*h
    k=ss(-z,.255,.3); a_=ss(-z,.395,.425); W['th'+s]=leg*m*(1-k); W['sh'+s]=leg*m*k*(1-a_); W['ft'+s]=leg*m*a_
for b_ in B: W[b_][n0:]=1. if b_=='chest' else 0.
w=np.stack([W[b] for b in B],1); w/=np.maximum(w.sum(1,keepdims=True),1e-6)
# ---------- поза
def T(p): m=np.eye(4); m[:3,3]=p; return m
def R(rx=0,ry=0,rz=0):
    r=np.eye(4); r[:3,:3]=np.array((Matrix.Rotation(rz,3,'Z')@Matrix.Rotation(ry,3,'Y')@Matrix.Rotation(rx,3,'X'))); return r
def about(par,p,r): return par@T(p)@r@T(-p)
def aim(p0,q0,p1,q1):
    q=Vector(q0-p0).rotation_difference(Vector(q1-p1)); r=np.eye(4); r[:3,:3]=np.array(q.to_matrix()); return T(p1)@r@T(-p0)
ap=lambda m,p:(m@np.r_[p,1])[:3]
def leg_ik(M,s,hipM,foot,pitch):
    h0,k0,a0=(side(P[k],s) for k in('hip','kn','an')); h=ap(hipM,h0); l1=np.linalg.norm(k0-h0); l2=np.linalg.norm(a0-k0)
    d=foot-h; L=min(np.linalg.norm(d),(l1+l2)*.999); u=d/np.linalg.norm(d); foot=h+u*L
    c=(l1*l1+L*L-l2*l2)/(2*l1*L); f=np.array([.25*s,-1,0.]); f-=u*(f@u); f/=np.linalg.norm(f)
    k=h+u*l1*c+f*l1*math.sqrt(max(0,1-c*c)); n_='L' if s>0 else 'R'
    M['th'+n_]=aim(h0,k0,h,k); M['sh'+n_]=aim(k0,a0,k,foot); M['ft'+n_]=T(foot)@R(pitch)@T(-a0)
S_=math.sin; C_=math.cos; TAU=2*math.pi
def pose(root,rr,chest,head,arms,feet):
    M={}; M['pelvis']=about(T(np.array(root)),P['pelvis'],R(*rr)); M['chest']=about(M['pelvis'],P['chest'],R(*chest)); M['head']=about(M['chest'],P['head'],R(*head))
    for s,n_,(u,f,h) in((1,'L',arms[0]),(-1,'R',arms[1])):
        g=lambda r:R(r[0],r[1]*s,r[2]*s)
        M['ua'+n_]=about(M['chest'],side(P['sh'],s),g(u)); M['fa'+n_]=about(M['ua'+n_],side(P['el'],s),g(f)); M['ha'+n_]=about(M['fa'+n_],side(P['wr'],s),g(h))
        ft=feet[0 if s>0 else 1]; leg_ik(M,s,M['pelvis'],side(P['an'],s)*np.array([.93,1,1])+np.array(ft[:3]),ft[3])
    return M
def foot(p):                       # p 0..1: опора 0..0.6 (стопа їде назад), мах 0.6..1
    A=.15; p%=1
    if p<.6:
        q=p/.6; y=-A+2*A*q; lift=0; pit=-.28*max(0,1-q*6)+.35*max(0,(q-.75)/.25)**1.5; return (0,y,lift+.05*max(0,(q-.75)/.25)**1.5,pit)
    q=(p-.6)/.4; e=q*q*(3-2*q); return (0,A-2*A*e,.05*(1-q)**2+.105*S_(math.pi*q)**1.1,.35*(1-q)**2+ -.28*q*q)
def walk(t):
    s=S_(TAU*t); c=C_(TAU*t)                     # ліва нога ставиться на землю при t=0
    fl,fr=foot(t),foot(t+.5); sway=.026*S_(TAU*(t-.05)); bob=-.03+.016*-C_(2*TAU*(t-.06))
    yaw=.14*C_(TAU*t); arm=lambda k:((.42*k+.05,-.06,0),(-.18-.16*max(0,-k),0,0),(0,0,0))
    # ліва нога попереду (c=1) -> ліва рука позаду
    return pose((sway,0,bob),(.05,.05*s,-yaw),(.10+.03*C_(2*TAU*t),-.085*s,yaw*2.1),(-.1,.03*s,-yaw*1.0),(arm(C_(TAU*(t-.04))),arm(-C_(TAU*(t-.04)))),(fl,fr))
def key(t,ks):
    for (a,u),(b,v) in zip(ks,ks[1:]):
        if t<=b: q=(t-a)/(b-a); q=q*q*(3-2*q) if (v[-1]==0) else q**v[-1]; return [i+(j-i)*q for i,j in zip(u,v)]
    return ks[-1][1]
def attack(t):    # нахил грудей, плечі, лікті, розведення, присід, вперед; останнє — крива
    k=key(t,[(0,(0,0,0,0,0,0,0)),(.32,(-.30,-2.75,-.55,.1,.0,.035,0)),(.42,(-.36,-2.95,-.75,.12,.0,.045,0)),(.5,(.62,-.95,-.12,.22,-.085,-.06,1.8)),(.62,(.66,-.9,-.12,.22,-.09,-.06,0)),(1,(0,0,0,0,0,0,0))])
    c,u,e,o,dn,fw=k[:6]; ar=((u,-o,0),(e,0,0),(0,0,0)); ft=(0,0,0,0)
    return pose((0,fw,-.02+dn),(c*.35,0,0),(.04+c*.65,0,0),(-c*.55,0,0),(ar,ar),((.015,-.03,0,0),(-.015,-.03,0,0)))
def idle(t):
    s=S_(TAU*t); ar=((.03*s,-.03-.02*s,0),(-.12-.03*s,0,0),(0,0,0)); return pose((0,0,-.018+.006*s),(0,0,0),(.05+.025*s,0,0),(-.03-.02*s,0,0),(ar,ar),((.012,0,0,0),(-.012,0,0,0)))
# ---------- матеріал: світліший камінь, сяйво кристалів, контур
img=[i for i in bpy.data.images if i.size[0]>0][0]; px=np.empty(len(img.pixels),np.float32); img.pixels.foreach_get(px); px=px.reshape(-1,4); c=px[:,:3]
blue=np.clip((c[:,2]-np.maximum(c[:,0],c[:,1]*.75)-.10)/.18,0,1)[:,None]; lum=c.mean(1,keepdims=True)
l0=c@np.array([.3,.59,.11]); stone=np.clip(l0[:,None]+(c-l0[:,None])*1.45,0,1)**.92*1.12*np.array([1.05,1,.93])
v_=c.max(1); q_=np.clip((v_-.25)/.65,0,1); sat=np.clip((c[:,1]/np.maximum(c[:,2],.01)-.25)/.6,0,1)[:,None]
cry=(np.array([.02,.17,.62])*(1-q_[:,None])+np.array([.10,.62,1.0])*q_[:,None])*(1-.45*sat)+np.array([.45,.93,1.0])*q_[:,None]*.45*sat
if RED: cry=np.c_[cry[:,2],cry[:,0]*1.1+cry[:,1]*.18,cry[:,0]*1.2+cry[:,1]*.12]
stone=np.clip(stone,0,1); cry=np.clip(cry,0,1)
px2=px.copy(); px2[:,:3]=stone*(1-blue)+cry*blue
def image(name,arr): i=bpy.data.images.new(name,img.size[0],img.size[1]); i.pixels.foreach_set(arr.ravel().astype(np.float32)); i.update(); i.pack(); return i
em=px.copy(); em[:,:3]=cry*blue; tex=image('col',px2); emi=image('em',em)
m=bpy.data.materials.new('m'); m.use_nodes=True; nt=m.node_tree; bs=nt.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=.75
t1=nt.nodes.new('ShaderNodeTexImage'); t1.image=tex; t2=nt.nodes.new('ShaderNodeTexImage'); t2.image=emi; nt.links.new(t1.outputs[0],bs.inputs['Base Color']); nt.links.new(t2.outputs[0],bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value=.55; m.use_backface_culling=False
k=bpy.data.materials.new('k'); k.use_nodes=True; nk=k.node_tree; nk.nodes.clear(); o_=nk.nodes.new('ShaderNodeOutputMaterial'); mix=nk.nodes.new('ShaderNodeMixShader'); geo=nk.nodes.new('ShaderNodeNewGeometry'); tr=nk.nodes.new('ShaderNodeBsdfTransparent'); e_=nk.nodes.new('ShaderNodeEmission'); e_.inputs[0].default_value=(.012,.01,.012,1)
nk.links.new(geo.outputs['Backfacing'],mix.inputs[0]); nk.links.new(e_.outputs[0],mix.inputs[1]); nk.links.new(tr.outputs[0],mix.inputs[2]); nk.links.new(mix.outputs[0],o_.inputs[0])
def gem(c):
    g=bpy.data.materials.new('g'); g.use_nodes=True; q=g.node_tree.nodes['Principled BSDF']; q.inputs['Base Color'].default_value=(*c,1); q.inputs['Emission Color'].default_value=(*c,1); q.inputs['Emission Strength'].default_value=.55; q.inputs['Roughness'].default_value=.4; return g
gc=[(.95,.34,.30),(.85,.06,.07),(.42,.01,.03)] if RED else [(.38,.85,1.),(.05,.42,.95),(.01,.13,.55)]
idx=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get('material_index',idx)
me.materials.clear()
for q in (m,k,gem(gc[0]),k,gem(gc[1]),k,gem(gc[2]),k): me.materials.append(q)
me.polygons.foreach_set('material_index',idx)
sd=ob.modifiers.new('o','SOLIDIFY'); sd.thickness=.008; sd.offset=1; sd.use_flip_normals=True; sd.material_offset=1; sd.use_rim=False
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.eevee.taa_render_samples=24
wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; wd.node_tree.nodes['Background'].inputs[0].default_value=(.62,.70,.82,1); wd.node_tree.nodes['Background'].inputs[1].default_value=.55
def sun(e,col):
    l=bpy.data.lights.new('s','SUN'); l.energy=e; l.color=col; l.angle=.15; o=bpy.data.objects.new('s',l); sc.collection.objects.link(o); return o
key_,rim=sun(3.3,(1,.93,.80)),sun(2.6,(.6,.8,1)); cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=768/400
Vh=np.c_[V,np.ones(n)]
def put(M):
    Q=np.einsum('vb,bij,vj->vi',w,np.stack([M[b] for b in B]),Vh)[:,:3]; me.vertices.foreach_set('co',Q.ravel()); me.update()
def camera(yaw,pit):
    y,p=math.radians(yaw),math.radians(pit); d=Vector((S_(y)*C_(p),-C_(y)*C_(p),S_(p))); c=Vector((0,0,.212)); cam.location=c+d*5; cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
    key_.rotation_euler=(math.radians(42),0,y-math.radians(35)); rim.rotation_euler=(math.radians(-60),0,y+math.radians(30))
if shots[0]=='weights':
    ca=me.color_attributes.new('w','FLOAT_COLOR','POINT'); rng=np.random.RandomState(3); pal=rng.rand(len(B),3); col=np.c_[w@pal,np.ones(n)]; ca.data.foreach_set('color',col.ravel().astype(np.float32))
    at=nt.nodes.new('ShaderNodeVertexColor'); at.layer_name='w'; nt.links.new(at.outputs[0],bs.inputs['Base Color']); shots=['idle:0:15:512:1','idle:180:15:512:1','idle:60:15:512:1']
for sh in shots:
    mode,yaw,pit,size,cnt=sh.split(':'); size,cnt=int(size),int(cnt); sc.render.resolution_x=sc.render.resolution_y=size; camera(float(yaw),float(pit))
    for i in range(cnt):
        put({'walk':walk,'attack':attack,'idle':idle}[mode](i/cnt if mode!='idle' else .25+.5*i/max(1,cnt-1))); sc.render.filepath=f'{out}_d{abs(int(yaw))}_{mode}_{i}.png'; bpy.ops.render.render(write_still=True)
