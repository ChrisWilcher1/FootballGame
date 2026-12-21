# geometry tweaks on the rest-pose player mesh: shoulder pads, smoother padded chest, bigger helmet
import fgs, numpy as np
from PIL import Image
def vertex_parts(m):
    p=np.array(Image.open('/tmp/pv/parts_orig.png'))[...,0]//32; H,W=p.shape; uv=m['uv']
    r=np.clip(((1-uv[:,1])*H).astype(int),0,H-1); c=np.clip((uv[:,0]*W).astype(int),0,W-1)
    return np.minimum(p[r,c],7)
def weld(P):
    key=np.round(P*2000).astype(np.int64)
    _,inv=np.unique(key,axis=0,return_inverse=True); return inv.ravel()
def normals(P,T,inv):
    n=np.zeros((inv.max()+1,3))
    f=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]])
    for k in range(3): np.add.at(n,inv[T[:,k]],f)
    n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12
    return n[inv]
def tweak(m, pads=0.035, helmet=1.06, smooth=6):
    P=m['pos'].astype(np.float64).copy(); N=m['nrm'].astype(np.float64); T=m['tri']
    part=vertex_parts(m); inv=weld(P)
    # masks are per welded vertex: a UV seam's copies must all move together, or the seam opens (Dec 21 gaps)
    def wmask(mk):
        w_=np.zeros(inv.max()+1,bool); np.logical_or.at(w_,inv,mk); return w_[inv]
    jersey=wmask(part==1)
    # 1) chest/back smoothing (pads under the jersey hide the muscle bumps)
    torso=jersey&(P[:,1]>1.12)&(P[:,1]<1.52)&(np.abs(P[:,0])<0.24)
    # adjacency on welded ids
    nw=inv.max()+1; nb=[set() for _ in range(nw)]
    for a,b,c in inv[T]:
        nb[a].update((b,c)); nb[b].update((a,c)); nb[c].update((a,b))
    Wp=np.zeros((nw,3)); cnt=np.zeros(nw); np.add.at(Wp,inv,P); np.add.at(cnt,inv,1); Wp/=cnt[:,None]
    tw=np.zeros(nw,bool); tw[inv[torso]]=True
    for it in range(smooth):
        avg=np.array([Wp[list(s)].mean(0) if s else Wp[i] for i,s in enumerate(nb)])
        Wp[tw]=Wp[tw]*0.5+avg[tw]*0.5
    P[torso]=Wp[inv[torso]]
    # 2) shoulder pads: jersey bulges out over the shoulders and upper chest/back
    wN=normals(P,T,inv)
    for sx in (-1,1):
        c=np.array([0.19*sx,1.46,0.0])
        d=P-c; w=np.exp(-(d[:,0]**2/0.13**2+d[:,1]**2/0.11**2+d[:,2]**2/0.2**2))
        w*=jersey
        P+=wN*(pads*w)[:,None]+np.array([0.012*sx,0.006,0])*w[:,None]
    # 3) helmet a little bigger (real helmets dwarf the head)
    hm=wmask(((part==4)|(part==5))&(P[:,1]>1.5))
    c=np.array([0.0,1.70,0.01]); P[hm]=c+(P[hm]-c)*helmet
    Nn=normals(P,T,inv)
    changed=torso|hm|(np.linalg.norm(P-m['pos'],axis=1)>1e-5)
    N2=N.copy(); N2[changed]=Nn[changed]
    out=dict(m); out['pos']=P.astype(np.float32); out['nrm']=N2.astype(np.float32); out['part']=part
    return out
