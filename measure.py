import sys, glob, os, struct, zlib, hashlib, collections, brotli
import numpy as np
from concurrent.futures import ProcessPoolExecutor
from vehicle_kit import pack as P
gz=lambda b: len(zlib.compress(bytes(b),9))
br=lambda b,q=9: len(brotli.compress(bytes(b),quality=q,lgwin=24))
def s(b,o): n=b[o]; return b[o+1:o+1+n].decode(), o+1+n
def parse(path):
    b=open(path,'rb').read(); o=6
    for _ in range(3): _x,o=s(b,o)
    n,=struct.unpack_from('<H',b,o); o+=2
    for _ in range(n): _x,o=s(b,o); o+=20
    n,=struct.unpack_from('<H',b,o); o+=2+n*23
    n,=struct.unpack_from('<H',b,o); o+=2; out=[]
    for _ in range(n):
        node,o=s(b,o); role,lod=b[o],b[o+1]; o+=2+24; nv,ni=struct.unpack_from('<II',b,o); sk=b[o+8]; o+=9; st=o; ext,=struct.unpack_from('<f',b,o); o+=4
        c={}
        def take(k,l):
            nonlocal o; c[k]=(o,o+l); o+=l
        take('pos',nv*6); take('nrm',nv*3); take('col',nv*4); take('par',nv*4); uv=b[o]; o+=1
        if uv: take('uv',nv*4)
        if sk: take('bone',nv*4); take('weight',nv*4)
        take('idx',ni*3)
        out.append(dict(node=node,role=P.ROLES[role],lod=lod,nv=nv,ni=ni,ext=ext,c=c,span=(st,o)))
    return b,out
def requant(b,ms,steps,nsteps):
    parts=[]; last=0
    for m in ms:
        q=steps[min(m['lod'],3)]; nq=nsteps[min(m['lod'],3)]
        for k,bits,cols,step in (('pos',16,3,max(1,round(q/ (m['ext']/16383)))),('nrm',8,3,nq)):
            a,e=m['c'][k]; v,_=P.unplanes(b,a,m['nv'],cols,bits,True); lim=16383 if bits==16 else 127
            w=np.clip(np.round(v/step)*step,-lim,lim); parts+= [b[last:a],P.planes(w,bits)]; last=e
    parts.append(b[last:]); return b''.join(parts)
def one(p):
    b,ms=parse(p); t=collections.Counter(); 
    for m in ms:
        for k,(a,e) in m['c'].items(): z=gz(b[a:e]); t['part',k]+=z; t['lod',m['lod']]+=z; t['role',m['role']]+=z; t['nv',m['lod']]+=m['nv']*0
    hs=[(hashlib.md5(b[m['span'][0]:m['span'][1]]).hexdigest(),m['span'][1]-m['span'][0],gz(b[m['span'][0]:m['span'][1]])) for m in ms]
    dup=0; seen=set()
    for h,_,z in hs:
        if h in seen: dup+=z
        seen.add(h)
    A=requant(b,ms,(0.0002,0.0005,0.001,0.003),(1,2,4,4)); B=requant(b,ms,(0.0005,0.001,0.002,0.005),(2,4,4,8))
    return os.path.basename(p),len(b),gz(b),br(b),dup,gz(A),br(A),gz(B),br(B),t,hs
if __name__=='__main__':
    fs=sorted(glob.glob(sys.argv[1]+'/*.bytes')); T=collections.Counter(); tot=np.zeros(8); H=[]
    print('file raw gz br9 dup_gz | A gz br | B gz br  (MB)')
    with ProcessPoolExecutor(4) as ex:
        for r in ex.map(one,fs):
            n,*v,t,hs=r; print(n,' '.join(f'{x/1e6:.2f}' for x in v)); tot+=v; T.update(t); H+=[(n,)+h for h in hs]
    print('TOTAL',' '.join(f'{x/1e6:.1f}' for x in tot))
    for k,v in sorted(T.items(),key=lambda x:(x[0][0],-x[1])): 
        if v: print(k,round(v/1e6,2))
    seen={}; d=0
    for n,h,l,z in H:
        if h in seen: d+=z
        else: seen[h]=n
    print('identical meshes over all files, gz MB:',d/1e6)
    allb=b''.join(open(f,'rb').read() for f in fs); print('all in one brotli q9 w24', br(allb)/1e6, 'gz', gz(allb)/1e6)
    # wheels of one truck
    for n in ('aro_titan_480.bytes','trailer_flat_01.bytes','car_lux_01.bytes'):
        b,ms=parse(sys.argv[1]+'/'+n)
        for m in ms:
            if m['lod']==0: print(n,m['node'],m['role'],m['nv'],m['ni']//3,round(gz(b[m['span'][0]:m['span'][1]])/1e6,3))
