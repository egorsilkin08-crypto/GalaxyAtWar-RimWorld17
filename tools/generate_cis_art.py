from PIL import Image,ImageDraw
from pathlib import Path
import zipfile
base=Path(__file__).resolve().parent.parent
root=base/'art'/'SWGAW'/'CIS';root.mkdir(parents=True,exist_ok=True)
(base/'assets').mkdir(exist_ok=True)
SCALE=2
OUT='#16212c'; DARK='#293748'; PANEL='#526676'; LIGHT='#8b9ca1'; GREY='#344956'
BRASS='#b98951'; BRIGHT='#e8ba6f'; CYAN='#6de8de'; DEEP='#244a53'
class D:
 def __init__(self,w=160,h=160):
  self.w=w;self.h=h;self.im=Image.new('RGBA',(w*SCALE,h*SCALE)); self.d=ImageDraw.Draw(self.im)
 def pts(self,xy): return [(round(x*SCALE),round(y*SCALE)) for x,y in xy]
 def poly(self,xy,fill,outline=OUT,w=2):
  p=self.pts(xy);self.d.polygon(p,fill=fill)
  if outline:self.d.line(p+[p[0]],fill=outline,width=w*SCALE,joint='curve')
 def box(self,x,y,x1,y1,fill,outline=OUT,r=2,w=2):
  self.d.rounded_rectangle(tuple(round(a*SCALE) for a in (x,y,x1,y1)),r*SCALE,fill=fill,outline=outline,width=w*SCALE)
 def line(self,xy,fill,width=1):
  self.d.line(self.pts(xy),fill=fill,width=width*SCALE,joint='curve')
 def ellipse(self,x,y,x1,y1,fill,outline=OUT,w=2):
  self.d.ellipse(tuple(round(a*SCALE) for a in (x,y,x1,y1)),fill=fill,outline=outline,width=w*SCALE)
 def screw(self,x,y):
  self.ellipse(x-2,y-2,x+2,y+2,LIGHT,OUT,1);self.line([(x-1,y),(x+1,y)],OUT)
 def save(self,name):
  self.im.resize((self.w,self.h),Image.Resampling.LANCZOS).save(root/(name+'.png'))
def face_plate(d,x,y,w,h,dir):
 d.box(x,y,x+w,y+h,DARK)
 if dir=='south':
  d.box(x+4,y+4,x+w-4,y+h-5,DEEP,r=2)
  d.line([(x+8,y+8),(x+w-8,y+8)],CYAN,3)
 elif dir=='north':
  for k in range(3):d.line([(x+6,y+4+k*4),(x+w-6,y+4+k*4)],LIGHT,1)
 else:
  d.box(x+4,y+4,x+w-4,y+h-5,'#39545c',r=2)
  x1=x+w-8 if dir=='east' else x+8
  d.ellipse(x1-4,y+4,x1+4,y+12,CYAN,DEEP,1)
def linebot(dir):
 d=D()
 # Front/rear use broad asymmetrical walking frame; side profile is deliberately narrow.
 if dir in ('north','south'):
  for x in (55,95):
   d.poly([(x-12,90),(x+10,90),(x+8,112),(x+13,128),(x-15,128),(x-12,111)],DARK)
   d.box(x-12,101,x+8,112,GREY);d.box(x-16,125,x+14,135,PANEL);d.line([(x-11,129),(x+9,129)],LIGHT,1)
  d.poly([(45,48),(57,41),(106,42),(115,51),(109,91),(97,105),(61,104),(49,91)],PANEL)
  d.poly([(55,52),(105,52),(98,87),(62,87)],GREY)
  d.box(61,33,101,60,DARK);d.poly([(63,34),(72,26),(98,30),(103,34),(100,45),(62,45)],PANEL)
  face_plate(d,65,39,34,16,dir)
  d.box(37,57,52,87,GREY);d.box(108,58,122,88,GREY)
  # Asymmetric emitter and two separate side panels switch view, rather than mirrored sprite.
  gx=33 if dir=='south' else 114
  d.box(gx,69,gx+16,101,DARK);d.box(gx-2,88,gx+18,99,BRASS);d.box(gx+3,98,gx+13,109,DARK)
  if dir=='south':
   d.poly([(65,66),(95,66),(98,76),(91,83),(69,83),(61,76)],DARK)
   d.line([(71,73),(89,73)],CYAN,3);d.box(74,91,88,99,BRASS)
  else:
   d.box(63,63,97,89,DARK)
   for i in range(4):d.line([(67,68+i*5),(93,68+i*5)],LIGHT,1)
   d.box(100,64,106,82,BRASS)
  d.screw(58,59);d.screw(101,59)
 else:
  east=dir=='east'; headx=82 if east else 59
  d.poly([(63,88),(85,88),(87,112),(93,130),(66,130),(63,110)],DARK)
  d.box(62,123,94,135,PANEL)
  d.poly([(73,94),(95,89),(101,112),(108,128),(81,128)],GREY);d.box(82,126,112,136,DARK)
  d.poly([(54,50),(70,40),(headx+37,46),(107,65),(97,95),(67,104),(53,85)],PANEL)
  d.poly([(60,56),(92,55),(97,83),(68,90),(62,81)],GREY)
  d.box(headx-11,28,headx+27,56,DARK);face_plate(d,headx-7,35,30,17,dir)
  d.box(63,62,84,91,DARK);d.screw(73,69)
  if east:
   d.box(80,70,126,84,BRASS);d.box(115,73,137,81,DARK);d.line([(85,75),(108,75)],BRIGHT,2)
   d.box(62,48,69,61,BRASS)
  else:
   d.box(25,72,67,86,DARK);d.box(15,75,35,83,BRASS)
   d.box(88,51,97,64,DEEP);d.line([(90,55),(95,55)],CYAN,2)
  d.screw(94,88);d.line([(58,55),(66,48)],LIGHT,2)
 d.save('Line_'+dir)
