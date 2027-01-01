import sys
from PIL import Image
# usage: zoom.py out.jpg folder  -> fixed crops of the spots that had refraction defects
out,D=sys.argv[1],sys.argv[2]+'/'
def cr(n,x,y,r=60):
    im=Image.open(D+n+'.png'); k=im.size[0]/660; return im.crop((int((x-r)*k),int((y-r*.6)*k),int((x+r)*k),int((y+r*.6)*k))).resize((1000,600),Image.LANCZOS)
ims=[cr('B4_aisle',530,275),cr('C3_stairs',380,258),cr('C3_stairs',380,200),cr('B7_stairs',480,230,90),cr('B6_water_level',300,300,150),cr('B3_lateral_exit',330,250,150)]
s=Image.new('RGB',(2000,1800))
for i,im in enumerate(ims): s.paste(im,((i%2)*1000,(i//2)*600))
s.save(out,quality=92)
