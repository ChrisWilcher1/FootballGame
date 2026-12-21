# per-vertex ambient occlusion by marching rays through a voxelized surface
import numpy as np
def vertex_ao(P,N,T,res=0.012,rays=48,maxd=0.30,seed=1):
    lo=P.min(0)-0.05; dims=np.ceil((P.max(0)+0.05-lo)/res).astype(int)+1
    occ=np.zeros(dims,bool)
    # surface samples
    k=8; us=[]
    for i in range(k+1):
        for j in range(k+1-i): us.append((i/k,j/k))
    us=np.array(us)
    A,B,C=P[T[:,0]],P[T[:,1]],P[T[:,2]]
    for a,b in us:
        pts=A*(1-a-b)[...,None] if False else A*(1-a-b)+B*a+C*b
        idx=((pts-lo)/res).astype(int); occ[idx[:,0],idx[:,1],idx[:,2]]=True
    rng=np.random.default_rng(seed)
    # cosine-weighted directions around +z, rotated per vertex
    u1=rng.random(rays); u2=rng.random(rays)
    r=np.sqrt(u1); th=2*np.pi*u2
    local=np.stack([r*np.cos(th),r*np.sin(th),np.sqrt(1-u1)],1)
    n=N/np.linalg.norm(N,axis=1,keepdims=True)
    t=np.cross(n,np.where(np.abs(n[:,[0]])>0.9,[[0,1,0]],[[1,0,0]])); t/=np.linalg.norm(t,axis=1,keepdims=True)
    bt=np.cross(n,t)
    dirs=local[None,:,0,None]*t[:,None]+local[None,:,1,None]*bt[:,None]+local[None,:,2,None]*n[:,None]  # V,R,3
    steps=np.arange(2.5*res,maxd,res*0.8)
    hit=np.zeros(dirs.shape[:2],bool)
    for s in steps:
        q=P[:,None,:]+n[:,None,:]*res*1.2+dirs*s
        idx=((q-lo)/res).astype(int)
        ok=np.all((idx>=0)&(idx<dims),axis=2)
        idx=np.clip(idx,0,dims-1)
        h=occ[idx[...,0],idx[...,1],idx[...,2]]&ok
        # nearer hits count more (soft falloff)
        hit|=h
    return 1-hit.mean(1)
