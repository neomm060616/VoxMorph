"""Rebuild the original application mark. Build uses the checked-in ICO."""
from PIL import Image, ImageDraw
from pathlib import Path
target=Path(__file__).resolve().parents[1]/"src"/"VoxMorph.ico"
im=Image.new("RGBA",(1024,1024));d=ImageDraw.Draw(im)
d.rounded_rectangle((16,16,1008,1008),230,fill="#102543")
for i,h in enumerate((155,244,334,238,143,242,342)):
    x=158+118*i
    d.rounded_rectangle((x-41,512-h,x+41,512+h),41,fill=("#54E8CD" if i<4 else "#82A6FF"))
im.save(target,format="ICO",sizes=[(j,j) for j in (16,20,24,32,40,48,64,96,128,256)])
