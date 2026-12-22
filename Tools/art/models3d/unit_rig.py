"""Скелет, рухи й рендер лицаря, кістяка й лучника (усередині Blender).
blender -b -P unit_rig.py -- юніт префікс завдання…   завдання: рух:поворот:нахил:розмір:кадрів[:показати ваги]"""
import bpy,sys,os,math,numpy as np
from mathutils import Vector,Matrix
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from units import U
a=sys.argv[sys.argv.index('--')+1:]; unit,out=a[:2]; shots=a[2:]; RED='red' in out; cfg=U[unit]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=unit+'.glb')
ob=[o for o in bpy.data.objects if o.type=='MESH'][0]; bpy.context.view_layer.objects.active=ob; ob.select_set(True)
mw=ob.matrix_world.copy(); ob.parent=None; ob.matrix_world=Matrix(); ob.data.transform(mw)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
me=ob.data; d=np.load(unit+'_w.npz'); w=d['w']; drop=d['drop']; B=list(d['B'])
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
if drop.any():
    import bmesh
    b=bmesh.new(); b.from_mesh(me); b.verts.ensure_lookup_table(); bmesh.ops.delete(b,geom=[b.verts[i] for i in np.flatnonzero(drop)],context='VERTS'); b.to_mesh(me); b.free(); w=w[~drop]
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38))
n=len(me.vertices); assert n==len(w),(n,len(w)); V=np.empty(n*3); me.vertices.foreach_get('co',V); V=V.reshape(-1,3)
arr=lambda *v:np.array(v,float)
unitv=lambda v:v/max(np.linalg.norm(v),1e-9)
def rot3(rx=0,ry=0,rz=0): return np.array(Matrix.Rotation(rz,3,'Z')@Matrix.Rotation(ry,3,'Y')@Matrix.Rotation(rx,3,'X'))
R0=rot3(rz=math.radians(cfg['rot'])); cen=arr(*cfg['J']['pelvis'])*(1,1,0)
tr=lambda p:(np.asarray(p,float)-cen)@R0.T
V=tr(V); J={k:tr(p) for k,p in cfg['J'].items()}
# плащ і поли тримаються вгорі за тіло, а внизу вільні
for nm,par in(('cape','chest'),('tab','pelvis')):
    j=B.index(nm); sel=w[:,j]>.3
    if not sel.any(): continue
    zt=np.percentile(V[sel,2],97); zb=np.percentile(V[sel,2],3); q=np.clip((zt-V[:,2])/(zt-zb)*1.25,0,1); w[:,B.index(par)]+=w[:,j]*(1-q); w[:,j]*=q
    J[nm]=arr(0,J['chest'][1]+(.08 if nm=='cape' else -.08),zt)
def M4(r=np.eye(3),t=(0,0,0)): m=np.eye(4); m[:3,:3]=r; m[:3,3]=t; return m
def about(par,p,r): return par@M4(r,p-r@p)
ap=lambda m,p:(m@np.r_[p,1])[:3]
def minrot(u,v): return np.array(Vector(unitv(u)).rotation_difference(Vector(unitv(v))).to_matrix())
def limb(M,par,names,js,target,pole,end=None):
    """два суглоби: корінь за par, кінець у target, лікоть чи коліно в бік pole"""
    p0,k0,a0=js; P=M[par]; h=ap(P,p0); l1=np.linalg.norm(k0-p0); l2=np.linalg.norm(a0-k0); dv=target-h; L=min(max(np.linalg.norm(dv),abs(l1-l2)+.02),(l1+l2)*.998); u=unitv(dv); t=h+u*L
    c=np.clip((l1*l1+L*L-l2*l2)/(2*l1*L),-1,1); f=pole-u*(u@pole); f=unitv(f); k=h+u*l1*c+f*l1*math.sqrt(1-c*c)
    r=P[:3,:3]; r1=minrot(r@(k0-p0),k-h)@r; r2=minrot(r1@(a0-k0),t-k)@r1; r3=r2 if end is None else (end(r2) if callable(end) else end)
    M[names[0]]=M4(r1,h-r1@p0); M[names[1]]=M4(r2,k-r2@k0); M[names[2]]=M4(r3,t-r3@a0); return t
