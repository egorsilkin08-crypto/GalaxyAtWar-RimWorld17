"""Static economy and combat checks. Base-game inputs are reference estimates,
not actual vendor quotes; output-to-input ratios exclude quality, labour and trade factors."""
from pathlib import Path
from collections import Counter
import math, re, xml.etree.ElementTree as ET
R=Path(__file__).resolve().parent.parent
D={n.findtext('defName'):n for f in (R/'Defs').glob('*.xml') for n in ET.parse(f).getroot() if n.findtext('defName')}
base={'Steel':1.9,'Plasteel':9,'ComponentIndustrial':32,'Jade':5,'Gold':10,'Cloth':1.5,'MedicineIndustrial':18,'WoodLog':1.2}
v=base|{n:float(x.findtext('statBases/MarketValue')) for n,x in D.items() if x.find('statBases/MarketValue') is not None}
rules=(R/'Source/Rules.cs').read_text()
heroes=(R/'Source/Heroes.cs').read_text()
errors=[];count=0
def check(ok,msg):
 global count
 count+=1
 if not ok: errors.append(msg)
def num(x,k):return float(x.findtext(k))
def value(n):return v[n]
for n,price in v.items():check(math.isfinite(price) and price>0,'Non-positive price '+n)
print('РАСЧЁТНЫЕ ЦЕНЫ РЕЦЕПТОВ (серебро; оценка, не фактические торговые цены)')
print('Рецепт | стоимость входа | заявленная стоимость выхода | отношение')
products=Counter();ratios=[]
for n,x in sorted(D.items()):
 if x.tag!='RecipeDef' or x.find('products') is None:continue
 inputs=[(i.findtext('filter/thingDefs/li'),float(i.findtext('count'))) for i in x.findall('ingredients/li')]
 out=[(i.tag,float(i.text)) for i in x.find('products')]
 inp=sum(v[k]*q for k,q in inputs);output=sum(v[k]*q for k,q in out);ratio=output/inp
 check(.95<=ratio<=2.85,f'Craft price outlier {n}: {ratio:.2f}')
 check(num(x,'workAmount')>0 and all(q>0 for _,q in inputs+out),'Invalid time/count '+n)
 check(all(k in v for k,_ in inputs+out),'Unknown priced item '+n)
 for k,q in out:products[k]+=1
 ratios.append((n,ratio));print(f'{n:<32} {inp:8.1f} -> {output:8.1f}  {ratio:.2f}')
print('\nБОЕВЫЕ ПОКАЗАТЕЛИ ОРУЖИЯ (сырой урон/сек до точности, брони, навыков)')
melee={}
for n,x in sorted(D.items()):
 if not n.startswith('SW_') or x.find('tools/li/power') is None or 'weaponTags' not in {i.tag for i in x}:continue
 t=x.find('tools/li')
 power=num(t,'power');cd=num(t,'cooldownTime')
 check(power>0 and cd>0,n+' invalid melee attack')
 verb=x.find('verbs/li')
 if verb is None:
  ap=num(t,'armorPenetration');dps=power/cd
  melee[n]=(power,ap,cd)
  check(0<=ap<=1 and 3<=dps<=30,n+' melee out of bounds')
  print(f'{n:<32} {dps:5.2f} DPS | пробитие {ap:.2f}')
 else:
  proj=D[verb.findtext('defaultProjectile')].find('projectile')
  burst=num(verb,'burstShotCount');dps=num(proj,'damageAmountBase')*burst/(num(verb,'warmupTime')+num(x,'statBases/RangedWeapon_Cooldown')+(burst-1)*num(verb,'ticksBetweenBurstShots')/60)
  check(x.attrib.get('ParentName')=='BaseGun' and x.find('recipeMaker') is None and x.find('costList') is None and products[n]==1,n+' alternate crafting bypass')
  for acc in ('AccuracyTouch','AccuracyShort','AccuracyMedium','AccuracyLong'):check(0<num(x,'statBases/'+acc)<=1,n+' invalid accuracy')
  check(3<dps<20 and 0<num(proj,'armorPenetrationBase')<=1,n+' ranged out of bounds')
  print(f'{n:<32} {dps:5.2f} DPS | пробитие {num(proj,"armorPenetrationBase"):.2f}')
