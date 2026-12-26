"""Offline structural validation. Does not replace a RimWorld runtime test."""
from pathlib import Path
from collections import Counter
import re, struct, xml.etree.ElementTree as ET
R=Path(__file__).resolve().parent.parent
errors=[]; count=0

def check(ok,msg):
 global count
 count+=1
 if not ok: errors.append(msg)

def value(node,path,default=''):
 v=node.findtext(path);return v.strip() if v else default

def vals(node,path):return [(x.text or '').strip() for x in node.findall(path)]

xmls={}
for p in R.rglob('*.xml'):
 try:xmls[p]=ET.parse(p).getroot()
 except Exception as e:errors.append(str(p)+': '+str(e))
a=xmls.get(R/'About/About.xml');check(a is not None and a.tag=='ModMetaData','About metadata');check(value(a,'packageId')=='OpenAI.StarWarsGalaxyAtWar','Changed packageId');check(vals(a,'supportedVersions/li')==['1.7'],'Incorrect target version')
lf=xmls.get(R/'LoadFolders.xml');check(lf is not None and vals(lf,'v1.7/li')==['/','1.7','Biotech'],'LoadFolders missing');check(lf.find('v1.7/li[@IfModActive]').attrib.get('IfModActive','').lower()=='ludeon.rimworld.biotech','Missing DLC gate')
records={};dlc=set()
for p,root in xmls.items():
 if p.parent.name!='Defs':continue
 check(root.tag=='Defs','Invalid Defs root: '+p.name)
 for n in root:
  name=value(n,'defName');check(name.startswith('SW_'),'Unscoped defName '+name);check(name not in records,'Duplicate defName '+name);records[name]=n;check(bool(value(n,'label')),name+' missing label')
  if 'Biotech' in p.parts:dlc.add(name);check(n.attrib.get('MayRequire','').lower()=='ludeon.rimworld.biotech',name+' missing optional DLC gate')
legacy={ 'SW_KyberCrystal','SW_Durasteel','SW_ElectronicParts','SW_ResonanceCore','SW_LightsaberEngineering','SW_BlasterEngineering','SW_MaterialEngineering','SW_ResonanceEngineering','SW_GalacticResearch','SW_LightsaberBlue','SW_LightsaberRed','SW_LightsaberGreen','SW_LightsaberPurple','SW_BlasterPistol','SW_BlasterRifle','SW_ProjectileBlasterBolt','SW_ProjectilePulseBolt','SW_TrainingStaff','SW_ResonanceGlaive','SW_PulseCarbine','SW_MakeBlueLightsaber','SW_MakeRedLightsaber','SW_MakeGreenLightsaber','SW_MakePurpleLightsaber','SW_MakeBlasterPistol','SW_MakeBlasterRifle','SW_MakePulseCarbine','SW_MakeTrainingStaff','SW_MakeResonanceGlaive','SW_RefineDurasteel','SW_MakeElectronicParts','SW_GrowKyberCrystal','SW_MakeResonanceCore'}
check(legacy<=set(records),'Missing legacy defs: '+str(legacy-set(records)))
strings={'SW_TrooperWeaponLine','SW_TrooperWeaponScout','SW_TrooperWeaponHeavy','SW_TrooperWeaponOfficer','SW_TrooperGearLine','SW_TrooperGearScout','SW_TrooperGearHeavy','SW_TrooperGearOfficer','SW_GalacticMelee','SW_GalacticRanged','SW_GalacticArmor','SW_HeroCostume','SW_Animal','SW_DinDjarinGear','SW_Add','SW_Tol','SW_'}
for p,root in xmls.items():
 if p.parent.name not in ('Defs','Patches'):continue
 for e in root.iter():
  text=(e.text or '').strip()
  if text.startswith('SW_') and e.tag!='defName':check(text in records or text in strings,'Unknown mod reference '+text+' in '+p.name)
  if e.tag.startswith('SW_'):check(e.tag in records,'Unknown compact Def key '+e.tag)
  if text in dlc and p.parent.name=='Defs' and 'Biotech' not in p.parts:
   # Every cross-reference to the optional gene/xenotype must sit inside a MayRequire subtree.
   path=[]
   def route(n):
    if n is e:return [n]
    for child in n:
     q=route(child)
     if q:return [n]+q
    return []
   path=route(root);check(any('MayRequire' in x.attrib for x in path),'Ungated DLC reference '+text)
  if e.tag in dlc and 'Biotech' not in p.parts:
   # Xenotype names in compact lists are in a gated xenotypeSet, checked above via parent traversal.
   def gated(n,target,active=False):
    active=active or 'MayRequire' in n.attrib
    if n is target:return active
    return any(gated(c,target,active) for c in n)
   check(gated(root,e),'Ungated DLC key '+e.tag)