S_=math.sin; C_=math.cos; TAU=2*math.pi
hd=math.radians(cfg['head'])
def body(root,rr,chest,head):
    M={}; M['pelvis']=about(M4(t=root),J['pelvis'],rot3(*rr)); M['chest']=about(M['pelvis'],J['chest'],rot3(*chest)); M['head']=about(M['chest'],J['head'],rot3(head[0]+cfg.get('look',0),head[1],head[2]+hd)); return M
def legs(M,fl,fr,wide=1.):
    for s,ft in(('L',fl),('R',fr)):
        g=1 if s=='L' else -1; rest=J['an'+s]*(wide,0,1); rest[1]=J['pelvis'][1]
        limb(M,'pelvis',('th'+s,'sn'+s,'ft'+s),(J['hp'+s],J['kn'+s],J['an'+s]),rest+arr(*ft[:3]),arr(.22*g,-1,0),rot3(rx=ft[3]))
def cloth(M,cape,tab,side=0):
    if 'cape' in J: M['cape']=about(M['chest'],J['cape'],rot3(cape,side))
    if 'tab' in J: M['tab']=about(M['pelvis'],J['tab'],rot3(tab,side))
    for k_ in('cape','tab'): M.setdefault(k_,M['chest'])
def key(t,ks):   # ks: (час, значення…, крива); крива 0 — плавно, інакше степінь
    for (a_,u),(b_,v) in zip(ks,ks[1:]):
        if t<=b_:
            q=(t-a_)/(b_-a_); q=q*q*(3-2*q) if v[-1]==0 else q**v[-1]; return np.array([i+(j-i)*q for i,j in zip(u[:-1],v[:-1])])
    return np.array(ks[-1][1][:-1])
W=dict(knight=dict(A=.150,lift=.10,bob=.020,low=.035,lean=.13,tw=.13,arm=.07,wide=.9),imp=dict(A=.13,lift=.10,bob=.024,low=.035,lean=.12,tw=.22,arm=.07,wide=.85),archer=dict(A=.150,lift=.10,bob=.020,low=.035,lean=.13,tw=.13,arm=.075,wide=.85))[unit]
def foot(p):
    A=W['A']; p%=1
    if p<.56:
        q=p/.56; e=max(0,(q-.72)/.28)**1.5; return (0,-A+2*A*q,.045*e,-.30*max(0,1-q*6)+.42*e)
    q=(p-.56)/.44; e=q*q*(3-2*q); return (0,A-2*A*e,.045*(1-q)**2+W['lift']*S_(math.pi*q)**1.1,.42*(1-q)**2-.30*q*q)
sdir=None
if 'sword' in cfg: sdir=unitv(tr(cfg['sword'][1])-tr(cfg['sword'][0]))
restL=J['wrL'].copy(); restR=J['wrR'].copy()
PL=arr(.7,.75,-.2); PR=arr(-.7,.75,-.2)      # лікті: назовні й назад
GUARD=dict(knight=(arr(-.62,-.62,-.42),arr(.02,-.05,.03)),imp=(arr(-.45,-.42,.8),arr(.0,-.02,.02)),archer=(None,arr(0,0,0)))[unit]
def armsRest(M,sl=0,sr=0,up=0):
    c=M['chest']; dl=arr(0,-sl,abs(sl)*.35+up); dr=arr(0,-sr,abs(sr)*.35+up)+GUARD[1]
    limb(M,'chest',('uaL','faL','haL'),(J['shL'],J['elL'],J['wrL']),ap(c,restL+dl),c[:3,:3]@PL)
    e=None if GUARD[0] is None else (lambda r:minrot(r@sdir,c[:3,:3]@unitv(GUARD[0]+arr(0,-sr*2.2,sr*1.5)))@r)
    limb(M,'chest',('uaR','faR','haR'),(J['shR'],J['elR'],J['wrR']),ap(c,restR+dr),c[:3,:3]@PR,e)
def walk(t):
    s=S_(TAU*t); c=C_(TAU*(t-.03)); M=body((.018*S_(TAU*(t-.05)),0,-W['low']-W['bob']*C_(2*TAU*(t-.07))),(.04,.04*s,-W['tw']*c),(W['lean']+.03*C_(2*TAU*t),-.06*s,W['tw']*2.1*c),(-W['lean']*.9,.02*s,-W['tw']*1.1*c))
    legs(M,foot(t),foot(t+.5),W['wide']); armsRest(M,-W['arm']*c,W['arm']*c)
    cloth(M,.16+.07*S_(2*TAU*(t-.12)),.05+.10*S_(2*TAU*(t-.1)),.05*S_(TAU*(t-.15))); return M
