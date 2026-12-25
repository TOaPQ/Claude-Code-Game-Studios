# PROTOTYPE - NOT FOR PRODUCTION
# faces.js 가 찍은 8종 x 8색 초상(faces/<모습>_<색>.png)에 먹선과 흰 겉테를 둘러 assets/ui/faces.png 한 장으로 모은다.
# 쓰는 법: python3 tools/face_sheet.py <faces 폴더> [assets/ui/faces.png]
import sys
from PIL import Image, ImageFilter
import numpy as np, math
FORMS=['human','rhino','giraffe','kangaroo','elephant','capybara','goose','trex']
S=2; BW,BH,M=80,60,5
cw,ch=(BW+2*M)*S,(BH+2*M)*S
sheet=Image.new('RGBA',(cw*8,ch*8))
def disc(a,R):
    out=np.zeros_like(a); H,W=a.shape; n=math.ceil(R)
    for dy in range(-n,n+1):
        for dx in range(-n,n+1):
            k=min(1,max(0,R+0.5-math.hypot(dx,dy)))
            if k<=0: continue
            t=np.zeros_like(a); xs,xe=max(0,dx),min(W,W+dx); ys,ye=max(0,dy),min(H,H+dy)
            t[ys:ye,xs:xe]=a[ys-dy:ye-dy,xs-dx:xe-dx]*k
            np.maximum(out,t,out)
    return out
for r,f in enumerate(FORMS):
    for c in range(8):
        im=Image.open(f'{sys.argv[1]}/{f}_{c}.png').convert('RGBA')
        k=min(BW*S/im.width,BH*S/im.height)
        w,h=max(1,round(im.width*k)),max(1,round(im.height*k))
        a=np.asarray(im).astype(float)/255; a[...,:3]*=a[...,3:]
        pm=Image.fromarray((a*255).round().astype('uint8'),'RGBA').resize((w,h),Image.LANCZOS)
        cell=Image.new('RGBA',(cw,ch)); cell.paste(pm,((cw-w)//2,(BH+M)*S-h))
        A=np.asarray(cell).astype(float)/255; al=A[...,3].copy(); A[...,:3]=np.minimum(A[...,:3],A[...,3:])
        ink=disc(al,2.3*S)
        R=4.3*S
        wh=disc(al,4.3*S)
        out=np.zeros((ch,cw,4)); 
        out[...,:3]=wh[...,None]; out[...,3]=wh
        ic=np.array([0x17,0x12,0x2b])/255
        out=np.concatenate([ic*ink[...,None],ink[...,None]],-1)+out*(1-ink[...,None])
        out=A+out*(1-al[...,None])
        rgb=np.where(out[...,3:]>0,out[...,:3]/np.maximum(out[...,3:],1e-6),0)
        res=np.concatenate([rgb,out[...,3:]],-1)
        sheet.paste(Image.fromarray((res.clip(0,1)*255).round().astype('uint8'),'RGBA'),(c*cw,r*ch))
sheet.save(sys.argv[2] if len(sys.argv) > 2 else 'assets/ui/faces.png')
