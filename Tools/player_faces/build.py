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
    P=F(nv,3);N=F(nv,3);U=F(nv,2);at=o;B=np.frombuffer(b,'u1',nv*4,o).reshape(nv,4);o+=nv*4;W=F(nv,4)
    T=np.frombuffer(b,'<u2',ni,o).reshape(-1,3).astype(int)
    parts=np.asarray(Image.open(io.BytesIO(open(D+n+'_parts.bytes','rb').read())).convert('RGBA'))
    c=U[T].mean(1);s=parts.shape[0];k=parts[np.clip(((1-c[:,1])*s).astype(int),0,s-1),np.clip((c[:,0]*s).astype(int),0,s-1),0]//32
    return dict(at=at,names=names,rest=np.array(rest),P=P,N=N,U=U,B=B,W=W,T=T,part=k)
def rigid(n):
    """The helmet, its cage and straps, and the face in it turn with the head as one hard piece; the neck bends below them."""
    b=load(n);H=b['names'].index('Head');K=b['names'].index('neck');P,T,pt=b['P'],b['T'],b['part'];hj=b['rest'][H]
    hard=np.zeros(len(P),bool);hard[T[np.isin(pt,(4,5))].ravel()]=True;hard=hard&(P[:,1]>1.555)&(abs(P[:,0])<.17)|(P[:,1]>1.64)&(abs(P[:,0])<.17)
    chin=BD[n][2]-.05;up=ss(chin-.07,chin-.012,P[:,1]+.25*np.clip(hj[2]-P[:,2],0,.06));skin=np.zeros(len(P),bool);skin[T[pt==0].ravel()]=True;skin&=(abs(P[:,0])<.12)&(up>0)
    k=np.where(hard,1.,np.where(skin,up,0.))
    _,inv=np.unique(P.round(5),axis=0,return_inverse=True);inv=inv.ravel();m=np.zeros(inv.max()+1);np.maximum.at(m,inv,k);k=m[inv]   # both sides of a texture seam move alike
    W,J=b['W'].astype(float),b['B'].copy()
    for i in np.where(k>0)[0]:
        d={}
        for j,w in zip(J[i],W[i]):d[int(j)]=d.get(int(j),0)+w*(1-k[i])
        d[H]=d.get(H,0)+k[i];q=sorted(((w,j) for j,w in d.items() if w>1e-4),reverse=True)[:4];t=sum(w for w,_ in q);q+=[(0,0)]*(4-len(q))
        W[i]=[w/t for w,_ in q];J[i]=[j for _,j in q]
    path=D+n+'_fgs.bytes';r=bytearray(open(path,'rb').read());a=b['at'];r[a:a+len(P)*20]=J.astype('u1').tobytes()+W.astype('<f4').tobytes();open(path,'wb').write(r)
    print(n,'points that turn with the head',int((k>=1).sum()),'bending',int(((k>0)&(k<1)).sum()))
def sleeves(n,rounds=10):
    """Meshy's weights jump from point to point round the shoulder, which tears the sleeve when an arm goes up: even them out."""
    b=load(n);N=b['names'];P,T=b['P'],b['T'];_,inv=np.unique(P.round(4),axis=0,return_inverse=True);inv=inv.ravel();m=inv.max()+1
    full=np.zeros((len(P),len(N)))
    for c in range(4):np.add.at(full,(np.arange(len(P)),b['B'][:,c]),b['W'][:,c])
    cnt=np.bincount(inv,minlength=m);Q=np.zeros((m,3));F=np.zeros((m,len(N)));np.add.at(Q,inv,P);np.add.at(F,inv,full);Q/=cnt[:,None];F/=cnt[:,None];F0=F.copy()
    e=inv[np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]])];e=e[e[:,0]!=e[:,1]];e=np.unique(np.sort(e,1),axis=0);deg=np.bincount(e.ravel(),minlength=m).clip(1)
    k=np.zeros(m)
    for s in('Left','Right'):k=np.maximum(k,1-ss(.11,.19,np.linalg.norm(Q-b['rest'][N.index(s+'Arm')],axis=1)))
    for _ in range(rounds):
        A=np.zeros_like(F);np.add.at(A,e[:,0],F[e[:,1]]);np.add.at(A,e[:,1],F[e[:,0]]);F+=(.6*k)[:,None]*(A/deg[:,None]-F)
    hit=(abs(F-F0).sum(1)>1e-4)[inv];W,J=b['W'].astype(float),b['B'].copy();G=F[inv]
    o=np.argsort(-G,1)[:,:4];w=np.take_along_axis(G,o,1);w[w<1e-4]=0;w/=w.sum(1,keepdims=True);W[hit]=w[hit];J[hit]=np.where(w>0,o,0)[hit]
    path=D+n+'_fgs.bytes';r=bytearray(open(path,'rb').read());a=b['at'];r[a:a+len(P)*20]=J.astype('u1').tobytes()+W.astype('<f4').tobytes();open(path,'wb').write(r)
    print(n,'points evened out round the shoulders',int(hit.sum()))