def idle(t):
    s=S_(TAU*t); M=body((0,0,-.02+.005*s),(0,0,0),(.05+.02*s,0,0),(-.04-.015*s,0,0)); legs(M,(0,-.03,0,0),(0,.05,0,0),W['wide']); armsRest(M,.008*s,-.008*s,.006*s); cloth(M,.03+.02*s,.02*s); return M
def slash(t):
    imp=unit=='imp'; k=1. if not imp else .8; zz=J['shR'][2]
    # рука (x,y,z), напрям меча, нахил, поворот грудей, присід, крок уперед
    r0=[*(restR+GUARD[1]),*GUARD[0],.05,0,-.02,0]
    K=[(0,(*r0,0)),
       (.36,(-.17*k-.03,.07,zz+.17*k,-.35,.62,.70,-.14,-.55,-.005,.03,0)),
       (.43,(-.16*k-.03,.05,zz+.19*k,-.30,.50,.85,-.14,-.60,.0,.03,0)),
       (.47,(-.12*k,-.16*k,zz+.13*k,-.25,-.45,.85,.16,-.10,-.04,-.03,1.4)),
       (.50,(-.02*k,-.30*k,zz-.12*k,.05,-.95,-.10,.34,.34,-.07,-.06,1)),
       (.58,(.10*k,-.23*k,zz-.27*k,.62,-.60,-.50,.38,.52,-.08,-.06,.6)),
       (.70,(.09*k,-.21*k,zz-.27*k,.62,-.58,-.52,.32,.46,-.07,-.05,0)),
       (1,(*r0,0))]
    v=key(t,K); hand,dr,lean,tw,dn,fw=v[:3],unitv(v[3:6]),*v[6:]
    M=body((0,fw,dn),(lean*.3,0,tw*.35),(lean*.7,0,tw*.65),(-lean*.6,0,-tw*.8)); legs(M,(0,-.07,0,0),(0,.08,0,0),W['wide'])
    c=M['chest']; g=float(np.clip((t-.2)/.2,0,1)*np.clip((1-t)/.35,0,1)); H=M['pelvis'][:3,3]
    limb(M,'chest',('uaR','faR','haR'),(J['shR'],J['elR'],J['wrR']),hand+arr(0,fw,dn),arr(-.8,.45,-.3),lambda r:minrot(r@sdir,dr)@r)
    limb(M,'chest',('uaL','faL','haL'),(J['shL'],J['elL'],J['wrL']),ap(c,restL+arr(.02,-.02,.04)*g),c[:3,:3]@PL)
    sw=S_(TAU*(t-.45))*math.exp(-((t-.6)/.16)**2); cloth(M,.05+.35*sw,.12*sw,.10*sw); return M
# ---- лук: своя тятива і стріла
if 'bow' in cfg:
    tU,tD,gr=[tr(p) for p in cfg['bow'][:3]]; bf=R0@arr(*cfg['bow'][3]); cu=unitv(tU-tD); bf=unitv(bf-cu*(bf@cu)); Bf=np.stack([cu,bf,np.cross(cu,bf)],1)
