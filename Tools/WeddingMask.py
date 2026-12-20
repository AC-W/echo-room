"""Extract a head and an articulated jaw target from the MakeHuman CC0 base.
Usage: python WeddingMask.py path/to/base.obj
The finished Unity asset contains the head only. No MakeHuman install required.
"""
from pathlib import Path
import numpy as np
import sys

raw=Path(sys.argv[1]).read_text().split('g helper-tights')[0].splitlines()
v=np.array([l.split()[1:4] for l in raw if l.startswith('v ')],float)
faces=[tuple(int(k.split('/')[0])-1 for k in l.split()[1:]) for l in raw if l.startswith('f ')]
faces=[f for f in faces if min(v[i,1] for i in f)>6.09]
# Subdivide the face once before shaping it. Keep quads around the lips.
from collections import defaultdict
def smooth(v,faces):
    edges=defaultdict(list)
    around=defaultdict(list)
    adjacent=defaultdict(set)
    centers=np.array([v[list(f)].mean(0) for f in faces])
    for i,f in enumerate(faces):
        for j,a in enumerate(f):
            b=f[j-1]
            edges[tuple(sorted([a,b]))].append(i)
            around[a].append(i)
            adjacent[a].add(b)
            adjacent[b].add(a)
    out=v.copy()
    for a,fs in around.items():
        n=len(fs)
        if n==len(adjacent[a]):
            out[a]=(centers[fs].mean(0)+v[list(adjacent[a])].mean(0)+(n-2)*v[a])/n
    mids=[(v[a]+v[b]+centers[fs].sum(0))/(len(fs)+2) for (a,b),fs in edges.items()]
    ids={key:i+len(v)+len(faces) for i,key in enumerate(edges)}
    def edge(a,b):return ids[tuple(sorted([a,b]))]
    polys=[(a,edge(a,f[(j+1)%len(f)]),i+len(v),edge(a,f[j-1])) for i,f in enumerate(faces) for j,a in enumerate(f)]
    return np.concatenate([out,centers,mids]),polys

v,faces=smooth(v,faces)
ids=np.unique(np.array(faces).ravel())
indices=np.searchsorted(ids,np.array(faces))
v=v[ids]
x,y,z=v.T
# A pinched bridge, recessed temples, and an unnaturally long chin.
z-=.057*np.exp(-((abs(x)-.42)/.21)**2-((y-6.92)/.21)**2)*np.clip(z,0,1)
x*=.93+.075*np.clip((y-6.7)/.6,0,1)
y-=.057*np.clip((6.55-y)*3,0,1)
seam=6.61-.045*np.clip((abs(x)/.25)**2,0,1)
cut=(y<seam)[indices]
mouth=(cut.any(1)&~cut.all(1))&(np.abs(x[indices]).mean(1)<.184)&(z[indices].mean(1)>1.29)
indices=indices[~mouth]
openjaw=v.copy()
w=np.clip((seam-y)/(.012+np.maximum(0,abs(x)-.106)*1.34)+.5,0,1)
w*=np.clip((z-.05)*.84,0,1)
openjaw[:,1]-=w*(.884+.123*np.cos(x*7))*(.98+x*.23)
openjaw[:,0]+=w*.046+np.sign(x)*.079*np.exp(-((seam-y)/.19)**2-((abs(x)-.22)/.15)**2)*np.clip(z-.25,0,1)
openjaw[:,2]-=.146*w
tri=indices[:,[0,1,2,0,2,3]].reshape(-1,3)
file=Path(__file__).resolve().parents[1]/'Assets/Resources/Wedding/Mask.bytes'
with file.open('wb') as f:
    np.array([len(v),len(tri)*3],'<i4').tofile(f)
    for p in (v,openjaw):((p-[0,7.18,1.4])*.1).astype('<f4').tofile(f)
    tri.astype('<i4').tofile(f)
print(file.name,len(v),'vertices',len(tri),'triangles')
