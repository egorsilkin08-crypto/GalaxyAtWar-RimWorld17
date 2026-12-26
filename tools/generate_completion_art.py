from PIL import Image, ImageDraw
from pathlib import Path
import zipfile
base=Path(__file__).resolve().parents[1]
root=base/'art'/'SWGAW'
def new(w=192,h=192):
    im=Image.new("RGBA",(w*2,h*2)); d=ImageDraw.Draw(im)
    def poly(points,fill,outline="#18232c",width=3):
        p=[(int(x*2),int(y*2)) for x,y in points]; d.polygon(p,fill=fill); d.line(p+[p[0]],fill=outline,width=width*2,joint="curve")
    def box(bounds,fill,outline="#18232c",r=4,width=2):
        d.rounded_rectangle(tuple(int(v*2) for v in bounds),r*2,fill,outline,width*2)
    def ellipse(bounds,fill,outline="#18232c",width=2):
        d.ellipse(tuple(int(v*2) for v in bounds),fill,outline,width*2)
    def save(path):
        p=root/(path+'.png');p.parent.mkdir(parents=True,exist_ok=True);im.resize((w,h),Image.Resampling.LANCZOS).save(p)
    return poly,box,ellipse,save
poly,box,ell,save=new()
# broad angular hull, paired side tracks, off-center crew blister and split cannon mount
for x in (13,144):
    box((x,37,x+34,158),"#253743",r=8)
    for y in range(44,150,11): box((x+4,y,x+30,y+7),"#607080",r=1,width=1)
poly([(49,24),(132,24),(155,55),(146,139),(126,165),(62,165),(40,139),(33,55)],"#53707d")
poly([(53,34),(127,34),(140,57),(129,132),(114,150),(72,150),(50,130),(44,58)],"#344a5b")
for x in (57,118): box((x,110,x+15,145),"#9d7244",r=3)
box((56,52,135,112),"#243541",r=12); poly([(69,57),(122,57),(131,76),(119,103),(70,103),(61,79)],"#738996")
box((85,8,107,74),"#283947",r=3);box((81,10,111,27),"#b48c55",r=4);box((88,0,104,12),"#263740",r=2)
ell((70,68,91,90),"#15232b")
box((74,72,87,84),"#75d9cf",r=2); box((107,74,122,87),"#234a52",r=3)
for x in (49,134):
 for y in (49,128):ell((x-3,y-3,x+3,y+3),"#b5c4ca",width=1)
box((80,127,112,139),"#233943",r=3);box((88,130,104,134),"#77d2c8",r=1,width=1)
save("CIS/SiegeVehicle")
poly,box,ell,save=new(112,112)
poly([(17,32),(93,32),(105,51),(91,87),(21,87),(8,51)],"#344b5a")
box((26,23,86,73),"#607a89",r=7); box((36,32,76,58),"#223545",r=4);box((43,40,69,51),"#74d4cd",r=2)
box((19,63,93,78),"#ad8250",r=2);save("CIS/SiegeModule")

# Dedicated new contraband guns / item graphics.
for id,w,h,body,accent in [
 ('HeavyPistol',128,88,'#566777','#d48851'),('Rifle',180,88,'#435b66','#52b9a9'),
 ('FlashLauncher',140,88,'#576480','#e6c768')]:
 poly,box,ell,save=new(w,h)
 poly([(12,31),(int(w*.68),24),(w-12,36),(w-14,53),(int(w*.40),57),(28,57),(22,64),(7,56)],body)
 box((w-32,29,w-5,48),'#263943',r=3)
 box((int(w*.38),50,int(w*.52),77),'#293948',r=3)
 box((int(w*.46),18,int(w*.66),28),accent,r=2)
 box((int(w*.26),35,int(w*.57),42),accent,r=2)
 if id=='Rifle':poly([(9,34),(1,28),(5,60),(37,57),(38,48)],'#25333a')
 if id=='FlashLauncher':ell((w-46,25,w-11,59),'#8b8b70');ell((w-37,31,w-18,49),'#e6d887')
 save('CartelGear/'+id)
for id in ('Documents','Medkit','FlashPulse','Cache'):
 poly,box,ell,save=new(128,96)
 if id=='Documents':
  box((23,26,99,78),'#514b42',r=5);box((29,20,94,68),'#baae8d',r=2)
  for j in range(4):box((37,30+j*7,83,33+j*7),'#4c6a73',r=1,width=1)
  box((78,52,106,76),'#32515a',r=3)
 elif id=='Medkit':
  box((19,20,109,78),'#48545c',r=7);box((48,9,80,25),'#34434b',r=3)
  box((25,28,103,70),'#a5b5b5',r=3);box((56,33,71,65),'#3d9b77',r=1);box((47,42,81,55),'#3d9b77',r=1)
 elif id=='FlashPulse':
  ell((35,18,93,76),'#f7e3a4','#c69042');ell((47,30,81,64),'#fff5d3','#e7c875')
 else:
  box((6,17,122,80),'#3d544f',r=6);box((14,24,60,70),'#64796d',r=3);box((65,24,114,70),'#526961',r=3)
  for x in (19,69):box((x,31,x+37,38),'#92a79b',r=1,width=1);box((x+11,51,x+29,57),'#c9ab6e',r=1)
 save('CartelGear/'+id)