def shoot(t):
    v=key(t,[(0,(0,0,0,0)),(.20,(1,0,0,0)),(.40,(1,1,0,0)),(.485,(1,1,0,0)),(.50,(1,0,1,1)),(.68,(1,0,.55,0)),(1,(0,0,0,0))]); up,dw,rel=v
    tw=-.85*up; M=body((0,-.01*up,-.02-.02*up),(0,0,tw*.35),(.05-.03*up-.05*rel,0,tw*.65),(-.04*(1-up),0,-tw)); legs(M,(0,-.08*up-.03,0,0),(0,.07*up+.04,0,0),W['wide']+.1*up)
    c=M['chest']; aimL=arr(.03,-.45,J['shL'][2]-.0); L=ap(c,restL)*(1-up)+aimL*up+arr(0,.0,.06*S_(math.pi*up)); want=np.stack([unitv(arr(.16,0,1)),arr(0,-1,0),np.cross(unitv(arr(.16,0,1)),arr(0,-1,0))],1)
    want[:,1]=np.cross(want[:,2],want[:,0]); wr=want@Bf.T
    def hl(r):
        A_=Matrix(r.tolist()).to_quaternion(); Z=Matrix(wr.tolist()).to_quaternion(); return np.array(A_.slerp(Z,up).to_matrix())
    limb(M,'chest',('uaL','faL','haL'),(J['shL'],J['elL'],J['wrL']),L,c[:3,:3]@(PL*(1-up))+arr(.5,.2,-.6)*up,hl)
    X=M['haL']; mid=(ap(X,tU)+ap(X,tD))/2; nock0=mid+arr(0,.01,0); face=ap(M['head'],J['head'])+arr(-.07,-.05,.035)
    nock=nock0*(1-dw)+face*dw; hR=ap(c,restR)*(1-up)+(nock+arr(-.01,.045,-.0))*up+arr(-.03,.12,.02)*rel*up
    if dw==0 and up>=1 and t<.5: hR=nock+arr(-.01,.045,0)
    limb(M,'chest',('uaR','faR','haR'),(J['shR'],J['elR'],J['wrR']),hR,arr(-.9,.6,.25)*up+c[:3,:3]@PR*(1-up))
    cloth(M,.04+.10*rel,.05*rel,0); M['_string']=nock if dw>0 else mid; M['_arrow']=(nock,unitv(aimL+arr(.0,-.3,.0)-nock)) if .1<t<.4999 and up>.6 else None; return M
# ---------- фарби
img=[i for i in bpy.data.images if i.size[0]>0][0]; px=np.empty(len(img.pixels),np.float32); img.pixels.foreach_get(px); px=px.reshape(-1,4); c=px[:,:3].astype(np.float64)
mx=c.max(1); mn=c.min(1); sat=(mx-mn)/np.maximum(mx,1e-3); blue=np.clip((c[:,2]-c[:,0]-.05)/.12,0,1)*np.clip((c[:,2]-c[:,1]*.86)/.06,0,1); glow=np.clip((c[:,1]-.42)/.2,0,1)*np.clip((c[:,2]-c[:,0]-.22)/.15,0,1)
gain=dict(knight=1.62,imp=1.5,archer=1.75)[unit]; l=c@arr(.3,.59,.11); c2=l[:,None]+(c-l[:,None])*1.18; c2=np.clip(c2*gain,0,None); c2=np.where(c2>.75,.75+.25*np.tanh((c2-.75)/.25),c2)
if RED:
    k_=np.maximum(blue,glow)[:,None]; red=np.stack([np.clip(c2[:,2]*1.02,0,1),c2[:,0]*.45+c2[:,1]*.16+.30*glow*c2[:,1],c2[:,0]*.45+c2[:,1]*.14+.12*glow*c2[:,1]],1); c2=c2*(1-k_)+red*k_
def image(name,rgb): i=bpy.data.images.new(name,img.size[0],img.size[1]); p=np.ones((len(rgb),4),np.float32); p[:,:3]=np.clip(rgb,0,1); i.pixels.foreach_set(p.ravel()); i.update(); i.pack(); return i
tex=image('col',c2); emi=image('em',c2*glow[:,None])
def mat(base=None,emit=None,rough=.7,st=0.):
    m=bpy.data.materials.new('m'); m.use_nodes=True; q=m.node_tree.nodes['Principled BSDF']; q.inputs['Roughness'].default_value=rough
    if base: q.inputs['Base Color'].default_value=(*base,1); q.inputs['Emission Color'].default_value=(*(emit or base),1); q.inputs['Emission Strength'].default_value=st
    return m
