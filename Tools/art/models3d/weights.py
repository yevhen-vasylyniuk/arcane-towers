# ваги кісток: відстань усередині тіла (по заповнених клітинках), щоб меч не липнув до ноги, а плащ до руки
import numpy as np,sys,time
from scipy import ndimage as N,sparse as sp
from scipy.sparse.csgraph import dijkstra,connected_components
from units import U
B=['pelvis','chest','head']+[b+s for s in 'LR' for b in('ua','fa','ha','th','sn','ft')]+['cape','tab']
for u in sys.argv[1:]:
    t0=time.time(); c=U[u]; J={k:np.array(v) for k,v in c['J'].items()}; d=np.load(u+'_mesh.npz'); V,T=d['V'],d['T']
    if 'bow' in c:   # стара уривчаста тятива: дуже тонкі шматки перед тілом
        a,b_,e=V[T[:,0]],V[T[:,1]],V[T[:,2]]; ar=np.linalg.norm(np.cross(b_-a,e-a),axis=1)/2; ct=(a+b_+e)/3
        from scipy.spatial import cKDTree
        k=cKDTree(ct); s=np.array([ar[i].sum() for i in k.query_ball_point(V,.018)]); drop=(s<.00085)&(V[:,1]<-.085)&(V[:,2]<.33)&(V[:,2]>-.21)&(V[:,0]>-.09)&(V[:,0]<.27); print('тятива, вершин:',drop.sum())
    else: drop=np.zeros(len(V),bool)
    h=.009; o=V.min(0)-2*h; n=((V.max(0)-o)/h).astype(int)+3; g=np.zeros(n,bool)
    r=np.array([(i,j) for i in range(9) for j in range(9-i)])/8.; keep=~drop[T].any(1)
    for i,j in r: P=V[T[keep,0]]*(1-i-j)+V[T[keep,1]]*i+V[T[keep,2]]*j; q=((P-o)/h).astype(int); g[q[:,0],q[:,1],q[:,2]]=1
    g=N.binary_fill_holes(g)
    idx=-np.ones(n,int); idx[g]=np.arange(g.sum()); m=g.sum(); I,K,D=[],[],[]
    for dx in(-1,0,1):
        for dy in(-1,0,1):
            for dz in(-1,0,1):
                if (dx,dy,dz)<=(0,0,0): continue
                s1=tuple(slice(max(0,-e),n[i]-max(0,e)) for i,e in enumerate((dx,dy,dz))); s2=tuple(slice(max(0,e),n[i]+min(0,e)) for i,e in enumerate((dx,dy,dz)))
                a,b_=idx[s1],idx[s2]; k=(a>=0)&(b_>=0); I.append(a[k]); K.append(b_[k]); D.append(np.full(k.sum(),h*np.sqrt(dx*dx+dy*dy+dz*dz)))
    G=sp.coo_matrix((np.concatenate(D),(np.concatenate(I),np.concatenate(K))),shape=(m,m)).tocsr(); ce=np.argwhere(g)*h+o+h/2
    seg={b:[tuple(x) for x in c['X'].get(b,[])] for b in B}
    def add(b,p,q): seg[b].append((*p,*q))
    add('chest',J['chest'],J['head']); add('pelvis',J['pelvis'],J['chest'])
    for s in 'LR':
        add('ua'+s,J['sh'+s],J['el'+s]); add('fa'+s,J['el'+s],J['wr'+s]); add('th'+s,J['hp'+s],J['kn'+s]); add('sn'+s,J['kn'+s],J['an'+s]); add('ft'+s,J['an'+s],J['to'+s])
        if not seg['ha'+s]: add('ha'+s,J['wr'+s],J['wr'+s]+(0,0,-.03))
    vi=((V-o)/h).astype(int); vv=idx[vi[:,0],vi[:,1],vi[:,2]]; E=np.full((len(V),len(B)),9.)
    from scipy.spatial import cKDTree
    kd=cKDTree(ce); bad=vv<0; vv[bad]=kd.query(V[bad])[1]
    for j,b in enumerate(B):
        if not seg[b]: continue
        pts=np.concatenate([np.array(s_[:3])+(np.array(s_[3:])-s_[:3])*np.linspace(0,1,40)[:,None] for s_ in seg[b]]); dd,ii=kd.query(pts); src=np.unique(ii[dd<.05])
        ge=dijkstra(G,directed=False,indices=src,min_only=True)[vv]; eu=cKDTree(pts).query(V)[0]
        E[:,j]=np.where(np.isfinite(ge),np.maximum(ge,eu),eu+.12)
    mn=E.min(1,keepdims=True); w=np.exp(-(E-mn)/.011); w[w<.03]=0; w/=w.sum(1,keepdims=True)
    # згладжування по сітці
    ed=np.unique(np.sort(np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1),axis=0); A=sp.coo_matrix((np.ones(len(ed)*2),(np.r_[ed[:,0],ed[:,1]],np.r_[ed[:,1],ed[:,0]])),shape=(len(V),)*2).tocsr(); dg=np.maximum(np.asarray(A.sum(1)).ravel(),1)
    for _ in range(3): w=.5*w+.5*(A@w)/dg[:,None]
    np.savez_compressed(u+"_w.npz",w=w.astype(np.float32),drop=drop,B=B); print(u,'клітинок',m,'сек %.1f'%(time.time()-t0),dict(zip(B,(w.argmax(1)[:,None]==np.arange(len(B))).sum(0))))