def heavy(dir):
 d=D()
 # Compact track-driven chassis, turret is bolted directly to the industrial hull.
 if dir in ('north','south'):
  for x in (26,104):
   d.box(x,48,x+30,131,DARK,r=7)
   for y in range(54,126,10):d.box(x+3,y,x+27,y+7,GREY,r=2,w=1)
  d.poly([(46,38),(114,38),(129,61),(120,115),(103,126),(56,126),(41,114),(33,62)],PANEL)
  d.poly([(51,49),(109,49),(116,67),(103,111),(57,111),(44,67)],GREY)
  d.box(56,60,104,98,DARK,r=6);d.box(60,64,100,89,PANEL,r=4)
  if dir=='south':
   d.box(67,87,93,120,DARK,r=3);d.box(62,111,98,124,BRASS,r=3);d.box(68,119,92,133,DARK)
   d.line([(68,72),(91,72)],CYAN,3)
  else:
   d.box(68,32,92,56,DARK);d.box(65,24,95,37,BRASS);d.box(70,16,90,28,DARK)
   for y in range(69,87,5):d.line([(65,y),(94,y)],LIGHT,1)
   d.box(70,98,90,108,BRASS);d.line([(76,101),(84,101)],CYAN,2)
  for x in (48,112):d.screw(x,63);d.screw(x,106)
  d.line([(58,48),(104,48)],LIGHT,2)
 else:
  east=dir=='east'
  d.box(19,78,137,132,DARK,r=9)
  for x in range(28,128,14):d.ellipse(x,92,x+17,118,GREY,OUT,1)
  for x in range(23,131,12):d.line([(x,82),(x+3,89)],LIGHT,2)
  d.poly([(31,58),(49,42),(107,42),(129,58),(137,87),(121,100),(38,100),(21,84)],PANEL)
  d.poly([(42,64),(111,64),(123,80),(112,91),(43,91),(34,80)],GREY)
  d.box(55,36,102,65,DARK,r=5);d.box(58,39,98,55,PANEL)
  if east:
   d.box(93,44,146,59,BRASS);d.box(133,43,154,60,DARK);d.line([(103,48),(127,48)],BRIGHT,2);face_plate(d,113,63,20,16,'east')
  else:
   d.box(10,44,65,59,BRASS);d.box(3,43,23,60,DARK);d.line([(29,48),(51,48)],BRIGHT,2)
   d.box(90,68,113,83,DARK);d.line([(94,72),(109,72)],CYAN,2)
  for x in (46,75,110):d.screw(x,94)
 d.save('Heavy_'+dir)
