"""Puts photo-real faces with expressions on the three bodies: build.py <folder with A_calm.png, A_yell.png, ...> [only the maps|bodies].
Writes Resources/Players/face_<who>_<expression>.bytes and <build>_face.bytes, and takes stray skin texels off the gear in <build>_parts.bytes. See README.md."""
import io,os,struct,sys
import numpy as np,trimesh
from scipy import ndimage as nd
from PIL import Image,ImageDraw
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Assets/_Project/Resources/Players/')
def load(n):
    b=open(D+n+'_fgs.bytes','rb').read();nb,nv,ni=struct.unpack_from('<3i',b,4);o=16;names=[];rest=[]
    for _ in range(nb):
        l=b[o];names.append(b[o+1:o+1+l].decode());o+=1+l+4;rest.append(struct.unpack_from('<3f',b,o));o+=12
    def F(k,d):
        nonlocal o;a=np.frombuffer(b,'<f4',k*d,o).reshape(k,d).copy();o+=k*d*4;return a
    P=F(nv,3);N=F(nv,3);U=F(nv,2);B=np.frombuffer(b,'u1',nv*4,o).reshape(nv,4);o+=nv*4;W=F(nv,4)
    T=np.frombuffer(b,'<u2',ni,o).reshape(-1,3).astype(int)
    parts=np.asarray(Image.open(io.BytesIO(open(D+n+'_parts.bytes','rb').read())).convert('RGBA'))
    c=U[T].mean(1);s=parts.shape[0];k=parts[np.clip(((1-c[:,1])*s).astype(int),0,s-1),np.clip((c[:,0]*s).astype(int),0,s-1),0]//32
    return dict(names=names,rest=np.array(rest),P=P,N=N,U=U,B=B,W=W,T=T,part=k)
# canonical rows of the face maps (0 top, 1 chin)
EYE,NOSE,MO,CH=.42,.62,.75,1.
ROWS=dict(calm=(.745,.755),smile=(.735,.775),yell=(.725,.835))
# photo landmarks: centre x, half width at the eyes, then eye, nostrils, upper teeth edge, lower lip edge, chin (pixels)
PH={'A_calm':(640,237,278,405,488,492,675),'A_yell':(640,237,262,383,450,577,725),'A_smile':(640,237,271,390,459,499,677),
}
PH.update({
'B_calm':(643,200,301,417,488,492,643),'B_yell':(643,200,286,386,451,572,698),'B_smile':(643,200,293,403,466,500,653),
'C_calm':(640,198,309,422,485,489,660),'C_yell':(640,198,297,397,457,564,706),'C_smile':(640,198,302,412,466,492,668),
'D_calm':(642,230,298,433,511,515,698),'D_yell':(642,230,285,404,472,588,728),'D_smile':(642,230,291,419,479,519,692)})
EYEX=dict(A=.208,B=.22,C=.184,D=.196)
U0=.46;S=384;MEAN={}
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def maps(H):
    for k,(cx,hw,*ys) in PH.items():
        im=np.asarray(Image.open(f'{H}/{k}.png').convert('RGB')).astype(float);e=k.split('_')[1];a,b=ROWS[e]
        v=(np.arange(S)+.5)/S;top=ys[0]-EYE*(ys[1]-ys[0])/(NOSE-EYE)
        y=np.interp(v,[0,EYE,NOSE,a,b,CH],[top]+ys);u=(np.arange(S)+.5)/S;x=cx+(u-.5)/U0*hw
        Y,X=np.meshgrid(y,x,indexing='ij')
        o=np.stack([nd.map_coordinates(im[...,c],[Y.clip(0,719),X],order=1,mode='nearest') for c in range(3)],-1)
        # alpha = how much the skin tone may tint it: not the eyes, teeth or tongue
        U,Vv=np.meshgrid(u,v);ex=EYEX[k[0]]
        eye=np.minimum(((abs(U-.5)-ex)/.062)**2+((Vv-EYE)/.017)**2,9);m=ss(.7,1.5,eye)
        if e!='calm':
            hx=.15 if e=='yell' else .165;q=((U-.5)/hx)**2+((Vv-(a+b)/2)/((b-a)*.62))**2;m=m*ss(.75,1.3,q)
        sk=o[(eye>4)&(Vv>.45)&(Vv<.58)&(abs(U-.5)>.12)&(abs(U-.5)<.3)].mean(0);MEAN.setdefault(k[0],sk) if e=='calm' else 0
        Image.fromarray(np.dstack([o.clip(0,255),m*255]).astype('u1'),'RGBA').save(f'{D}face_{k}.bytes','PNG',optimize=True)
    print('mean skin for PlayerFace.cs',{k:v.round(0).astype(int).tolist() for k,v in MEAN.items()})