colors=['SW_Lightsaber'+c for c in ('Blue','Red','Green','Purple')]
check(len({melee[n] for n in colors})==1 and len({v[n] for n in colors})==1,'Saber colour is not cosmetic')
check(melee['SW_HeavyBlade'][0]>melee['SW_DoubleBlade'][0] and melee['SW_PairedBlade'][2]<melee['SW_CrossguardBlade'][2],'Specializations lost')
print('\nЖИВОТНЫЕ (цена заказа и базовая стоимость)')
aprice={k:int(p) for k,p in re.findall(r'"(SW_Kind\w+)"\s*=>\s*(\d+)',rules)}
for n,x in sorted(D.items()):
 if not n.startswith('SW_Kind') or x.tag!='PawnKindDef':continue
 race=x.findtext('race');price=aprice[n]
 check(v[race]<=price<=v[race]*1.35,n+' delivery price unbalanced')
 check(num(D[race],'race/baseHungerRate')>0,n+' hunger')
 check(num(D[race],'race/baseHealthScale')>0,n+' health')
 print(f'{n:<32} {price:5d} (стоимость {v[race]:.0f})')
check(len(aprice)==12,'All animal prices exist')
print('\nБРОНЯ И ОДЕЖДА')
for n,x in sorted(D.items()):
 if x.find('apparel') is None:continue
 a=[num(x,'statBases/ArmorRating_'+k) for k in ('Sharp','Blunt','Heat')]
 check(all(0<=k<=1 for k in a),n+' armor outside bounds')
 check(bool(x.findall('apparel/bodyPartGroups/li')) and bool(x.findall('apparel/layers/li')),n+' missing wear slots')
 print(n,', '.join(f'{k:.0%}' for k in a),'стоимость',v[n])
check(num(D['SW_HollowAscendantMantle'],'statBases/ArmorRating_Sharp')>num(D['SW_HollowMantle'],'statBases/ArmorRating_Sharp'),'Ascendant reward not an upgrade')
print('\nГЕРОИ: цена вербовки / базовая стоимость выданного снаряжения')
for name,weapon,price,armor,head in re.findall(r'new Hero\("([^"]+)", "[^"]+", "[^"]+", "(SW_\w+)", (\d+), [^\n]*?armor: "(SW_\w+)", headgear: "(SW_\w+)"\)',heroes):
 kit=v[weapon]+v[armor]+v[head];fee=int(price)
 check(fee>=kit*.7,name+' excessive gear discount')
 print(name,fee,'/',kit)
check(len(re.findall(r'new Hero\("',heroes))==9,'Hero catalog size')
print('\nДРОИДЫ: сохраняется стоимость модуля при развёртывании')
for role in ('Research','Repair','Combat','Walker','Probe'):
 module='SW_'+role+'Droid';mobile='SW_Mobile'+role
 check(v[module]==v[mobile],module+' deploy/fold value mismatch')
 check(products[module]==1,module+' missing unique crafting recipe')
 print(role,v[module])
expected= v['SW_ForceCrystal']+1.5*v['SW_Holocron']+.35*v['SW_SoulPrism']+.25*v['SW_SithHolocron']
fee=int(re.search(r'ExpeditionPrice = (\d+)',rules).group(1))
check(.5*expected<=fee<=.8*expected,'Expedition price outside selected risk/reward band')
print(f'\nЭкспедиция: ожидаемая базовая стоимость добычи {expected:.1f}, цена {fee} (не гарантия дохода).')
print('\nФРАКЦИИ И НАСЛЕДИЯ')
for name in ('Dominion','Alliance','Syndicate'):
 n=D['SW_Soldier'+name]
 cap=float(n.findtext('apparelMoney').split('~')[1])
 check(num(n,'combatPower')>=70,name+' underestimated raid cost')
 if name!='Syndicate':check(cap>=v['SW_FieldArmor'],name+' body armor cannot be afforded')
 print(name,'combatPower',num(n,'combatPower'),'armor budget',n.findtext('apparelMoney'))
B={n.findtext('defName'):n for f in (R/'Biotech/Defs').glob('*.xml') for n in ET.parse(f).getroot()}
for n,x in B.items():
 if x.tag!='GeneDef':continue
 check(-2<=num(x,'biostatMet')<=1,n+' metabolic cost')
 check(0<=num(x,'biostatCpx')<=3,n+' complexity')
 if n=='SW_GeneHollow':
  check(num(x,'statOffsets/MeleeDodgeChance')==.05 and num(x,'biostatMet')==0,'Hollow needs a meaningful benefit')
 print(n,'metabolic',num(x,'biostatMet'))
print(f'Рецептов: {len(ratios)}. Диапазон расчётных коэффициентов: {min(x[1] for x in ratios):.2f}–{max(x[1] for x in ratios):.2f}.')
print(f'Проверок: {count}; ошибок: {len(errors)}')
for e in errors:print('FAIL:',e)
raise SystemExit(bool(errors))