def texels(b,keep,s=1024,pad=1.5):
    UV=np.c_[b['U'][:,0]*s,(1-b['U'][:,1])*s];out=[]
    for t in np.where(keep)[0]:
        a=UV[b['T'][t]];x0,y0=np.floor(a.min(0)-pad).astype(int);x1,y1=np.ceil(a.max(0)+pad).astype(int)
        X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1));p=np.c_[X.ravel()+.5,Y.ravel()+.5]
        M=np.array([a[1]-a[0],a[2]-a[0]]).T;d=np.linalg.det(M)
        if abs(d)<1e-9:continue
        q=(p-a[0])@np.linalg.inv(M).T;w=np.c_[1-q.sum(1),q];h=min(1.,pad*max(np.linalg.norm(a[1]-a[0]),np.linalg.norm(a[2]-a[1]),np.linalg.norm(a[0]-a[2]))/abs(d))
        k=w.min(1)>-h;
        if k.any():out.append((X.ravel()[k]%s,Y.ravel()[k]%s,np.full(k.sum(),t),np.clip(w[k],0,1)/np.clip(w[k],0,1).sum(1,keepdims=True),w[k].min(1)))
    return [np.concatenate(c) for c in zip(*out)]
CUFF=dict(line=.135,middle=.085,lean=.065)   # shoulder joint to the end of the sleeve, along the arm
RIDE=dict(line=0,middle=.02,lean=.02)   # how much shorter the sleeve is under the arm
def cuffs(n):
    """The part map runs the jersey down the inside of the arm, where it lay against the chest: past the cuff an arm is skin."""
    b=load(n);N=b['names'];P,T=b['P'],b['T'];f=np.zeros((len(P),len(N)))
    for c in range(4):np.add.at(f,(np.arange(len(f)),b['B'][:,c]),b['W'][:,c])
    pa,da,na=(f'{D}{n}_{k}.bytes' for k in('parts','detail','normal'));m=np.asarray(Image.open(na).convert('RGB')).copy();a=np.asarray(Image.open(pa).convert('RGB')).copy();d=np.asarray(Image.open(da).convert('RGBA')).copy();c=0
    for s in('Left','Right'):
        J,E=(b['rest'][N.index(s+k)] for k in('Arm','ForeArm'));u=(E-J)/np.linalg.norm(E-J);L=sum(f[:,N.index(s+k)] for k in('Arm','ForeArm','Hand'))
        x,y,t,w,_=texels(b,(L[T].max(1)>.3)&(np.linalg.norm(P[T].mean(1)-J,axis=1)<.3),a.shape[0])
        q=np.einsum('ij,ijk->ik',w,P[T[t]])-J;h=q@u;r=np.linalg.norm(q-h[:,None]*u,axis=1);l=(w*L[T[t]]).sum(1)
        o=(q-h[:,None]*u)[:,0]*np.sign(J[0])/np.maximum(r,1e-6)   # 1 outside of the arm, -1 against the chest: the hem rides up there
        k=(l>np.where(r<.095,np.interp(o,(-.75,-.45),(.42,.5)),.5))&(h>CUFF[n]-RIDE[n]*np.clip((.25-o)/.4,0,1))&(r<.115)&((h>CUFF[n])|(d[y,x,1]<8));x,y=x[k],y[k];k=a[y,x,0]//32==1;x,y=x[k],y[k];a[y,x]=(16,255,0);d[y,x,1]=0;c+=len(x)
        m[y,x]=(128,128,255);d[y,x,0]=np.maximum(d[y,x,0],200)
        q=P-J;h=q@u;R=q-h[:,None]*u;r=np.linalg.norm(R,axis=1);o=R[:,0]*np.sign(J[0])/np.maximum(r,1e-6);k=(L>.42)&(h>CUFF[n]-.02)&(h<.26)&(r<.115)&(o<.3)   # crumpled where it met the chest: light it as a round arm
        g=(np.interp(o,(-.2,.3),(1,0))*np.interp(h,(.18,.26),(1,0))*np.interp(L,(.42,.5),(.5,1)))[k,None];v=b['N'][k]*(1-g)+R[k]/r[k,None]*g;b['N'][k]=v/np.linalg.norm(v,axis=1,keepdims=True)
    path=D+n+'_fgs.bytes';e=bytearray(open(path,'rb').read());w0=b['at']-len(P)*20;e[w0:w0+len(P)*12]=b['N'].astype('<f4').tobytes();open(path,'wb').write(e)
    Image.fromarray(m).save(na,'PNG',optimize=True);Image.fromarray(a).save(pa,'PNG',optimize=True);Image.fromarray(d).save(da,'PNG',optimize=True);print(n,'jersey on the arm past the cuff, painted skin',c,'texels')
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
        # past the edge of the jaw is the wall behind him: mirror the last of the skin there instead
        wall=nd.median_filter(im[...,0]-im[...,2],9)<14
        for i in np.where(v>.62)[0]:
            for sd in(1,-1):
                xs=np.arange(int(.5*hw),int(1.15*hw));q=np.where(wall[min(int(y[i]),719),(cx+sd*xs).clip(0,1279)])[0]
                if len(q):e=xs[q[0]]-9;o=sd*(X[i]-cx);X[i]=np.where(o>e,cx+sd*(e-.6*(o-e)),X[i])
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
REF={}
CUP=dict(line=(0,.001,.024),middle=(0,.001,.023),lean=(.006,.012,.032))
def grid(P,uv0,flip):
    """Triangles of a (rows, columns, 3) sheet; uv x = uv0 marks it for the shader and the bone."""
    R,C=P.shape[:2];T=[]
    for i in range(R-1):
        for j in range(C-1):
            a=i*C+j;q=[(a,a+1,a+C),(a+1,a+C+1,a+C)];T+=[t[::-1] for t in q] if flip else q
    T=np.array(T);V=P.reshape(-1,3);f=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]);N=np.zeros_like(V)
    for k in range(3):np.add.at(N,T[:,k],f)
    u,v=np.meshgrid(np.linspace(0,1,C),np.linspace(0,1,R));return V,N/np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None],np.c_[uv0+.5*u.ravel(),v.ravel()],T
