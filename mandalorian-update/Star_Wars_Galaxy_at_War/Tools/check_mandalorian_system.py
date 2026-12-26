"""Offline invariants for Mandalorian raids and research gating; not a game runtime test."""
from pathlib import Path
import xml.etree.ElementTree as ET
R=Path(__file__).resolve().parent.parent
checks=[]
def ck(ok,msg): checks.append((ok,msg))
campaign=(R/'Source/Campaign.cs').read_text(encoding='utf-8')
ck('MandalorianRaidTick(home, now);' in campaign,'campaign tick invokes Mandalorian raids')
ck('PlayerGoodwill > -50' in campaign,'Mandalorian/Empire hostility threshold is -50')
ck('nextMandalorianRaid' in campaign and 'swNextMandalorianRaid' in campaign,'Mandalorian raid timer persists')
ck('FreeColonistsCount < 3' in campaign,'minimum colony population safeguard')
ck('Rand.RangeInclusive(35, 50)' in campaign,'long successful-raid cooldown')
raid=campaign.split('private void MandalorianRaidTick',1)[1].split('public Faction ContractFaction',1)[0]
ck('int hostilityDelta = -75 - oldGoodwill;' in raid,'Mandalorian reprisal escalates to actual hostile goodwill')
ck('clans.CanChangeGoodwillFor(Faction.OfPlayer, hostilityDelta)' in raid,'goodwill change is validated before reprisal')
ck('if (!launched && hostilityDelta < 0)' in raid,'failed reprisal restores prior goodwill')
source=(R/'Source/MandalorianResearchGate.cs').read_text(encoding='utf-8')
ck('ResearchManager' in source and 'AddProgress' in source,'central research progress interception')
ck('PlayerGoodwill >= 20' in source,'research resumes at +20 goodwill')
ck('return clans != null && clans.PlayerGoodwill >= 20;' in source,'research remains frozen if faction is missing or goodwill is low')
research=ET.parse(R/'Defs/StarWarsResearch.xml').getroot()
projects={x.findtext('defName'):x for x in research.findall('ResearchProjectDef')}
ids=['SW_MandalorianTraditions','SW_MandalorianForge','SW_MandalorianBeskar','SW_MandalorianArms','SW_MandalorianOrdnance','SW_MandalorianArmory']
for i in ids: ck(i in projects,'research project '+i)
for i in ids:
 if i in projects: ck(projects[i].findtext('tab')=='SW_GalacticResearch','Mandalorian project stays in Galactic research tab '+i)
forge=ET.parse(R/'Defs/GalacticRelease.xml').getroot()
bench=[x for x in forge.findall('ThingDef') if x.findtext('defName')=='SW_MandalorianForgeBench']
ck(len(bench)==1,'one unique Mandalorian forge bench Def')
if bench: ck('SW_MandalorianForge' in [x.text for x in bench[0].findall('researchPrerequisites/li')],'forge building requires forge research')
# All ten clan armor/helmet colorways and the bespoke Beskar cuirass are craftable at the Mandalorian forge.
recipes=ET.parse(R/'Defs/StarWarsRecipes.xml').getroot()
recipe_ids={x.findtext('defName'):x for x in recipes.findall('RecipeDef')}
loc=ET.parse(R/'Languages/Russian/DefInjected/RecipeDef/Mandalorians.xml').getroot()
loc_tags={x.tag for x in loc}
for color in ['Red','Blue','Green','Yellow','White','Purple','Copper','Sand','Burgundy','Graphite']:
 for kind in ['Armor','Helmet']:
  rid=f'SW_MakeMandalorian{kind}Clan{color}'
  ck(rid in recipe_ids,f'craft recipe exists: {rid}')
  if rid in recipe_ids:
   r=recipe_ids[rid]
   ck(r.findtext('researchPrerequisite')=='SW_MandalorianArmory',f'{rid} gated by clan armory research')
   ck('SW_MandalorianForgeBench' in [x.text for x in r.findall('recipeUsers/li')],f'{rid} uses Mandalorian forge')
  ck(f'{rid}.label' in loc_tags,f'{rid} has Russian label')
ck('SW_MakeMandalorianBeskarArmor' in recipe_ids,'Beskar armor has dedicated craft recipe')
if 'SW_MakeMandalorianBeskarArmor' in recipe_ids:
 ck(recipe_ids['SW_MakeMandalorianBeskarArmor'].findtext('researchPrerequisite')=='SW_MandalorianBeskar','Beskar armor recipe requires Beskar research')
 ck('SW_MandalorianForgeBench' in [x.text for x in recipe_ids['SW_MakeMandalorianBeskarArmor'].findall('recipeUsers/li')],'Beskar armor uses Mandalorian forge')