# Apparel uses native RimWorld body-type textures, distinct from base armors.
for body in ('Male','Female','Thin','Hulk','Fat','Child'):
 width={'Thin':22,'Hulk':41,'Fat':38,'Child':21}.get(body,30)
 for direction in ('north','south','east'):
  poly,box,ell,save=new(128,128)
  cx=64; top=42 if body!='Child' else 49
  poly([(cx-width,top),(cx+width,top),(cx+width-6,90),(cx-width+6,90)],'#475c59')
  if direction=='east':
   box((cx-10,top+4,cx+width-4,80),'#8d815f',r=5);box((cx-15,top+9,cx-9,79),'#273a3c',r=2)
  else:
   box((cx-width+4,top+6,cx-3,78),'#817961',r=3);box((cx+3,top+6,cx+width-4,78),'#817961',r=3)
  box((cx-width+7,81,cx+width-7,88),'#293b3c',r=2)
  if direction=='south':box((cx-5,top+18,cx+5,top+26),'#76c0ac',r=1)
  save('CartelGear/Vest_'+body+'_'+direction)
for direction in ('north','south','east'):
 poly,box,ell,save=new(128,128)
 poly([(37,41),(45,29),(82,29),(94,43),(89,73),(78,82),(49,79),(36,62)],'#5d706d')
 if direction=='north':box((47,44,81,69),'#354b4b',r=6);box((54,54,75,58),'#b8a46b',r=1)
 elif direction=='south':box((44,42,85,55),'#172e36',r=3);box((49,45,81,50),'#7ccec7',r=1);box((57,60,72,73),'#34474b',r=3)
 else:box((65,42,89,56),'#172e36',r=3);box((75,44,86,49),'#7ccec7',r=1);ell((40,48,58,66),'#8c8060')
 save('CartelGear/Helmet_'+direction)
# Ground icons separate from worn texture.
for id in ('Helmet','Vest'):
 poly,box,ell,save=new(112,112)
 if id=='Helmet':
  poly([(26,34),(40,18),(76,18),(88,35),(86,81),(57,93),(28,80)],'#657a73');box((33,37,80,54),'#19363e',r=5);box((40,42,74,49),'#78c9bb',r=2)
 else:
  poly([(20,26),(42,20),(49,34),(63,34),(70,20),(92,26),(86,94),(26,94)],'#455c58');box((29,37,53,83),'#8e8062');box((59,37,83,83),'#8e8062')
 save('CartelGear/'+id)
# Three structurally distinct elite headpieces. New designs, not franchise character art.
for id in ('Ram','Signal','Scope'):
 for direction in ('north','south','east','item'):
  poly,box,ell,save=new(128,128); front=direction in ('south','item')
  if id=='Ram':
   poly([(29,41),(43,25),(85,25),(99,43),(96,74),(83,88),(43,88),(30,70)],'#64606b')
   box((33,48,46,75),'#a16c45',r=3);box((82,48,94,75),'#a16c45',r=3)
   if front:box((47,44,81,54),'#24323e',r=2);box((51,47,77,51),'#f4b875',r=1)
   elif direction=='north':box((46,45,82,70),'#3c4750',r=3)
   else:box((67,43,96,57),'#263843',r=3);box((74,47,92,51),'#f4b875',r=1)
   poly([(48,68),(80,68),(76,83),(52,83)],'#384954')
  elif id=='Signal':
   poly([(37,73),(30,54),(43,29),(65,18),(89,29),(100,57),(88,91),(44,92)],'#647b74')
   poly([(43,48),(59,37),(80,40),(88,58),(81,80),(48,80)],'#2f4947')
   box((57,10,69,40),'#435c58',r=2);box((62,9,68,17),'#f4d58b',r=1)
   if front:ell((43,45,61,62),'#d8c56b');ell((67,45,85,62),'#d8c56b')
   elif direction=='east':ell((72,45,90,63),'#d8c56b')
   else:box((48,47,82,73),'#435f58',r=3)
  else:
   poly([(39,28),(77,26),(90,42),(90,68),(80,80),(47,80),(35,60)],'#6c5969')
   if front:box((38,39,89,56),'#192e3a',r=2);box((44,43,84,52),'#83c7dc',r=1);ell((64,42,78,56),'#9ce1ec',width=1)
   elif direction=='east':box((64,39,96,55),'#263944',r=4);ell((78,40,92,54),'#83c7dc',width=1)
   else:box((48,39,81,70),'#454959',r=3)
   box((37,52,46,75),'#b69657',r=2);box((78,53,87,74),'#b69657',r=2)
  save('CartelGear/Elite'+id+('' if direction=='item' else '_'+direction))
poly,box,ell,save=new(112,112)
poly([(22,31),(55,15),(91,31),(98,66),(76,93),(35,93),(13,63)],'#46565d')
ell((28,26,86,84),'#253b45');ell((36,35,78,77),'#628982');ell((48,46,66,64),'#ecc071')
for x,y in ((25,47),(83,47),(55,82)):ell((x-3,y-3,x+3,y+3),'#b4b9a8',width=1)
save('CartelGear/PulseMine')
base.joinpath('assets').mkdir(exist_ok=True)
with zipfile.ZipFile(base/'assets'/'CompletionOriginalArt.zip','w',zipfile.ZIP_DEFLATED) as z:
 for p in sorted(root.rglob('*.png')):z.write(p,p.relative_to(root.parent))