def bulwark(dir):
 d=D()
 # Hexagonal six-legged shield generator; shield plates are part of this original silhouette.
 front=dir in ('south','north')
 if front:
  # six segmented feet (three per side) with rear/front depth cues.
  for i,(x,y) in enumerate([(42,50),(35,79),(45,112),(118,50),(125,79),(115,112)]):
   cx=69 if x<80 else 91
   d.poly([(cx,y-6),(x,y-9),(x-7 if x<80 else x+7,y+10),(x-2 if x<80 else x+2,y+16),(x+12 if x<80 else x-12,y+8),(cx,y+9)],DARK)
   d.box(x-5,y+1,x+5,y+11,BRASS,r=1)
  d.poly([(80,31),(111,48),(118,83),(99,113),(61,113),(42,83),(49,48)],PANEL)
  d.poly([(80,40),(104,53),(109,80),(95,102),(65,102),(51,80),(56,53)],GREY)
  d.poly([(80,49),(95,58),(100,78),(90,91),(70,91),(60,78),(65,58)],DARK)
  d.poly([(80,55),(91,62),(93,77),(86,85),(74,85),(67,77),(69,62)],DEEP)
  if dir=='south':
   d.line([(72,66),(88,66)],CYAN,3);d.box(58,95,72,118,BRASS);d.box(88,95,102,118,BRASS)
   d.box(61,112,69,128,DARK);d.box(91,112,99,128,DARK)
  else:
   for y in range(61,80,5):d.line([(73,y),(87,y)],LIGHT,1)
   d.box(63,36,75,55,BRASS);d.box(86,36,98,55,BRASS)
  for x,y in [(55,53),(105,53),(55,88),(105,88)]:d.screw(x,y)
  d.poly([(47,49),(62,42),(55,91),(42,100),(35,69)],BRASS)
  d.poly([(113,49),(98,42),(105,91),(118,100),(125,69)],BRASS)
  d.line([(42,58),(47,82)],CYAN,2);d.line([(118,58),(113,82)],CYAN,2)
 else:
  east=dir=='east'
  for i,(x,y) in enumerate([(27,61),(33,97),(56,122),(101,51),(125,81),(111,116)]):
   d.poly([(80,75),(x,y),(x-6,y+13),(x+5,y+19),(x+16,y+7),(92,83)],DARK)
   d.box(x-4,y+10,x+7,y+18,BRASS,r=1)
  d.poly([(38,57),(65,38),(111,45),(129,73),(111,104),(58,112),(31,84)],PANEL)
  d.poly([(51,62),(69,47),(109,52),(117,73),(103,94),(61,99),(42,82)],GREY)
  d.poly([(65,60),(95,50),(109,68),(101,87),(74,93),(57,78)],DARK)
  face_plate(d,81 if east else 52,61,28,22,dir)
  if east:
   d.box(111,66,141,77,BRASS);d.box(132,66,150,77,DARK)
   d.box(110,81,138,91,BRASS);d.box(130,81,147,91,DARK)
  else:
   d.box(18,65,49,76,BRASS);d.box(9,65,27,76,DARK)
   d.box(20,80,49,91,BRASS);d.box(11,80,28,91,DARK)
  d.poly([(60,42),(77,34),(93,37),(88,95),(74,104),(61,93)],BRASS)
  d.line([(68,45),(66,88)],CYAN,2);d.screw(76,57)
 d.save('Bulwark_'+dir)
def command(dir):
 d=D()
 # Hovering, tapered command body and three radio aerials rather than humanoid silhouette.
 d.ellipse(57,126,103,140,(22,35,47,105),None)
 d.poly([(63,111),(97,111),(102,123),(87,131),(73,131),(58,123)],DEEP);d.line([(63,121),(97,121)],CYAN,3)
 if dir in ('north','south'):
  d.poly([(80,35),(111,49),(118,80),(103,112),(80,121),(57,112),(42,80),(49,49)],PANEL)
  d.poly([(80,46),(101,58),(108,82),(96,105),(80,112),(64,105),(52,82),(59,58)],GREY)
  d.box(64,50,96,77,DARK,r=4);face_plate(d,67,53,26,19,dir)
  d.poly([(47,58),(31,48),(26,72),(48,87)],DARK);d.poly([(113,58),(129,48),(134,72),(112,87)],DARK)
  d.line([(34,58),(31,69)],CYAN if dir=='south' else BRIGHT,2);d.line([(125,58),(129,69)],CYAN if dir=='south' else BRIGHT,2)
  for x,y in [(62,42),(80,28),(98,42)]:
   d.line([(x,y+8),(x,y-10)],DARK,3);d.ellipse(x-3,y-13,x+3,y-7,BRASS,OUT,1)
  d.box(66,81,94,101,DARK)
  if dir=='south':
   d.line([(70,90),(75,87),(81,93),(87,86),(91,89)],CYAN,2)
  else:
   for y in range(86,99,5): d.line([(70,y),(90,y)],LIGHT,1)
  d.screw(61,83);d.screw(99,83)
 else:
  east=dir=='east'
  d.poly([(57,42),(93,42),(110,59),(116,81),(101,113),(80,121),(58,107),(43,80),(46,58)],PANEL)
  d.poly([(60,54),(92,52),(105,70),(97,100),(78,112),(60,98),(51,79)],GREY)
  face_plate(d,79 if east else 49,61,29,22,dir)
  d.poly([(72,48),(56,35),(42,49),(56,82),(72,90),(83,66)],DARK)
  d.line([(57,44),(68,67),(61,78)],CYAN,3)
  for x,y in [(58,33),(78,26),(93,42)]:
   d.line([(x,y+12),(x+(-4 if east else 4),y-7)],DARK,3);d.ellipse(x-5,y-10,x+1,y-4,BRASS,OUT,1)
  d.box(78,90,94,105,BRASS);d.screw(80,95)
 d.save('Command_'+dir)