# Dedicated Din Djarin recruitment is deliberately separate from the persisted Force-hero index.
state=(R/'Source/State.cs').read_text(encoding='utf-8')
ui=(R/'Source/ColonyDialog.cs').read_text(encoding='utf-8')
heroes=(R/'Source/Heroes.cs').read_text(encoding='utf-8')
ck('dinDjarinRecruited' in state and 'swDinDjarinRecruited' in state,'Din Djarin one-time recruitment flag is save-persistent')
ck('public bool RecruitDinDjarin(Map map)' in state,'dedicated Din Djarin recruitment entry point exists')
din=state.split('public bool RecruitDinDjarin(Map map)',1)[1].split('// Targeted temporary support',1)[0]
for token,desc in [
 ('SW_MandalorianTraditions','Din recruitment requires Mandalorian traditions research'),
 ('clans.PlayerGoodwill < 0','Din recruitment requires neutral Mandalorian relations'),
 ('SW_DinDjarin','uses dedicated Mandalorian pawn kind'),
 ('SW_MandalorianBeskarArmor','issues Beskar armor'),
 ('SW_MandalorianHelmet_DinDjarin','issues Din Djarin helmet'),
 ('SW_WESTAR34','issues WESTAR-34'),
 ('dinDjarinRecruited = true','locks repeat recruitment after successful arrival'),
 ('Give(map, cell, "Silver", price)','refunds payment if shuttle arrival fails')]:
 ck(token in din,desc)
ck('() => G.RecruitDinDjarin(map)' in ui,'recruitment UI invokes the dedicated action')
ck('new Hero(' not in heroes.split('public static readonly Hero[] All',1)[1].split('};',1)[0].split('Дин Джарин'),'Din does not shift legacy Force-hero indices')

# Every color participates in every normal group and always has its matching body and helmet.
faction_defs=ET.parse(R/'Defs/GalacticMandalorians.xml').getroot()
kinds={x.findtext('defName'):x for x in faction_defs.findall('PawnKindDef')}
armor_defs={x.findtext('defName'):x for x in ET.parse(R/'Defs/GalacticMandalorianArmor.xml').getroot()}
clan_ids=set()
for color in ['Red','Blue','Green','Yellow','White','Purple','Copper','Sand','Burgundy','Graphite']:
 cid='SW_MandalorianWarrior_'+color; clan_ids.add(cid)
 k=kinds[cid]; aid='SW_MandalorianArmor_Clan'+color; hid='SW_MandalorianHelmet_Clan'+color
 ck(set(i.text for i in k.findall('apparelRequired/li'))=={aid,hid},'Matching required equipment '+cid)
 ck(float(k.findtext('apparelMoney').split('~')[0])>=sum(float(armor_defs[i].findtext('statBases/MarketValue')) for i in (aid,hid)), 'Clan kit budget '+cid)
 for n in (aid,hid):ck(aid in [i.text for i in armor_defs[n].findall('apparel/tags/li')],'Matching selection tag '+n)
 ck(k.findtext('weaponTags/li')=='SW_MandalorianArms','Clan weapon tag '+cid)
faction=faction_defs.find('FactionDef')
ck(all(float(x.text.split(',')[1].rstrip(')'))==0 for x in faction.findall('raidCommonalityFromPointsCurve/points/li')), 'Vanilla random raids disabled; scheduled reprisals use explicit faction')
for group in faction.findall('pawnGroupMakers/li'):
 group_kind=group.findtext('kindDef')
 opts=group.find('guards' if group_kind=='Trader' else 'options')
 ck({x.tag for x in opts}==clan_ids,'All ten clans, no random Din: '+group_kind)
ck('SW_Beskar' in [x.text for x in recipe_ids['SW_MakeMandalorianBeskarArmor'].findall('ingredients/li/filter/thingDefs/li')],'Beskar armor consumes Beskar')
ck('SW_WarEngineering' in [x.text for x in projects['SW_MandalorianBeskar'].findall('prerequisites/li')],'Beskar smelting reachable')
ck('DinAlreadyJoined' in state and 'DinAlreadyJoined' in ui,'Legacy recruit migration and UI share a gate')
combat=(R/'Source/MandalorianCombat.cs').read_text(encoding='utf-8')
for key in ('swNextMandalorianBoost','swNextMandalorianPulse'):ck(key in state,'Separate persisted cooldown '+key)
ck('owner.Notify_Teleported()' in combat and 'cell.Standable(map)' in combat and 'cell.GetFirstPawn(map) == null' in combat,'Checked ground movement')
ck('foe.HostileTo(owner)' in combat and 'StunFor(Rules.MandalorianPulseStun, owner)' in combat,'Hostile-only pulse')
ck('if (!Ready(g, owner, s, boost) || owner.Map != map) return;' in combat,'Revalidate stale targeting session')
ck('home.mapPawns.AllPawnsSpawned.Any(p => !p.Dead && !p.Downed && p.HostileTo(Faction.OfPlayer))' in raid,'Scheduled reprisals avoid an active attack')
for ok,msg in checks:
 if not ok: print('FAIL:',msg)
print(f'Mandalorian static checks: {sum(ok for ok,_ in checks)}/{len(checks)} passed')
raise SystemExit(any(not ok for ok,_ in checks))