def lining(b,smp,ys,hwr,yv,hw,low,gap):
    """What closes the helmet around the face: a cushion from each cheek to the shell, and the dark inside of the collar."""
    m=trimesh.Trimesh(b['P'],b['T'],process=False);out=[]
    shell=m.submesh([np.where(np.isin(b['part'],(4,5)))[0]],append=True,repair=False)
    yp=np.linspace(yv[0]+.012,yv[-1]+low,19);zc=np.array([smp(np.array([hw*.86]),np.array([min(max(y,yv[-1]+.006),yv[0]-.004)]))[0] for y in yp]);zc=nd.gaussian_filter1d(nd.median_filter(zc,5),1.5)
    k=(yp-yp[-1])/(yp[0]-yp[-1])                                  # 1 at the brow, 0 under the jaw
    for sx in(1,-1):
        o=[]
        for y,z in zip(yp,zc):                                      # the shell's outer wall at this height
            l,_,_=shell.ray.intersects_location(np.array([[sx*.2,y,z-.012]]),[[-sx,0,0]]);h=abs(l[:,0]) if len(l) else [];o.append(max(h)-.006 if len(h) and max(h)>.085 else np.nan)
        o=np.array(o);ok=~np.isnan(o);o=np.interp(yp,yp[ok][::-1],o[ok][::-1]);o=np.minimum(nd.gaussian_filter1d(nd.median_filter(o,5),1.2),.118)
        o=np.where(yp<yv[-1]+.03,np.minimum(o,.088+.5*np.maximum(yp-yv[-1],0)),o)
        puff=.0035*abs(np.sin(np.pi*(k*3)))**.5                    # three cushions, one over the other
        rows=[]
        for y,z,w,pf in zip(yp,zc,o,puff):
            a=hw*.84;d=.2+.8*ss(.0,.05,y-yv[-1]);rows.append([(a,y,z-.004),(a+.003,y,z+.002+pf*.6),(a+.010,y,z+.004+pf),(a+.55*(w-a),y,z+.001+pf),(w-.008,y,z-.004+pf*.5),(w,y,z-.012),(w-.001,y,z-.012-.023*d),(w-.006,y,z-.012-.053*d)])
        g=np.array(rows);g[...,0]*=sx;out.append(grid(g,2.,sx>0))
    # the inside of the collar, seen only from inside: without it you look through the jersey beside his neck
    nk=b['rest'][b['names'].index('neck')];hd=b['rest'][b['names'].index('Head')];cz=.5*(nk[2]+hd[2])
    V=b['P'][np.unique(b['T'][b['part']==1])]-[0,0,cz];R=np.hypot(V[:,0],V[:,2]);V=V[(V[:,1]>1.42)&(R<.15)];R=np.hypot(V[:,0],V[:,2]);A=np.arctan2(V[:,0],V[:,2])
    an=np.linspace(0,2*np.pi,25)[:-1];top=[]
    for t in an:
        k=np.where(np.cos(A-t)>np.cos(.16))[0]
        if not len(k):top.append((np.nan,np.nan));continue        # the V at his throat
        q=k[(V[k,1]-.5*R[k]).argmax()];top.append((R[q],V[q,1]))
    top=np.array(top);ok=~np.isnan(top[:,0]);top=np.stack([np.interp(an,an[ok],top[ok,c],period=2*np.pi) for c in(0,1)],1)
    top=np.c_[nd.gaussian_filter1d(nd.median_filter(top[:,0],3,mode='wrap'),.7,mode='wrap'),nd.gaussian_filter1d(nd.minimum_filter1d(top[:,1],3,mode='wrap'),.7,mode='wrap')]
    ring=[[((q+dr)*f*np.sin(t),max(y+dy,1.40),cz+(q+dr)*f*np.cos(t)) for t,(q,y) in zip(an,top)] for dr,f,dy in((.002-gap,1,-.004),(.006-2*gap,1,-.03),(.004-2*gap,1,-.07),(0,.15,-.09))]
    ring=np.array(ring);out.append(grid(np.concatenate([ring,ring[:,:1]],1),3.,False))
    if (out[-1][1][:,[0,2]]*(out[-1][0][:,[0,2]]-[0,cz])).sum()>0:out[-1]=grid(np.concatenate([ring,ring[:,:1]],1),3.,True)
    return out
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
    if n=='middle':REF.update(Z=ZF,yv=yv,v=v,hw=hw,hwr=hwr)
    if n=='lean':
        # this helmet's jaw pads and strap hide his cheeks, so the front scan finds them instead: take the middle man's relief, sized to this head
        q=np.interp(np.interp(ys,yv[::-1],v[::-1]),v,REF['yv']);Yq,Xq=np.meshgrid(q,xs*REF['hw']/hw,indexing='ij')
        ref=nd.map_coordinates(REF['Z'],[(Yq-ys[0])/G,(Xq-xs[0])/G],order=1,mode='nearest');k=(abs(X)<.03)&(Y>yn-.005)&(Y<ye+.015)&~bad
        ZF=ref+np.median((ZF-ref)[k]);hwr=np.interp(q,ys,REF['hwr'])*hw/REF['hw']
        w=np.interp(yv,ys,hwr)[:,None];Xr=w*np.sin(TH)
    smp=lambda x,y:nd.map_coordinates(ZF,[(y-ys[0])/G,(x-xs[0])/G],order=1,mode='nearest')
    Zr=smp(Xr,Yr)+.0012
    # under the chin the patch turns in and back, so it ends behind the strap and not in a straight cut
    Zc=Zr[::-1,NX//2].copy();tuck=ss(.90,1.,V);Ut=.5+Xr/hw*U0;Xr=Xr*(1-.22*tuck);Zr=Zr-.028*tuck
    if n!='middle':c=ss(*((.80,.90) if n=='line' else (.86,.95)),V)*ss(.45,.8,abs(np.sin(TH)));Xr=Xr*(1-.22*c);Zr=Zr-.02*c   # the corners of the jaw stay behind the strap, or inside the neck where it is bare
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
    if n=='lean':sink=vs&(abs(B[:,0])<hw*1.02)&(B[:,1]<yv[0]-.004)&(B[:,1]>yv[-1]+.004)&(B[:,2]>zf-.02)
    if n=='lean':sink|=gear&(abs(B[:,0])<.055)&(B[:,1]>ym-.027)&(B[:,1]<yn)&(B[:,2]>zf-.02)&(B[:,2]<zf+.022)   # the ragged top of his chin cup
    inner=gear&(abs(B[:,0])<.032)&(B[:,1]<ym)&(B[:,1]>ym-.05)&(B[:,2]<zf+.006)&(B[:,2]>zf-.02);sink|=inner&(n!='lean')
    # everything near the chin moves with the jaw by how near it is, so nothing tears; the face cage further out stays
    yc=np.clip(B[:,1],yv[-1],yv[0]);dz=B[:,2]-np.interp(yc,yv[::-1],Zc)
    cw=(1-ss(.045,.085,abs(B[:,0])))*(1-ss(.034,.050,dz))*ss(-.09,-.05,dz)*(1-ss(ym-.014,ym+.002,B[:,1]))*ss(*((1.583,1.622) if n=='lean' else (1.545,1.575)),B[:,1])*(B[:,2]>hj[2]);cup=cw>.02
    # bits of helmet, strap and cage that the body's part map calls skin
    ctr=b['P'][b['T']].mean(1);dc=ctr[:,2]-np.interp(np.clip(ctr[:,1],yv[-1],yv[0]),yv[::-1],Zc)
    stray=(b['part']==0)&(ctr[:,1]>1.57)&((dc>.004)|(ctr[:,1]>yv[0]+.004)|(abs(ctr[:,0])>hw*1.25)|((ctr[:,1]<ym-.02)&(dc>-.004)&(n!='lean')))
    stray&=~sink[b['T']].any(1)
    print(n,'face tris',len(T),'sink',sink.sum(),'cup',(cw>.02).sum(),'hw rows',hwr[[30,70,110,150,190]].round(3))
    f4=lambda a:np.asarray(a,'<f4').tobytes();keep=np.where(sink|(cw>.02))[0]
    web=(b['part']==0)&gear[b['T']].any(1)&(ctr[:,1]>yv[-1]-.01)&((dc>-.012)|(abs(ctr[:,0])>.05)&(ctr[:,2]>hj[2]+.03))
    if n=='line':stray=(stray|web)&(ctr[:,1]>yv[-1]-.012)
    if n=='lean':stray=(b['part']==0)&(ctr[:,1]>1.575)&(dc>-.012)&(~sink[b['T']].all(1))|web
    deep=np.where((abs(B[:,0])<.034)&(abs(B[:,1]-ym+.014)<.032),.027,.014);deep=np.maximum(deep,B[:,2]-zf+.014)   # further in behind the open mouth
    with open(f'{D}{n}_face.bytes','wb') as o:
        FP,FN,FU,FT=P.reshape(-1,3),N,np.c_[Ut.ravel(),1-V.ravel()],T;k=len(FP)
        for p2,n2,u2,t2 in lining(b,smp,ys,hwr,yv,hw,-.022 if n=='middle' else .022,0. if n=='lean' else .005):FT=np.r_[FT,t2+len(FP)];FP=np.r_[FP,p2];FN=np.r_[FN,n2];FU=np.r_[FU,u2]
        o.write(b'FAC1'+struct.pack('<ii',len(FP),FT.size)+f4(FP)+f4(FN)+f4(FU)+FT.astype('<u2').tobytes());still=np.zeros((len(FP)-k,3))
        for e in('yell','smile'):o.write(f4(np.r_[ex[e].reshape(-1,3),still])+f4(np.r_[nx[e],still]))
        print(n,'points',len(FP),'triangles',len(FT))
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
    # spots of skin in the middle of the jersey
    p=a[...,0]//32;l,_=nd.label(p==0)
    for i,(y,x) in enumerate(nd.find_objects(l)):
        w=(slice(max(y.start-3,0),y.stop+3),slice(max(x.start-3,0),x.stop+3));m=l[w]==i+1;r=nd.binary_dilation(m,iterations=3)&~m
        if 20<m.sum()<1500 and (p[w][r]==1).mean()>.9:a[w][m]=np.median(a[w][r],0)
    Image.fromarray(a).save(path,'PNG',optimize=True)
if __name__=='__main__':
    only=sys.argv[2] if len(sys.argv)>2 else ''
    if only!='bodies':maps(sys.argv[1])
    if only!='maps':[(sleeves(n),rigid(n)) for n in BD];[patch(n) for n in('line','middle','lean')];[cuffs(n) for n in BD]   # cuffs last: patch takes small spots of skin for strays