# eye, nose base and mouth heights on each body, half width at the eyes (metres)
BD=dict(line=(1.715,1.668,1.643,.083),middle=(1.7125,1.675,1.651,.070),lean=(1.710,1.664,1.635,.075))
NX,NY=24,34
# how far the chin cup drops: always, smile, yell
CUP=dict(line=(0,.001,.024),middle=(0,.001,.023),lean=(.006,.008,.026))
def patch(n):
    b=load(n);ye,yn,ym,hw=BD[n];hj=b['rest'][b['names'].index('Head')]
    c=b['P'][b['T']].mean(1);f=(b['part']==0)&(c[:,1]>hj[1]-.02)&(c[:,2]>hj[2]-.02)&(abs(c[:,0]-hj[0])<hw*1.15)
    m=trimesh.Trimesh(b['P'],b['T'][f],process=False);x0=0.
    G=.001;xs=np.arange(-.1,.1+G/2,G);ys=np.arange(1.56,1.80,G);X,Y=np.meshgrid(xs,ys)
    O=np.c_[X.ravel(),Y.ravel(),np.full(X.size,1.)];loc,ri,ti=m.ray.intersects_location(O,np.tile([0,0,-1.],(len(O),1)),multiple_hits=False)
    Z=np.full(X.size,np.nan);ok=m.face_normals[ti][:,2]>.05;Z[ri[ok]]=loc[ok,2];Z=Z.reshape(X.shape)
    # strays (bits of strap or padding in front of the skin), then the two halves together
    zm=np.nanmedian(Z[(abs(Y-ym-.004)<.004)&(abs(X)<.02)]);zb=np.nanmedian(Z[(abs(Y-ye-.02)<.006)&(abs(X)<.02)])
    Z[(Y<ym-.004)&(Z>zm-.1*(ym-Y))]=np.nan;Z[(Y>ye+.012)&(Z>zb+.003)]=np.nan
    med=nd.generic_filter(Z,np.nanmedian,size=13,mode='nearest');Z[abs(Z-med)>.006]=np.nan
    Z=np.nanmean(np.stack([Z,Z[:,::-1]]),0)
    bad=np.isnan(Z);idx=nd.distance_transform_edt(bad,return_distances=False,return_indices=True);far=nd.distance_transform_edt(bad)*G
    W=np.where(far<.012,1,0);ZF=Z[tuple(idx)]-.9*far;ZF=nd.gaussian_filter(ZF,1.6)
    # per-row half width where the skin turns away
    hwr=np.array([ (abs(xs[~bad[i]]).max() if (~bad[i]).any() else hw) for i in range(len(ys))]);hwr=nd.gaussian_filter1d(np.minimum(nd.median_filter(hwr,15),hw*1.03),5)
    sy=(ye-yn)/(NOSE-EYE);v=np.linspace(.19,1.,NY+1);yv=np.interp(v,[0,EYE,NOSE,MO,CH],[ye+EYE*sy,ye,yn,ym,ym-(CH-MO)*sy*.9])
    th=np.linspace(-1,1,NX+1)*np.radians(84)
    V,TH=np.meshgrid(v,th,indexing='ij');Yr=np.repeat(yv[:,None],NX+1,1);w=np.interp(yv,ys,hwr)[:,None];Xr=w*np.sin(TH)
    smp=lambda x,y:nd.map_coordinates(ZF,[(y-ys[0])/G,(x-xs[0])/G],order=1,mode='nearest')
    Zr=smp(Xr,Yr)+.0012
    Ut=.5+Xr/hw*U0
    T=[]
    for i in range(NY):
        for j in range(NX):
            a=i*(NX+1)+j;T+=[(a,a+NX+1,a+1),(a+1,a+NX+1,a+NX+2)]
    T=np.array(T);P=np.stack([Xr,Yr,Zr],-1)
    def expr(e):
        D=np.zeros_like(P);a,bb=ROWS[e];mid=np.exp(-(Xr/.027)**2)
        drop=dict(yell=.016,smile=.002)[e]
        s=(1-mid)*ss(.60,.98,V)+mid*ss(a,bb,V)
        D[...,1]-=drop*s;D[...,2]-=drop*.35*s
        half=dict(yell=.026,smile=.030)[e]
        inn=np.sqrt(np.clip(1-(Xr/half)**2,0,1))*np.exp(-(((V-(a+bb)/2)/((bb-a)*.46))**2)**2)
        D[...,2]-=inn*dict(yell=.006 if n=='lean' else .013,smile=.003)[e]
        ck=np.exp(-((abs(Xr)-.034)/.015)**2-((V-.60)/.07)**2);D[...,2]+=ck*dict(yell=.0025,smile=.0035)[e];D[...,1]+=ck*.0025
        # corners of the mouth pull back and up in a grin
        if e=='smile': co=np.exp(-((abs(Xr)-.03)/.008)**2-((V-.74)/.035)**2);D[...,1]+=co*.002;D[...,2]-=co*.001
        return D
    def nrm(p):
        q=p.reshape(-1,3);fn=np.cross(q[T[:,1]]-q[T[:,0]],q[T[:,2]]-q[T[:,0]]);N=np.zeros_like(q)
        for k in range(3):np.add.at(N,T[:,k],fn)
        return N/np.linalg.norm(N,axis=1)[:,None]
    N=nrm(P)
    if N[:,2].mean()<0:T=T[:,[0,2,1]];N=-N
    ex={e:expr(e) for e in('yell','smile')}
    nx={e:(lambda q:q if q[:,2].mean()>0 else -q)(nrm(P+d))-N for e,d in ex.items()}
    # old skin sinks behind the patch; the chin cup rides with the jaw
    B=b['P'];vs=np.zeros(len(B),bool);vs[b['T'][f].ravel()]=True;gear=np.zeros(len(B),bool);gear[b['T'][b['part']==5].ravel()]=True;vs&=~gear
    zf=smp(B[:,0],B[:,1]);sink=vs&(abs(B[:,0])<hw)&(B[:,1]<yv[0]-.004)&(B[:,1]>yv[-1]+.004)&(B[:,2]>zf-.02)&(B[:,2]<zf+np.where((abs(B[:,0])<.035)&(abs(B[:,1]-ym+.012)<.028),.012,.005))
    inner=gear&(abs(B[:,0])<.032)&(B[:,1]<ym)&(B[:,1]>ym-.05)&(B[:,2]<zf+.006)&(B[:,2]>zf-.02);print('inner',inner.sum());sink|=inner&(n!='lean')
    # everything near the chin moves with the jaw by how near it is, so nothing tears; the face cage further out stays
    yc=np.clip(B[:,1],yv[-1],yv[0]);dz=B[:,2]-np.interp(yc,yv[::-1],Zr[::-1,NX//2])
    cw=(1-ss(.045,.085,abs(B[:,0])))*(1-ss(.034,.050,dz))*ss(-.09,-.05,dz)*(1-ss(ym-.014,ym+.002,B[:,1]))*ss(*((1.583,1.622) if n=='lean' else (1.545,1.575)),B[:,1])*(B[:,2]>hj[2]);cup=cw>.02
    # bits of helmet, strap and cage that the body's part map calls skin
    ctr=b['P'][b['T']].mean(1);dc=ctr[:,2]-np.interp(np.clip(ctr[:,1],yv[-1],yv[0]),yv[::-1],Zr[::-1,NX//2])
    stray=(b['part']==0)&(ctr[:,1]>1.57)&((dc>.004)|(ctr[:,1]>yv[0]+.004)|(abs(ctr[:,0])>hw*1.25)|((ctr[:,1]<ym-.02)&(dc>-.004)&(n!='lean')))
    stray&=~sink[b['T']].any(1)
    print('stray',stray.sum())
    print(n,'face tris',len(T),'sink',sink.sum(),'cup',(cw>.02).sum(),'hw rows',hwr[[30,70,110,150,190]].round(3))
    f4=lambda a:np.asarray(a,'<f4').tobytes();keep=np.where(sink|(cw>.02))[0]
    deep=np.where((abs(B[:,0])<.034)&(abs(B[:,1]-ym+.014)<.032),.027,.014)   # further in behind the open mouth
    with open(f'{D}{n}_face.bytes','wb') as o:
        o.write(b'FAC1'+struct.pack('<ii',P.size//3,T.size)+f4(P)+f4(N)+f4(np.c_[Ut.ravel(),1-V.ravel()])+T.astype('<u2').tobytes())
        for e in('yell','smile'):o.write(f4(ex[e])+f4(nx[e]))
        # how the body under it moves: always, yell, smile (y down and a little back), and how far the old face goes in
        o.write(struct.pack('<i3f',len(keep),CUP[n][0],CUP[n][2],CUP[n][1]))
        for i in keep:o.write(struct.pack('<iff',i,cw[i],deep[i] if sink[i] else 0))
    gear_only(n,b,np.where(stray)[0])
def gear_only(n,b,stray):
    """Bits of helmet, strap and cage that the part map calls skin take the part and shade of the gear around them."""
    path=f'{D}{n}_parts.bytes';a=np.asarray(Image.open(io.BytesIO(open(path,'rb').read())).convert('RGB')).copy();s=a.shape[0]
    C=b['P'][b['T']].mean(1);ok=np.where((b['part']!=0)&(b['part']!=1)&(C[:,1]>1.55))[0]
    px=lambda t:np.c_[b['U'][b['T'][t]][:,0]*s,(1-b['U'][b['T'][t]][:,1])*s]
    for t in stray:
        q=ok[np.argsort(((C[ok]-C[t])**2).sum(1))[:5]];p=np.bincount(b['part'][q]).argmax()
        g=[a[int(y)%s,int(x)%s,1] for y,x in (px(k).mean(0)[::-1] for k in q)]
        m=Image.new('L',(s,s));ImageDraw.Draw(m).polygon([tuple(v) for v in px(t)],fill=1,outline=1);m=(np.asarray(m)>0)&(a[...,0]//32==0)
        a[m,0]=p*32+16;a[m,1]=max(int(np.median(g)),170)
    Image.fromarray(a).save(path,'PNG',optimize=True)
if __name__=='__main__':
    only=sys.argv[2] if len(sys.argv)>2 else ''
    if only!='bodies':maps(sys.argv[1])
    if only!='maps':[patch(n) for n in BD]
