"""Tam modelde çizgilerin üst üste geldiği yüz alanını dünya koordinatlarında büyüt."""
from pathlib import Path
import sys,numpy as np
from PIL import Image,ImageDraw
out=Path(sys.argv[1])
for stage in ['mesh','Lilith']:
    data=np.load(out/'work'/(stage+'.npz'))
    p=data['v']
    if stage=='mesh':
        p-=.5*(p.max(0)+p.min(0))
        p*=1900/np.ptp(p[:,2])
        p=np.stack([p[:,1],-p[:,0],p[:,2]+950],1)
        center=(-10,1712)
    else:
        p*=1000
        center=(-8,1705)
    x,y,z=p.T
    mask=(abs(x-center[0])<79)&(abs(z-center[1])<65)&(y<-73)
    f=data['f']
    tri=p[f[mask[f].all(1)]]
    tri=tri[np.argsort(-tri[:,:,1].mean(1))]
    img=Image.new('RGB',(2100,1680),'#171523')
    pen=ImageDraw.Draw(img)
    for face in tri:
        path=[(1050+14*(a-center[0]),840-14*(c-center[1])) for a,b,c in face]
        pen.polygon(path,fill='#1b1926',outline='#b5a7b9')
    img.save(out/('wire-'+stage+'.png'))