by=Counter(n.tag for n in records.values());things={k:n for k,n in records.items() if n.tag=='ThingDef'};research={k:n for k,n in records.items() if n.tag=='ResearchProjectDef'};recipes={k:n for k,n in records.items() if n.tag=='RecipeDef'}
# Research graph with exact gating of intermediate craftables.
external_research={'Machining','DrugProduction'}
def closure(k,active=()):
 if k not in research:return {k}
 if k in active:errors.append('Research cycle: '+str(active+(k,)));return set()
 result={k}
 for x in vals(research[k],'prerequisites/li'):
  check(x in research or x in external_research,'Unknown prerequisite '+x);result|=closure(x,active+(k,))
 return result
check(len({(value(n,'researchViewX'),value(n,'researchViewY')) for n in research.values()})==len(research),'Research coordinates overlap')
for k,n in research.items():check(value(n,'tab')=='SW_GalacticResearch',k+' tab');check(float(value(n,'baseCost','0'))>0,k+' cost');closure(k)
external={'Steel','Plasteel','Gold','Jade','ComponentIndustrial','Silver','WoodLog','Cloth','MedicineIndustrial'}
products={};ingredients={};gates={};cropgates={}
for name,n in recipes.items():
 pre=value(n,'researchPrerequisite');check(pre in research,name+' missing gate');check(float(value(n,'workAmount','0'))>0,name+' invalid work')
 worktables=vals(n,'recipeUsers/li');check(worktables and set(worktables)<={'TableMachining','FabricationBench','DrugLab','SW_CantinaBench','SW_SmokeBench','SW_MandalorianForgeBench'},name+' invalid worktable')
 prod=list(n.find('products'));check(len(prod)==1,name+' invalid product count')
 for p in prod:
  key=p.tag;check(key in things,name+' undefined product');check(int(p.text)>0,name+' nonpositive output');check(key not in products,name+' duplicate product');products[key]=name;gates[key]=pre
  ing=[]
  for li in n.findall('ingredients/li'):
   keys=vals(li,'filter/thingDefs/li');check(len(keys)==1,name+' ambiguous ingredient');check(float(value(li,'count','0'))>0,name+' nonpositive ingredient count');ing+=keys
   for item in keys:check(item in external or item in things,name+' unknown ingredient '+item)
  check(set(ing)==set(vals(n,'fixedIngredientFilter/thingDefs/li')),name+' inconsistent fixed filter');ingredients[key]=set(ing)
for name,n in things.items():
 if n.find('plant') is not None:
  harvested=value(n,'plant/harvestedThingDef');check(harvested in things,name+' missing harvested item');reqs=vals(n,'plant/sowResearchPrerequisites/li');check(len(reqs)==1 and reqs[0] in research,name+' cultivation gate');cropgates[harvested]=reqs[0]
 for verb in n.findall('verbs/li'):
  key=value(verb,'defaultProjectile');check(key in things and things[key].find('projectile') is not None,name+' undefined projectile');check(float(value(verb,'range','0'))>0,name+' invalid range')
 for t in n.findall('tools/li'):check(float(value(t,'power','0'))>0 and float(value(t,'cooldownTime','0'))>0,name+' invalid attack')
