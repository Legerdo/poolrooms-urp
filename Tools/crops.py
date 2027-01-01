import sys
from PIL import Image
out=sys.argv[1]; ims=[]
for a in sys.argv[2:]:
    p,x,y,w=a.rsplit(':',3); x,y,w=int(x),int(y),int(w); im=Image.open(p).convert('RGB'); h=w*5//8
    ims.append(im.crop((x,y,x+w,y+h)).resize((960,600),Image.LANCZOS))
c=2; r=-(-len(ims)//c); s=Image.new('RGB',(960*c,600*r))
for i,m in enumerate(ims): s.paste(m,((i%c)*960,(i//c)*600))
s.save(out,quality=92)
