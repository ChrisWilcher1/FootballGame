import struct, numpy as np
def load(path):
    b=open(path,'rb').read(); o=4
    assert b[:4]==b'FGS1'
    nb,nv,ni=struct.unpack_from('<iii',b,o); o+=12
    names=[];par=[];rest=[]
    for i in range(nb):
        l=b[o];o+=1;names.append(b[o:o+l].decode());o+=l
        p,=struct.unpack_from('<i',b,o);o+=4;par.append(p)
        rest.append(struct.unpack_from('<3f',b,o));o+=12
    pos=np.frombuffer(b,'<f4',nv*3,o).reshape(nv,3);o+=nv*12
    nrm=np.frombuffer(b,'<f4',nv*3,o).reshape(nv,3);o+=nv*12
    uv=np.frombuffer(b,'<f4',nv*2,o).reshape(nv,2);o+=nv*8
    bi=np.frombuffer(b,np.uint8,nv*4,o).reshape(nv,4);o+=nv*4
    bw=np.frombuffer(b,'<f4',nv*4,o).reshape(nv,4);o+=nv*16
    dt='<u2' if nv<65536 else '<i4'
    tri=np.frombuffer(b,dt,ni,o).reshape(-1,3).astype(np.int64)
    return dict(names=names,par=par,rest=np.array(rest),pos=pos,nrm=nrm,uv=uv,bi=bi,bw=bw,tri=tri)