reachable=set(external)|{'SW_ForceCrystal'}|set(cropgates)
while True:
 new=reachable|{key for key,ins in ingredients.items() if ins<=reachable}
 if new==reachable:break
 reachable=new
check(set(products)<=reachable,'Uncraftable products '+str(set(products)-reachable))
for key,ins in ingredients.items():
 pre=closure(gates[key]);
 for i in ins:
  if i in gates:check(gates[i] in pre,key+' ingredient research unreachable: '+i)
  if i in cropgates:check(cropgates[i] in pre,key+' crop research unreachable: '+i)
# Textures, all graphic directions and body texture variants. PNG headers checked independently of Pillow.
textures={p.relative_to(R/'Textures').as_posix() for p in (R/'Textures').rglob('*.png')};used=set()
def tex(path,variants=('',)):
 if not path.startswith('SWGAW/'):return
 for suf in variants:
  key=path+suf+'.png';check(key in textures,'Missing texture '+key);used.add(key)
for key,n in records.items():
 for e in n.iter():
  text=(e.text or '').strip()
  if e.tag in ('texPath','iconPath','factionIconPath') and text.startswith('SWGAW/'):
   if 'Animals/' in text or 'Droids/' in text:
    tex(text,('_south','_north','_east','_west'))
   elif e.tag == 'texPath' and value(n,'graphicData/graphicClass') == 'Graphic_Multi':
    tex(text); tex(text,('_south','_north','_east','_west'))
   else:tex(text)
  if e.tag=='wornGraphicPath':
   if 'Overhead' in vals(n,'apparel/layers/li'):tex(text,tuple('_'+x for x in ['south','north','east','west']))
   else:tex(text,tuple('_'+b+'_'+d for b in ['Male','Female','Thin','Hulk','Fat','Child','Baby'] for d in ['south','north','east','west']))
  if e.tag=='clipPath' and text.startswith('SWGAW/'):check((R/'Sounds'/(text+'.ogg')).is_file(),'Missing sound '+text)
for i in range(22):tex('SWGAW/UI/Powers/'+str(i))
for name in ('Guardian','Consular','Marauder','Inquisitor'):tex('SWGAW/UI/Disciplines/'+name)
rules=(R/'Source/Rules.cs').read_text(encoding='utf-8')
intro_count=int(re.search(r'public const int IntroFrameCount = (\d+);',rules).group(1))
intro_fps=int(re.search(r'public const int IntroFramesPerSecond = (\d+);',rules).group(1))
check(intro_count==302 and intro_fps==15,'Intro timing differs from the shipped cinematic')
intro_paths={f'SWGAW/Intro/{i:04d}' for i in range(intro_count)}
for path in sorted(intro_paths):tex(path)
tex('SWGAW/UI/GalaxyAtWarLoadingScreen')
tex('SWGAW/Effects/SoulHalo');tex('SWGAW/Effects/SoulAscendant');tex('SWGAW/Effects/DanceHand');tex('SWGAW/Effects/DroneOrbit');tex('SWGAW/Effects/ForceLightAura');tex('SWGAW/Effects/ForceDarkAura');
for direction in ('south','north','east','west'):
 for frame in range(8): tex('SWGAW/Droids/Walker_'+direction+'_'+str(frame))
check(textures==used,'Unused or untracked textures: '+str(sorted(textures-used)))
for rel in sorted(textures):
 p=R/'Textures'/rel;b=p.read_bytes();check(b[:8]==b'\x89PNG\r\n\x1a\n','Invalid PNG header '+rel)
 expected=(480,270,8,2) if rel.startswith('SWGAW/Intro/') else (1672,941,8,2) if rel.endswith("GalaxyAtWarLoadingScreen.png") else ((128,128,8,6) if "/UI/Powers/" in rel or "/UI/Disciplines/" in rel else ((512,512,8,6) if rel in {'SWGAW/Ships/'+n+'.png' for n in ('Smuggler','DarkWing','Crimson','Explorer','Envoy','Courier')} else (256,256,8,6)))
 check(len(b)>=26 and struct.unpack('>IIBB',b[16:26])==expected,'Invalid texture format '+rel)
