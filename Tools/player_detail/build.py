import numpy as np, struct, fgs, tweak, ao
from PIL import Image
S=1024
SRC='/home/user/fg/Assets/_Project/Resources/Players/'
m=fgs.load('/tmp/pv/player_fgs_orig.bytes')
m2=tweak.tweak(m)
P=m2['pos'].astype(np.float64); N=m2['nrm'].astype(np.float64); T=m2['tri']; uv=m2['uv']
A=ao.vertex_ao(P,N,T)
attr=np.concatenate([P,N,A[:,None]],1)
X=uv[:,0]*S-0.5; Y=(1-uv[:,1])*S-0.5
out=np.zeros((S,S,7)); cov=np.zeros((S,S),bool)
for (a,b,c) in T:
    xa,xb,xc=X[a],X[b],X[c]; ya,yb,yc=Y[a],Y[b],Y[c]
    x0=max(int(np.floor(min(xa,xb,xc))),0); x1=min(int(np.ceil(max(xa,xb,xc))),S-1)
    y0=max(int(np.floor(min(ya,yb,yc))),0); y1=min(int(np.ceil(max(ya,yb,yc))),S-1)
    if x1<x0 or y1<y0: continue
    gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1))
    d=(yb-yc)*(xa-xc)+(xc-xb)*(ya-yc)
    if abs(d)<1e-12: continue
    l0=((yb-yc)*(gx-xc)+(xc-xb)*(gy-yc))/d; l1=((yc-ya)*(gx-xc)+(xa-xc)*(gy-yc))/d; l2=1-l0-l1
    ins=(l0>=-0.03)&(l1>=-0.03)&(l2>=-0.03)
    if not ins.any(): continue
    w=np.stack([np.clip(l0[ins],0,1),np.clip(l1[ins],0,1),np.clip(l2[ins],0,1)],1); w/=w.sum(1,keepdims=True)
    out[gy[ins],gx[ins]]=w@attr[[a,b,c]]; cov[gy[ins],gx[ins]]=True