m=mat(); nt=m.node_tree; bs=nt.nodes['Principled BSDF']; t1=nt.nodes.new('ShaderNodeTexImage'); t1.image=tex; t2=nt.nodes.new('ShaderNodeTexImage'); t2.image=emi; nt.links.new(t1.outputs[0],bs.inputs['Base Color']); nt.links.new(t2.outputs[0],bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value=.8
k=bpy.data.materials.new('k'); k.use_nodes=True; nk=k.node_tree; nk.nodes.clear(); o_=nk.nodes.new('ShaderNodeOutputMaterial'); mix=nk.nodes.new('ShaderNodeMixShader'); geo=nk.nodes.new('ShaderNodeNewGeometry'); trn=nk.nodes.new('ShaderNodeBsdfTransparent'); e_=nk.nodes.new('ShaderNodeEmission'); e_.inputs[0].default_value=(.012,.01,.012,1)
nk.links.new(geo.outputs['Backfacing'],mix.inputs[0]); nk.links.new(e_.outputs[0],mix.inputs[1]); nk.links.new(trn.outputs[0],mix.inputs[2]); nk.links.new(mix.outputs[0],o_.inputs[0])
me.materials.clear(); me.materials.append(m); me.materials.append(k)
sd=ob.modifiers.new('o','SOLIDIFY'); sd.thickness=.0075; sd.offset=1; sd.use_flip_normals=True; sd.material_offset=1; sd.use_rim=False
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.eevee.taa_render_samples=24
wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; wd.node_tree.nodes['Background'].inputs[0].default_value=(.66,.72,.82,1); wd.node_tree.nodes['Background'].inputs[1].default_value=.6
def sun(e,col):
    l=bpy.data.lights.new('s','SUN'); l.energy=e; l.color=col; l.angle=.15; o=bpy.data.objects.new('s',l); sc.collection.objects.link(o); return o
key_,rim=sun(3.2,(1,.94,.83)),sun(2.4,(.6,.8,1)); cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=768/cfg['F']
def stick(name,r,ma):
    bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=r,depth=1); o=bpy.context.object; o.name=name; o.data.materials.append(ma); return o
def lay(o,p,q):
    v=Vector(q-p); o.location=Vector((p+q)/2); o.rotation_mode='QUATERNION'; o.rotation_quaternion=Vector((0,0,1)).rotation_difference(v); o.scale=(1,1,v.length)
if 'bow' in cfg:
    ws=mat((.85,.9,.95),st=.5); s1,s2=stick('s1',.0035,ws),stick('s2',.0035,ws); hot=(1.,.25,.16) if RED else (.25,.85,1.); ash=stick('a',.006,mat((.32,.18,.09))); ahd=stick('h',.013,mat(hot,st=1.2)); afl=stick('f',.012,mat(hot,st=.6)); extra=[s1,s2,ash,ahd,afl]
Vh=np.c_[V,np.ones(n)]
def put(M):
    if 'bow' in cfg:
        X=M['haL']; nk_=M.get('_string'); a_,b_=ap(X,tU),ap(X,tD); nk_=(a_+b_)/2 if nk_ is None else nk_; lay(s1,a_,nk_); lay(s2,nk_,b_); ar=M.get('_arrow')
        for o in(ash,ahd,afl): o.hide_render=ar is None
        if ar: p,q=ar; lay(ash,p,p+q*.40); lay(ahd,p+q*.38,p+q*.45); lay(afl,p+q*.01,p+q*.07)
    Q=np.einsum('vb,bij,vj->vi',w,np.stack([M[b] for b in B]),Vh)[:,:3]; me.vertices.foreach_set('co',Q.ravel()); me.update()
def camera(yaw,pit):
    y,p=math.radians(yaw),math.radians(pit); dd=Vector((S_(y)*C_(p),-C_(y)*C_(p),S_(p))); cc=Vector((0,0,cfg['zg']+208/(cfg['F']*math.cos(math.radians(38))))); cam.location=cc+dd*5; cam.rotation_euler=(-dd).to_track_quat('-Z','Y').to_euler()
    key_.rotation_euler=(math.radians(42),0,y-math.radians(35)); rim.rotation_euler=(math.radians(-60),0,y+math.radians(30))
attack=shoot if 'bow' in cfg else slash
def restpose(t): return {b:np.eye(4) for b in B}
if shots[-1]=='weights':
    shots=shots[:-1]; ca=me.color_attributes.new('w','FLOAT_COLOR','POINT'); pal=np.random.RandomState(5).rand(len(B),3)**1.5; ca.data.foreach_set('color',np.c_[w@pal,np.ones(n)].ravel().astype(np.float32)); at=nt.nodes.new('ShaderNodeVertexColor'); at.layer_name='w'; nt.links.new(at.outputs[0],bs.inputs['Base Color'])
for sh in shots:
    mode,yaw,pit,size,cnt=sh.split(':')[:5]; size,cnt=int(size),int(cnt); sc.render.resolution_x=sc.render.resolution_y=size; camera(float(yaw),float(pit))
    for i in range(cnt):
        put(dict(walk=walk,attack=attack,idle=idle,rest=restpose)[mode](i/cnt if mode!='idle' else .25+.5*i/max(1,cnt-1))); sc.render.filepath=f'{out}_d{abs(int(yaw))}_{mode}_{i}.png'; bpy.ops.render.render(write_still=True)