# Localization completeness, indexed paths, optional DLC translation folder.
translations=set()
for p,root in xmls.items():
 if 'DefInjected' not in p.parts:continue
 check(p.is_relative_to(R/'Languages') or p.is_relative_to(R/'Biotech/Languages'),'Localization is outside active game directories: '+str(p.relative_to(R)))
 check(root.tag=='LanguageData','Wrong translation root '+str(p));typ=p.parent.name
 for e in root:
  name,*path=e.tag.split('.');node=records.get(name);check(node is not None and node.tag==typ,'Invalid localized def '+e.tag);check(e.tag not in translations,'Duplicate translation '+e.tag);translations.add(e.tag);check(bool((e.text or '').strip()),'Empty translation '+e.tag)
  if node is None:continue
  for part in path:
   if node is None:break
   if part.isdigit():node=node[int(part)] if int(part)<len(node) else None
   else:node=node.find(part)
  check(node is not None,'Translation path not defined '+e.tag)
  check(node is not None and node.text==e.text and not re.search('[a-zA-Z]',e.text),'Missing Russian fallback '+e.tag)
  if name in dlc:check('Biotech' in p.parts,'Optional localization in base folder '+name)
for key,n in records.items():
 for tag in ('label','description','jobString','generalTitle','generalDescription','labelNoun','labelPlural'):
  if n.find(tag) is not None:check(key+'.'+tag in translations,'Missing Russian translation '+key+'.'+tag)
 for i,t in enumerate(n.findall('tools/li')):
  if t.find('label') is not None:check(f'{key}.tools.{i}.label' in translations,'Missing attack translation '+key)
# Compiled code references and binary presence. Validate literals rather than prefixes used by queries.
cs='\n'.join(p.read_text(encoding='utf-8-sig') for p in (R/'Source').glob('*.cs'))
for k in sorted(set(re.findall(r'"(SW_[A-Za-z0-9_]*)"',cs))):check(k in records or k in strings,'Missing C# Def '+k)
check((R/'1.7/Assemblies/GalaxyAtWar.dll').is_file() and (R/'1.7/Assemblies/GalaxyAtWar.dll').read_bytes()[:2]==b'MZ','No compiled .NET DLL')
assembly_dir=R/'1.7/Assemblies'
check(assembly_dir.is_dir() and {p.name for p in assembly_dir.iterdir()}=={'GalaxyAtWar.dll'},'Missing assembly folder or unexpected shipped dependencies')
check('class GalacticGame : GameComponent' in cs,'GameComponent missing')
check('class ConsoleTab' in cs,'Main tab source missing')
# Invariants of content counts, package root and optional content.
check(by['FactionDef']==4,'Expected four factions');check(sum(n.find('race') is not None and name.startswith('SW_Animal') for name,n in things.items())==12,'Expected twelve animal races')
for race_name,n in things.items():
 if n.find('race') is None:continue
 kinds=[k for k in records.values() if k.tag=='PawnKindDef' and value(k,'race')==race_name]
 check(len(kinds)==1,race_name+' missing or duplicate PawnKind')
 for kind in kinds:check(len(kind.findall('lifeStages/li'))==len(n.findall('race/lifeStageAges/li')),race_name+' mismatched life stages')
 if race_name.startswith('SW_Animal'):check(bool(n.findall('race/wildBiomes/*')),race_name+' missing biome')
 else:check(not n.findall('race/wildBiomes/*'),race_name+' mobile droid must not spawn in wild biomes')