pos=out[...,:3]; nrm=out[...,3:6]; nrm/=np.linalg.norm(nrm,axis=2,keepdims=True)+1e-9; aot=out[...,6]
parts_img=np.array(Image.open('/tmp/pv/parts_orig.png'))
part=np.minimum(parts_img[...,0]//32,7).astype(np.int32); shade=parts_img[...,1].astype(np.float64)
x,y,z=pos[...,0],pos[...,1],pos[...,2]
# --- clean the part map
head=cov&(y>1.5)
part[head&(part==5)&(y>1.56)&((z<0.07)|(y>1.79)|(nrm[...,1]>0.6))]=4
# the generated texture painted the shoulder pads like the helmet: on white away jerseys they came out team-colored
# and glossy. Anything labeled helmet that isn't on the head is jersey.
far=cov&(part==4)&((np.linalg.norm(pos-np.array([0.0,1.70,0.01]),axis=2)>0.2)|(y<1.53))
part[far]=1
# the chin cup: helmet paint on the chin read as paint on the face; it takes the face-mask color
rneck=np.hypot(x,z)
part[cov&(part==4)&(y<1.66)&(z>0.05)&(rneck<0.12)]=5
# the face mask: the source painted most of its bars like the shell; everything in front of the face opening is mask
part[cov&(part==4)&(np.abs(x)<0.115)&(y>1.57)&(y<1.755)&(z>0.095)&(nrm[...,2]>-0.3)&(nrm[...,1]>-0.5)]=5   # not the brow inside the shell (faces down/back)
# helmet paint on the jaw and the sides of the neck (inside the shell's opening) is skin
part[cov&(part==4)&(y<1.64)&(y>1.555)&(rneck<0.09)]=0
# upward-facing 'helmet' texels under the shell are the tops of the pads around the neck (glossy ragged ring)
part[cov&(part==4)&(y<1.6)&(nrm[...,1]>0.45)]=1          # stray face-mask flecks on the shell -> helmet
trim=np.zeros((S,S),np.int32)
collar=cov&(part==5)&(y<=1.56)
part[collar]=1                                     # V-neck: plain jersey (a trim collar came out ragged)
# --- jersey: smooth the baked shading on the torso (no muscle/nipple bumps through the pads)
from PIL import ImageFilter
def blur(a,r):
    im=Image.fromarray(np.clip(a,0,255).astype(np.uint8)); return np.array(im.filter(ImageFilter.GaussianBlur(r))).astype(np.float64)
jm=(part==1)&cov
num=blur(np.where(jm,shade,0),6); den=blur(jm*255.0,6)/255.0
sm=np.where(den>0.05,num/np.maximum(den,1e-3),shade)
tor=jm&(np.abs(x)<0.26)&(y>1.1)
shade=np.where(tor,shade*0.25+sm*0.75,shade)
# --- helmet stripe over the top, front to back
hel=cov&(part==4)
top=hel&(y>1.69)
trim[top&(np.abs(x)<0.036)]=2
trim[top&(np.abs(x)<0.021)]=1
# --- helmet side logos (decal coords in -1..1; both sides face forward)
LC=np.array([1.728,-0.03]); LR=0.066
dec=np.zeros((S,S,2))
side=hel&(np.abs(nrm[...,0])>0.45)&(np.abs(x)>0.06)
du=(z-LC[1])/LR; dv=(y-LC[0])/LR
lg=side&(np.abs(du)<1)&(np.abs(dv)<1)
trim[lg&(x>0)]=8; trim[lg&(x<0)]=9
dec[...,0]=np.where(lg,du,0); dec[...,1]=np.where(lg,dv,0)
# --- sleeve stripes: two bands just above the sleeve hem
J=m['rest']; nm=m['names']
for side_,sx in (('Left',-1),('Right',1)):
    a0=J[nm.index(side_+'Arm')]; a1=J[nm.index(side_+'ForeArm')]
    ax=a1-a0; L=np.linalg.norm(ax); ax/=L
    t=((pos-a0)@ax)
    radial=np.linalg.norm((pos-a0)-t[...,None]*ax,axis=2)
    arm=cov&(part==1)&(x*sx>0.2)&(radial<0.1)&(t>0.0)
    tend=np.percentile(t[arm],99.5)
    print(side_,'sleeve end t',round(tend,3),'of',round(L,3))
    trim[arm&(t>tend-0.085)&(t<tend-0.06)]=3
    trim[arm&(t>tend-0.055)&(t<tend-0.04)]=4
# --- pants: side stripe down the outer thigh, measured as arc length around the thigh's axis
pm=cov&(part==2)
for side_,sx in (('Left',-1),('Right',1)):
    h0=J[nm.index(side_+'UpLeg')]; k0=J[nm.index(side_+'Leg')]
    ax=k0-h0; Lg=np.linalg.norm(ax); ax/=Lg
    t=(pos-h0)@ax
    rv=(pos-h0)-t[...,None]*ax
    rad=np.linalg.norm(rv,axis=2)+1e-9
    out=np.array([sx,0.0,0.0]); out=out-(out@ax)*ax; out/=np.linalg.norm(out)
    ang=np.arccos(np.clip((rv@out)/rad,-1,1))
    arc=ang*rad
    leg=pm&(x*sx>0)&(t>0.03)&(t<Lg+0.06)&(rad<0.16)
    trim[leg&(arc<0.02)]=6
    trim[leg&(arc<0.009)]=5
# --- socks: two bands under the knee
sk=cov&(part==3)&(y>0.15)
trim[sk&(y>0.395)&(y<0.425)]=3
trim[sk&(y>0.437)&(y<0.452)]=4
# --- dilate everything a few texels past the UV islands (mip/bilinear bleed)
def dilate(arrs,mask,n=6):
    arrs=[a.copy() for a in arrs]; m_=mask.copy()
    for _ in range(n):
        for dy,dx in ((0,1),(0,-1),(1,0),(-1,0)):
            sh=np.roll(m_,(dy,dx),(0,1)); new=sh&~m_
            for a in arrs: a[new]=np.roll(a,(dy,dx),(0,1))[new]
            m_|=new
    return arrs
aot,trim,du_,dv_,shade,part=dilate([aot,trim,dec[...,0],dec[...,1],shade,part],cov)
np.savez_compressed('/tmp/pv/detail.npz',ao=aot,trim=trim,du=du_,dv=dv_,shade=shade,part=part,cov=cov)
# --- files: detail PNG (R=AO, G=trim*16, B,A=decal uv), cleaned part map, tweaked mesh
aon=np.clip(aot,0,1)
det=np.stack([aon*255,trim*16+8*(trim>0),(np.clip(du_,-1,1)+1)*127.5,(np.clip(dv_,-1,1)+1)*127.5],2)
Image.fromarray(np.clip(det,0,255).astype(np.uint8),'RGBA').save('/tmp/pv/player_detail.png')
pi=parts_img.copy(); pi[...,0]=part*32+16; pi[...,1]=np.clip(shade,0,255)
Image.fromarray(pi.astype(np.uint8)).save('/tmp/pv/player_parts_new.png')
# mesh bytes: same file, new positions/normals
b=bytearray(open('/tmp/pv/player_fgs_orig.bytes','rb').read())
o=4+12
for nmn in nm: o+=1+len(nmn.encode())+16
nv=len(P)
b[o:o+nv*12]=m2['pos'].astype('<f4').tobytes(); o+=nv*12
b[o:o+nv*12]=m2['nrm'].astype('<f4').tobytes()
open('/tmp/pv/player_fgs_new.bytes','wb').write(bytes(b))
print('done')
