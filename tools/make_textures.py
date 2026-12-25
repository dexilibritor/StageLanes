# Draws the built-in board surfaces: 1104 x 4096, seamless top to bottom, neutral so that a theme's Tint colors them.
# RGB = surface, alpha = how strongly it catches light. Needs numpy and opencv-python.
import os
import numpy as np, cv2
W,H=1104,4096; O=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','assets','Textures',''); P=700
def nz(sx,sy,seed,white=None):
    n=np.random.default_rng(seed).standard_normal((H,W+2*P)).astype(np.float32) if white is None else white
    s=max(1,int(min(sx,sy)//6)); fx=max(1,int(sx//6)); fy=2**int(np.log2(max(1,sy//6)))        # a power of two, so the image repeats exactly
    if fx*fy>1:
        n=np.random.default_rng(seed).standard_normal((H//fy,(W+2*P)//fx+1)).astype(np.float32); sx,sy=sx/fx,sy/fy
    h=n.shape[0]; n=np.concatenate([n]*5); n=cv2.GaussianBlur(n,(0,0),sigmaX=sx,sigmaY=sy)[2*h-2:3*h+2]
    if fx*fy>1: n=cv2.resize(n,(W+2*P,n.shape[0]*fy),interpolation=cv2.INTER_CUBIC); n=n[2*fy:2*fy+H]
    else: n=n[2:-2]
    n=n[:,P:P+W]; return n/n.std()
y,x=np.mgrid[0:H,0:W].astype(np.float32); u=(x/W-.5)*2; edge=1-.16*np.abs(u)**6
def out(name,g,mean=181):
    g=g*mean/g.mean(); dither=np.random.default_rng(9).triangular(-1,0,1,(H,W))          # under one brightness step: hides banding, not visible as grain
    im=np.repeat(np.clip(g+dither,0,255)[...,None],3,2); a=np.clip(170+5*np.random.default_rng(8).triangular(-1,0,1,(H,W)),0,254)
    im=np.dstack([im,a]).astype(np.uint8); cv2.imwrite(O+name,im,[cv2.IMWRITE_PNG_COMPRESSION,9]); print(name,im[...,0].std().round(2),'seam',np.abs(im[0].astype(float)-im[-1]).mean().round(2),np.abs(im[1].astype(float)-im[0]).mean().round(2))
out('obsidian.png',1+.030*nz(190,620,81)+.012*nz(60,300,82))      # only slow, deep tone changes, as in polished volcanic glass
out('dark_glass.png',1+.012*nz(260,900,83))
out('anodized.png',1+.011*nz(1.1,900,84)+.010*nz(4,1200,85)+.012*nz(200,900,86))   # satin finish: hairlines so faint they only soften the light

# water beads on obsidian: the same beads as before, but on a smooth surface and without the finest specks
def grad(h): return (np.roll(h,-1,1)-np.roll(h,1,1))/2,(np.roll(h,-1,0)-np.roll(h,1,0))/2
R=np.random.default_rng(5); D=np.zeros((H,W),np.float32); drops=[]
for lo,hi,n in((2.4,3.6,420),(3.6,7,620),(7,10.5,260),(10.5,13,40)): drops+=[(R.uniform(0,W),R.uniform(0,H),R.uniform(lo,hi)) for _ in range(n)]
clear=np.zeros((H,W),np.uint8); keep=[]
for cx,cy,q in sorted(drops,key=lambda d:-d[2]):
    ix,iy=int(cx),int(cy)
    if clear[iy,ix]: continue
    for o in(-H,0,H): cv2.ellipse(clear,(ix,iy+o),(int(q*1.9+2),int(q*2.7+2)),0,0,360,1,-1)
    keep.append((cx,cy,q))
for cx,cy,q in keep:
    m=int(q*2.6)+3; yy=np.arange(int(cy)-m,int(cy)+m+1); xx=np.arange(max(0,int(cx)-m),min(W,int(cx)+m+1)); X,Y=np.meshgrid(xx-cx,(yy-cy)/1.45); a=np.arctan2(Y,X)
    k=R.uniform(0,6.3,3); rr=q*(1+.07*np.cos(2*a+k[0])+.05*np.cos(3*a+k[1])+.03*np.cos(5*a+k[2])); t=np.hypot(X,Y)/rr
    h=np.sqrt(np.clip(1-t*t,0,1))*np.minimum(q,12)*.9; iy=yy%H; D[np.ix_(iy,xx)]=np.maximum(D[np.ix_(iy,xx)],h)
cov=np.clip(D/1.3,0,1); S=cv2.GaussianBlur(np.concatenate([D,D[:40]]),(0,0),.7)[:H]; dx,dy=grad(S); dy*=1.45
L=np.sqrt(dx*dx+dy*dy+1); nx,ny,nzv=-dx/L,-dy/L,1/L
def lobe(ax,ay,s): l=np.array([ax,ay,1.]); l/=np.linalg.norm(l); return np.clip(nx*l[0]+ny*l[1]+nzv*l[2],0,1)**s
sh=np.roll(cv2.GaussianBlur(cov,(0,0),2.2),5,0)*(1-cov)                         # contact shadow on the near side
# image row 0 is the far end here; the light comes from there, so beads glint at the far side and glow at the near side
rim=np.clip(1-nzv,0,1); near=np.clip(ny,0,1)
g=1+.030*nz(190,620,81)+.012*nz(60,300,82); g=g*(1-.16*sh)
# clear water: the glass shows through, the far side is only slightly deeper, the near side gathers light
body=.96+.95*near**1.5-.12*np.clip(-ny,0,1)-.04*rim; g=g*(1-cov)+g*body*cov; g=g/g[cov<.1].mean()
spec=np.clip(lobe(-.35,-.95,24)*1.6,0,1)*cov*(D>1.2)*.80; g=g*100/255; g=g*(1-spec)+spec; dz_=np.random.default_rng(9).triangular(-1,0,1,(H,W))
im=np.repeat(np.clip(g*255+dz_,0,255)[...,None],3,2); a=np.clip(170+5*np.random.default_rng(8).triangular(-1,0,1,(H,W)),0,254)      # even shine: no drop-shaped gaps in the reflections
im=np.dstack([im,a]).astype(np.uint8); cv2.imwrite(O+'obsidian_rain.png',im,[cv2.IMWRITE_PNG_COMPRESSION,9]); print('rain',im[...,0].mean(),len(keep))