for predator in ('SW_AnimalNexu','SW_AnimalRancor'):
 check(value(things[predator],'race/predator').lower()=='true',predator+' lacks predator behavior');check(by['XenotypeDef']==5,'Expected five optional xenotypes');check(by['ChemicalDef']==5,'Expected five chemical definitions');check(sum(n.find('skyfaller') is not None for n in things.values())==9,'Expected nine ship arrivals');check(by['MainButtonDef']==1,'Main button missing')
# RC-specific cross-reference and integration invariants.
for drug,chemical,table in [('SW_CantinaBeer','SW_ChemCantinaAlcohol','SW_CantinaBench'),('SW_CantinaVodka','SW_ChemCantinaAlcohol','SW_CantinaBench'),('SW_CloudCigar','SW_ChemCloudTobacco','SW_SmokeBench')]:
 n=things[drug];c=records[chemical];coupling=n.find('comps/li/chemical')
 check(coupling is not None and coupling.text==chemical,drug+' wrong chemical')
 add=records[value(c,'addictionHediff')];tol=records[value(c,'toleranceHediff')];check(value(add,'hediffClass')=='Hediff_Addiction',drug+' no addiction class');check(value(add,'chemicalNeed') in records,drug+' no chemical need');check(value(tol,'comps/li[2]/chemical')==chemical,drug+' tolerance chemical mismatch')
 check(value(recipes[products[drug]],'recipeUsers/li')==table,drug+' incorrect workstation');check(value(things[table],'thingClass')=='Building_WorkTable',table+' wrong building class');check(vals(things[table],'researchPrerequisites/li')==['SW_CantinaIndustry'],table+' build research');check(gates[drug]=='SW_CantinaIndustry',drug+' recipe research')
 ranks=records['SW_SoulResonance'].find('stages');check([float(value(stage,'minSeverity','0')) for stage in ranks]==[0,2,3,4],'Soul resonance stage thresholds')
 check(value(records['SW_SoulResonance'],'maxSeverity')=='4','Soul resonance rank cap')
check('Rules.AbilityCount' in cs,'Cooldown list migration missing');check('ExposeCampaign();' in cs,'Campaign save/load integration missing');check('ArchiveReport(item);' in cs,'Report delivery archive integration missing');check('CampaignTick(home, now);' in cs,'Campaign is not ticked')
check('Где-то на западе художник набирает силы.' in cs,'Requested intelligence meme missing');check('Автор — Черчиль' in cs,'Credits missing')
# RC2 regression checks; obsolete recipe stats no longer enter a release.
for name,n in recipes.items():
 check(value(n,'workSpeedStat') in {'GeneralLaborSpeed','DrugCookingSpeed','DrugSynthesisSpeed'},name+' outdated work stat')
 check(value(n,'workSkill') in {'Crafting','Cooking'},name+' mismatched labor skill')
for role,module in [('Research','ResearchDroid'),('Repair','RepairDroid'),('Combat','CombatDroid'),('Walker','WalkerDroid')]:
 n=things['SW_Station'+role];check(value(n,'thingClass')=='SWGalactic.StationaryDroid','Wrong station class');check(value(n,'tickerType')=='Rare','Station ticker must be rare');check(value(n,'costList/SW_'+module)=='1','Station does not consume correct module');check(any(li.attrib.get('Class')=='CompProperties_Power' for li in n.findall('comps/li')),'Station needs real power');check('Electricity' in vals(n,'researchPrerequisites/li'),'Station missing electricity gate');check(value(n,'useHitPoints')=='true','Station not damageable')
# Mobile pawns have independent jobs, graphics, modules and persisted owner/order state.
for role,module in [('Research','ResearchDroid'),('Repair','RepairDroid'),('Combat','CombatDroid'),('Walker','WalkerDroid'),('Probe','ProbeDroid')]:
 n=things['SW_Mobile'+role];kind=records['SW_MobileKind'+role]
 check(value(n,'thingClass')=='SWGalactic.MobileDroid','Mobile droid must be a pawn '+role)
 check(value(n,'tickerType')=='Normal','Mobile droid must tick '+role)
 check(value(n,'race/thinkTreeMain')=='SW_MobileDroidThink','Independent job tree missing '+role)
 check(value(kind,'race')=='SW_Mobile'+role,'Wrong mobile kind '+role)
 check(value(kind,'lifeStages/li/bodyGraphicData/texPath')=='SWGAW/Droids/'+role,'Wrong directional graphics '+role)
 check('SW_'+module in products,'Module cannot be crafted '+role)
