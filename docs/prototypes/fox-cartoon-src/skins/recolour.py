# Usage: python3 recolour.py gold scarlet sky leaf plum coral teal frost
# Learns each skin's colour mapping from the heads (pixel-aligned with the original sheet) and applies it to the atlas.
from PIL import Image
import numpy as np, sys
from scipy import ndimage
from scipy.spatial import cKDTree
import os
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..','..','..'))
os.chdir(os.path.dirname(os.path.abspath(__file__)))
O=np.asarray(Image.open(ROOT+'/docs/prototypes/fox-cartoon-src/parts_sheet.png').convert('RGB')).astype(np.float32)
A=np.asarray(Image.open(ROOT+'/Sources/CozyApp/Resources/Toys/fox_atlas.png').convert('RGBA')).astype(np.float32)
def flat(im):
    g=im.mean(2); gx=ndimage.sobel(g,1); gy=ndimage.sobel(g,0)
    return np.hypot(gx,gy)<60
def mapping(name):
    N=np.asarray(Image.open(name+'.png').convert('RGB')).astype(np.float32)
    ys,xs=slice(15,205),slice(220,1120)
    o=O[ys,xs]; n=N[ys,xs]
    fg=(o.min(2)<236)&(n.min(2)<236)
    ok=fg&flat(o)&flat(n)
    ok=ndimage.binary_erosion(ok,iterations=1)
    src=o[ok]; dst=n[ok]
    # Bin by source colour (6 levels) and take the median target, so misaligned lines don't pull the mean.
    key=(src//6).astype(np.int32); k=key[:,0]*10000+key[:,1]*100+key[:,2]
    order=np.argsort(k); k=k[order]; src=src[order]; dst=dst[order]
    u,start,cnt=np.unique(k,return_index=True,return_counts=True)
    cs=[];ct=[];w=[]
    for s,c in zip(start,cnt):
        cs.append(src[s:s+c].mean(0)); ct.append(np.median(dst[s:s+c],0)); w.append(c)
    return np.array(cs),np.array(ct),np.array(w,float)
def pinkish(c):
    # The tongue and mouth: red with some blue, unlike the orange fur (blue well under green).
    return (c[:,0]>c[:,1]+40)&(c[:,2]>c[:,1]*0.8)
def apply(img,m,k=12):
    cs,ct,w=m
    mouth=pinkish(cs)
    rgb=img[...,:3].reshape(-1,3); a=img[...,3].reshape(-1)
    out=rgb.copy()
    vis=a>0
    srcmouth=pinkish(rgb)
    for sel,bins in ((vis&~srcmouth,~mouth),(vis&srcmouth,np.ones_like(mouth))):
        if not sel.any(): continue
        tree=cKDTree(cs[bins]); T=ct[bins]; W=w[bins]
        d,i=tree.query(rgb[sel],k=k)
        wt=W[i]/(d+2.0)**2
        out[sel]=(T[i]*wt[...,None]).sum(1)/wt.sum(1)[:,None]
    return np.dstack([out.reshape(img.shape[:2]+(3,)),img[...,3]])
if __name__=='__main__':
    for name in sys.argv[1:]:
        m=mapping(name)
        R=apply(A,m)
        Image.fromarray(np.clip(R,0,255).astype(np.uint8)).save(ROOT+f'/Sources/CozyApp/Resources/Toys/fox_atlas_{name}.png', optimize=True)
        # also the original sheet's heads recoloured, to compare with the owner's
        H=O[15:420,180:1180]; Ha=np.dstack([H,np.full(H.shape[:2],255,np.float32)])
        Rh=apply(Ha,m); N=np.asarray(Image.open(name+'.png').convert('RGB'))[15:420,180:1180]
        Image.fromarray(np.vstack([N,np.clip(Rh[...,:3],0,255).astype(np.uint8)])).save(f'cmp_{name}.png')
        print(name, len(m[0]))