for fn in (linebot,heavy,bulwark,command):
 for dr in ('north','east','south','west'):fn(dr)
# Original packed module art with chassis-coded panel glyphs.
colors={'Line':'#65d9cc','Heavy':'#e3ad63','Bulwark':'#91aaf6','Command':'#df87c6'}
for id,color in colors.items():
 d=D(112,112)
 d.poly([(22,15),(84,15),(96,28),(96,84),(84,97),(22,97),(10,84),(10,28)],DARK)
 d.box(18,23,88,88,PANEL,r=6);d.box(25,28,80,74,GREY,r=5)
 d.box(33,34,72,66,DARK,r=4);d.box(39,40,66,60,DEEP,r=2)
 if id=='Line':d.line([(44,55),(50,45),(55,55),(62,45)],color,3)
 if id=='Heavy':d.box(43,45,62,55,color,outline=None,r=1);d.line([(42,60),(64,60)],BRIGHT,2)
 if id=='Bulwark':d.poly([(53,43),(64,49),(60,59),(46,59),(42,49)],color,None)
 if id=='Command':
  d.ellipse(49,48,57,56,color,None);d.line([(43,46),(53,39),(63,46)],color,2);d.line([(45,59),(53,64),(61,59)],color,2)
 for x in (22,78):d.screw(x,79)
 d.box(34,77,72,84,BRASS);d.line([(41,80),(65,80)],color,2)
 d.save('Module'+id)
# Fictional industrial faction insignia, not an existing franchise emblem.
d=D(128,128)
d.poly([(64,9),(110,33),(117,80),(85,116),(43,116),(11,80),(18,33)],DARK)
d.poly([(64,18),(100,38),(108,77),(80,106),(48,106),(20,77),(28,38)],PANEL)
d.poly([(64,28),(86,43),(74,57),(64,49),(54,57),(42,43)],BRASS)
d.poly([(35,51),(54,66),(64,58),(74,66),(93,51),(93,76),(78,92),(64,82),(50,92),(35,76)],DEEP)
d.line([(38,64),(54,78),(64,70),(74,78),(90,64)],CYAN,5)
d.save('Insignia')
# Heavy top-down manufacturing terminal 3x2.
d=D(216,144);d.poly([(8,20),(22,8),(194,8),(208,20),(208,124),(194,136),(22,136),(8,124)],DARK)
d.box(14,14,202,130,GREY,r=8);d.box(24,24,192,116,PANEL,r=4)
d.box(31,33,185,87,DARK,r=4);d.box(40,40,176,80,GREY,r=5)
d.box(70,45,146,76,'#24313b',r=4)
for x in (39,149):
 d.box(x,30,x+25,88,BRASS,r=3)
 for y in (39,54,69):d.line([(x+4,y),(x+20,y)],BRIGHT,2)
# mechanical arms
for x,sign in [(58,1),(158,-1)]:
 d.line([(x,39),(x+22*sign,55),(x+30*sign,72)],OUT,8);d.line([(x,39),(x+22*sign,55),(x+30*sign,72)],LIGHT,4)
 d.ellipse(x+18*sign-5,50,x+18*sign+5,60,BRASS,OUT,1)
d.box(35,93,102,111,DARK);d.box(39,96,98,108,DEEP)
d.line([(44,103),(55,99),(67,105),(81,99),(94,104)],CYAN,2)
d.box(110,93,180,111,DARK)
for x in range(118,174,12):d.box(x,98,x+7,106,BRASS,r=1,w=1)
for x in (31,185):
 for y in (26,112):d.screw(x,y)
d.save('AssemblyBay')
with zipfile.ZipFile(base/'assets'/'CISOriginalArt.zip','w',zipfile.ZIP_DEFLATED) as z:
 for p in sorted(root.glob('*.png')):z.write(p,str(p.relative_to(root.parent.parent)))
print(len(list(root.glob('*.png'))),'sprites',(base/'assets'/'CISOriginalArt.zip').stat().st_size)