check('SW_MobileDroidThink' in records,'Missing mobile think tree')
check('swMobileDroids' in cs and 's.ConsumePending(role)' in cs and 'swDroidOwner' in cs,'Mobile save migration missing')
check('Powers.TargetError' in cs and 'Powers.SelfTarget' in cs,'Ability targeting validation missing')
# Generated read-only diagnostics must cover every custom def and every texture exactly once.
import csv
with (R/'Tools/DefRequirements.tsv').open(encoding='utf-8') as fp: manifest=list(csv.DictReader(fp,delimiter='\t'))
custom={(row['Type'],row['Name']) for row in manifest if row['Kind']=='custom'}
check(custom=={(n.tag,k) for k,n in records.items()},'Diagnostic manifest custom IDs out of sync')
actual_diag=(R/'Source/Diagnostics.cs').read_text(encoding='utf-8');declared=set(re.findall(r'new Requirement\(typeof\((\w+)\), "(SW_\w+)", "(?:Core|Biotech|Ideology)", true\)',actual_diag));check(declared==custom,'In-game diagnostic defs out of sync')
external_declared=set(re.findall(r'new Requirement\(typeof\((\w+)\), "(\w+)", "(Core|Biotech|Ideology)", false\)',actual_diag))
check(external_declared=={(row['Type'],row['Name'],row['Pack']) for row in manifest if row['Kind']=='engine'},'In-game diagnostic external IDs out of sync')
check(set(re.findall(r'"(SWGAW/[^"\n]+)"',actual_diag))|intro_paths=={p[:-4] for p in textures},'In-game diagnostic texture manifest out of sync')
check('Enumerable.Range(0, Rules.IntroFrameCount).Select(Rules.IntroFramePath)' in actual_diag,'Intro frames missing from diagnostic enumeration')
check('Rules.IntroFrameAt(elapsed)' in cs and 'Rules.IntroDuration' in cs,'Intro playback must use shared timing')
external_ids={(row['Type'],row['Name']) for row in manifest if row['Kind']=='engine'}
for n in things.values():
 for biome in n.findall('race/wildBiomes/*'):
  check(('BiomeDef',biome.tag) in external_ids,'Missing external biome '+biome.tag)
check('Rules.PlanDebit' in cs,'Resource planning not integrated');check('Rules.NormalizeCooldowns' in cs,'Saved cooldown sanitization absent');check('DeliverReports(home, now);' in cs,'Reports missing lifecycle');check('Rules.BallotOpen(vote, Now, lastCouncil)' in cs,'Ballot expiry not checked on action');check('Rules.MountValid' in cs,'Mount state reconciliation missing')
# 1.4 gameplay systems: serialized trials, combo rewards, and faction contracts.
check('public bool StartForceTrial(Progress s)' in cs and 'public bool ClaimForceTrial(Progress s)' in cs,'Force trial actions missing')
check('Scribe_Values.Look(ref trialType, "swForceTrialType"' in cs,'Force trial save migration missing')
check('AdvanceForceTrial(s, 250)' in cs and 'Rules.TrialCastMatches(s.trialType, a)' in cs,'Trial progress is not tied to real meditation/casts')
check('Rules.NextComboCount(s.forceCombo, now, s.lastForceCastTick)' in cs,'Combat combo not integrated')
check('Scribe_Deep.Look(ref activeContract, "swActiveContract")' in cs,'Active faction contract is not serialized')
check('ContractTick(home, now);' in cs and 'public bool CompleteContract(Map map)' in cs,'Faction contract lifecycle missing')
check('MedicineIndustrial' in cs and 'ComponentIndustrial' in cs and 'SW_ElectronicParts' in cs,'Contract requirements use missing resource IDs')
check('ColonyPage.Contracts' in cs and 'private void Contracts()' in cs,'Contract UI page missing')
check('Испытания' in cs and 'ForceTrialType.Serenity' in cs,'Force trial UI page missing')
# Every named hero has a personal, non-faction-random kit, obtainable in existing saves.
hero_pairs=re.findall(r'armor: "(SW_Hero\w+Armor)", headgear: "(SW_Hero\w+Headgear)"',cs)
check(len(hero_pairs)==9,'Nine custom hero kits missing')
check(len({a for pair in hero_pairs for a in pair})==18,'Hero gear must be individual')
for armor,head in hero_pairs:
 for item in (armor,head):
  check(item in things and item in products,'Hero gear or replacement recipe missing: '+item)
  check(vals(things[item],'apparel/tags/li')==['SW_HeroCostume'],'Hero gear in random faction armor pool: '+item)
 check('Shell' in vals(things[armor],'apparel/layers/li'),'Body outfit has wrong layer');check('Overhead' in vals(things[head],'apparel/layers/li'),'Head outfit has wrong layer')
