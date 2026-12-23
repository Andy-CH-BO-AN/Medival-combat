#!/usr/bin/env python3
"""Draws the original sprite textures for issue #17: the crowd atlas (8 x 2 seated figures),
the 2 x 2 blood splatter atlas and the footprint sole.

Usage: python3 scripts/gen-arena-sprites.py <output folder>   (needs Pillow)
The committed PNGs are in Assets/_Project/Textures/Colosseum/Crowd and Textures/Marks.
"""
import random, math
from PIL import Image, ImageDraw, ImageFilter
out=__import__("sys").argv[1]
random.seed(1717)
S=4
# ---------- crowd atlas: 8 x 2 cells of 64 x 128
W,H=64,128
atlas=Image.new("RGBA",(W*8,H*2),(0,0,0,0))
tunics=[(232,226,210),(214,200,170),(150,40,30),(120,88,60),(90,104,124),(196,178,130),(70,90,60),(240,236,228),(170,120,70),(110,60,50),(205,190,160),(60,70,90),(225,215,190),(140,110,80),(180,60,40),(160,150,130)]
skins=[(226,186,150),(205,160,120),(176,128,92),(140,96,66),(235,200,170)]
hairs=[(40,30,20),(70,50,30),(110,90,70),(150,140,130),(30,25,20),(90,60,35)]
for i in range(16):
    im=Image.new("RGBA",(W*S,H*S),(0,0,0,0)); d=ImageDraw.Draw(im)
    tunic=tunics[i]; skin=random.choice(skins); hair=random.choice(hairs)
    cx=W*S//2 + random.randint(-3,3)*S
    sw=random.randint(19,24)*S   # half shoulder width
    top=random.randint(28,34)*S  # shoulder line
    hr=random.randint(9,11)*S
    hy=top-hr-3*S
    # legs/knees (seated, seen from the front)
    leg=tuple(max(0,c-35) for c in tunic) if i%3 else (110,90,70)
    d.polygon([(cx-sw+6*S,96*S),(cx+sw-6*S,96*S),(cx+sw-3*S,128*S),(cx-sw+3*S,128*S)],fill=leg+(255,))
    # torso
    d.polygon([(cx-sw,top+4*S),(cx+sw,top+4*S),(cx+sw-4*S,100*S),(cx-sw+4*S,100*S)],fill=tunic+(255,))
    d.ellipse([cx-sw,top,cx-sw+12*S,top+12*S],fill=tunic+(255,)); d.ellipse([cx+sw-12*S,top,cx+sw,top+12*S],fill=tunic+(255,))
    # arms (skin or sleeve), hands in the lap
    arm=skin if i%2 else tunic
    d.polygon([(cx-sw,top+6*S),(cx-sw+8*S,top+6*S),(cx-10*S,92*S),(cx-18*S,92*S)],fill=arm+(255,))
    d.polygon([(cx+sw,top+6*S),(cx+sw-8*S,top+6*S),(cx+10*S,92*S),(cx+18*S,92*S)],fill=arm+(255,))
    d.ellipse([cx-12*S,86*S,cx+12*S,98*S],fill=skin+(255,))
    # toga drape on some
    if i%4==0:
        d.polygon([(cx-sw,top+2*S),(cx-sw+10*S,top),(cx+sw-6*S,96*S),(cx+sw-16*S,98*S)],fill=(245,242,235,255))
    # neck and head
    d.rectangle([cx-4*S,hy+hr-2*S,cx+4*S,top+6*S],fill=skin+(255,))
    d.ellipse([cx-hr,hy-hr,cx+hr,hy+hr],fill=skin+(255,))
    if i%5!=3:
        d.chord([cx-hr-S,hy-hr-2*S,cx+hr+S,hy+hr-2*S],180,360,fill=hair+(255,))
    else:  # hood / headscarf
        d.ellipse([cx-hr-3*S,hy-hr-3*S,cx+hr+3*S,hy+hr+2*S],outline=tunic+(255,),width=4*S)
    im=im.resize((W,H),Image.LANCZOS)
    # simple top-down shading
    px=im.load()
    for y in range(H):
        f=1.05-0.25*(y/H)
        for x in range(W):
            r,g,b,a=px[x,y]
            if a: px[x,y]=(min(255,int(r*f)),min(255,int(g*f)),min(255,int(b*f)),a)
    atlas.paste(im,((i%8)*W,(i//8)*H))
atlas.save(f"{out}/T_Crowd_Atlas.png")
# ---------- blood: 2 x 2 cells of 256
B=256
blood=Image.new("RGBA",(B*2,B*2),(0,0,0,0))
for i in range(4):
    im=Image.new("L",(B*S,B*S),0); d=ImageDraw.Draw(im); c=B*S/2
    for k in range(random.randint(5,9)):
        r=random.uniform(18,48)*S; ox=random.gauss(0,22)*S; oy=random.gauss(0,22)*S
        d.ellipse([c+ox-r,c+oy-r*random.uniform(0.6,1),c+ox+r,c+oy+r*random.uniform(0.6,1)],fill=255)
    for k in range(random.randint(18,34)):
        ang=random.uniform(0,2*math.pi); dist=random.uniform(50,118)*S; r=random.uniform(2,8)*S
        x=c+math.cos(ang)*dist; y=c+math.sin(ang)*dist
        d.ellipse([x-r,y-r,x+r,y+r],fill=255)
    im=im.filter(ImageFilter.GaussianBlur(3*S)).resize((B,B),Image.LANCZOS)
    a=im.point(lambda v:255 if v>110 else int(v*2.3))
    col=Image.new("RGBA",(B,B),(0,0,0,0))
    cp=col.load(); ap=a.load()
    for y in range(B):
        for x in range(B):
            v=ap[x,y]
            if v:
                n=random.uniform(0.85,1.0)
                cp[x,y]=(int(120*n),int(12*n),int(10*n),v)
    blood.paste(col,((i%2)*B,(i//2)*B))
blood.save(f"{out}/T_Blood_Atlas.png")
# ---------- footprint (left sandal sole), 64 x 160
FW,FH=64,160
im=Image.new("L",(FW*S,FH*S),0); d=ImageDraw.Draw(im)
d.ellipse([10*S,8*S,54*S,78*S],fill=255)      # forefoot
d.ellipse([14*S,96*S,50*S,152*S],fill=255)    # heel
d.polygon([(14*S,55*S),(52*S,50*S),(48*S,118*S),(18*S,118*S)],fill=255)
im=im.filter(ImageFilter.GaussianBlur(2*S)).resize((FW,FH),Image.LANCZOS)
a=im.point(lambda v:255 if v>120 else int(v*2.1))
fp=Image.merge("RGBA",[Image.new("L",(FW,FH),200)]*3+[a])
fp.save(f"{out}/T_Footprint.png")
