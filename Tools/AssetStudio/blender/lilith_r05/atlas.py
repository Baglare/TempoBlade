"""R05 · Tüm yüzeyleri özgün işlevlerden üreten 4×4 atlas. NumPy ve Pillow."""
from pathlib import Path
import numpy as np
from PIL import Image

out=Path(__file__).resolve().parents[4]/'ArtSource/Characters/CH-R05/Textures'
out.mkdir(parents=True,exist_ok=True)
N=512
y,x=np.mgrid[0:N,0:N]/(N-1)
v=(1-y-.025)/.95
u=(x-.025)/.95
rng=np.random.default_rng(82305)
sin,cos,pi=np.sin,np.cos,np.pi
def wave(k):
    return sin(2*pi*k)
def band(d,w):
    return np.exp(-(d/w)**2)

def rgb(s):
    return np.array(list(bytes.fromhex(s)),float)/255
# Deri, saç, çuha, zırh, rodyum, boynuz, brokar, ametist, göz ve makyaj.
palette=['edbfb9','d8c6e2','39273d','56405a','e6c7ac','2a1a30','691439','d25cff',
         'dcc2cf','9119d5','190e20','b45968','812986','a563ed','542838','fffcff']
rough=[.51,.36,.55,.33,.24,.31,.67,.21,.25,.26,.52,.34,.45,.28,.49,.16]
metal=[0,0,.12,.61,.79,.35,0,.24,0,.05,0,0,.15,.5,0,0]
atlases={key:np.zeros((4*N,4*N,dim),np.uint8) for key,dim in
         [('BaseColor',3),('Normal',3),('MRA',4),('Emission',3),('Roughness',1)]}
for i,c in enumerate(palette):
    noise=rng.standard_normal(x.shape)
    tone=.97+.014*noise+.03*wave(3*u+2*v)*wave(4*v)
    height=noise*.012
    glow=0
    if i==0:
        tone=1+.004*noise-.042*band(v-.16,.14)
        height=noise*.006
    if i==1:
        # Uzunlamasına teller, kökte soğuk gölge ve yumuşak ikincil parlaklık.
        f=u+.007*wave(v*1.5+u*2)
        silk=wave(27*f)*.33+wave(54*f)*.24+wave(89*f)*.19+wave(13*f)*.51
        tone=.61+.34*v+.17*band(v-.32,.095)+.12*silk+.088*wave(5*f)
        height=.11*silk+.016*noise
    if i in (2,6):
        weave=wave(u*117)*wave(v*137)
        edge=np.minimum(u,1-u)
        motif=np.abs(wave(3*v)+.94*cos(4*pi*u+.27*wave(6*v)))
        brocade=band(motif,.115)+band(motif-1.6,.07)
        tone+=.055*weave+.035*noise+(.2 if i==6 else .045)*brocade+.23*band(edge-.052,.007)
        height+=weave*.038+brocade*.092+band(edge-.052,.007)*.12
        if i==6: tone+=.13*wave(3*u+.2*wave(v))-.25*v
    if i in (3,4,5):
        fleck=wave(52*v+.5*wave(u))*.016+noise*.027
        tone+=fleck+.1*band(abs(v-.5)-.445,.024)+.084*wave(5*u+.24*wave(v))
        height+=fleck*.48+.088*band(abs(v-.5)-.445,.024)
    if i==9:
        angle=np.arctan2(v-.5,u-.5)
        tone=.33+1.3*(1-v)+.12*sin(33*angle)+noise*.05
        glow=.27
    if i in (7,13,15): glow={7:.76,13:.48,15:1.7}[i]
    base=np.clip(tone[:,:,None]*rgb(c),0,1)
    if i==1: base[:,:,2]=np.minimum(1,base[:,:,2]+.075*(1-v))
    if i==0:
        # Aynalanan UV dikişi burun ekseni. Yalnız renk nüansı.
        d=np.minimum(u,1-u)
        base[:,:,1:]*=1-.18*(band(v-.346,.058)*band(d-.126,.06))[:,:,None]
        base*=1-.39*(band(v-.486,.049)*band(d-.115,.072))[:,:,None]
    dy,dx=np.gradient(height)
    normal=np.stack([-dx,dy,np.ones_like(dx)],axis=2)
    normal/=np.linalg.norm(normal,axis=2,keepdims=True)
    r=np.clip(rough[i]+.019*noise+.13*(1-tone),.1,.9)
    mra=np.stack([metal[i]+0*u,np.ones_like(u),np.clip(.5+2*height,0,1),1-r],axis=2)
    for key,arr in [('BaseColor',base),('Normal',.5+.5*normal),('MRA',mra),
                    ('Emission',base*glow),('Roughness',r[:,:,None])]:
        row=3-i//4
        col=i%4
        atlases[key][row*N:(row+1)*N,col*N:(col+1)*N]=np.rint(np.clip(arr,0,1)*255).astype('uint8')
for name,pixels in atlases.items():
    Image.fromarray(pixels.squeeze()).save(out/('T_Lilith_'+name+'.png'))