check('h.Armor ??' in cs and 'h.Headgear ??' in cs,'Personal kit not equipped at recruitment')
# RC3 soul reward definitions and non-repeatable serialized reward state.
for prefix in ('Form','Ascendant'):
 for slot,layer in [('Mantle','Shell'),('Crown','Overhead')]:
  item='SW_Hollow'+prefix+slot
  check(item in things,'Missing pact appearance '+item)
  check(layer in vals(things[item],'apparel/layers/li'),'Wrong pact apparel layer '+item)
  check('SW_HeroCostume' in vals(things[item],'apparel/tags/li'),'Pact reward must not be random faction clothing')
  check(item in cs,'Pact appearance is not awarded '+item)
for flag in ('baseMantleAwarded','baseCrownAwarded','ascMantleAwarded','ascCrownAwarded'):
 check('ref '+flag in cs and '"sw'+flag[0].upper()+flag[1:]+'"' in cs,'Missing serialized reward flag '+flag)
check('Rules.CanClaimSoulLook' in cs and 'TryGiveStack(s.pawn.Map, s.pawn.Position, id, 1)' in cs,'Reward gating or distribution missing')
# RC4 aliases: exactly nine ordered entries, and all visible hero interactions use the nicknames.
hero_code=(R/'Source/Heroes.cs').read_text(encoding='utf-8')
aliases=re.findall(r'case (\d+): return Words.T\("([^"]+)", "([^"]+)"\);',hero_code)
check([int(i) for i,en,ru in aliases]==list(range(8)), 'Missing nickname mapping')
check(len({en for i,en,ru in aliases})==8 and len({ru for i,en,ru in aliases})==8, 'Duplicate aliases')
check('case 8: return "Черчиль";' in hero_code, 'Churchill nickname changed')
for call in ('Heroes.Nickname(i)', 'Heroes.Nickname(offer.hero)', 'Heroes.Nickname(0)', 'Heroes.Nickname(s.heroIndex)', 'new NameTriple(oldName.First, Heroes.Nickname(s.heroIndex), oldName.Last)'):
 check(call in cs, 'Missing nickname integration '+call)
check('public bool ApplyHeroNickname(Progress s)' in cs and 'G.ApplyHeroNickname(s)' in cs,'Manual rename missing')
print('Defs:',len(records),'; '.join(f'{k}={v}' for k,v in sorted(by.items())))
print(f'XML files: {len(xmls)}; textures: {len(textures)}; localizations: {len(translations)}; legacy defs preserved: {len(legacy)}')
print(f'{count} offline structural assertions; {len(errors)} errors')
for msg in errors:print('ERROR:',msg)
print('Offline checks do not execute the game engine, vanilla cross-reference resolution, or actual saved games.')
raise SystemExit(bool(errors))
