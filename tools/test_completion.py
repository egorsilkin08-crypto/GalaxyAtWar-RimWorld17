#!/usr/bin/env python3
"""Static acceptance guardrails for the combined mechanics pass. No game simulation."""
from pathlib import Path
import hashlib, struct, sys
import xml.etree.ElementTree as ET
root = Path(sys.argv[1]); defs = {}
for f in root.rglob("*.xml"):
    for e in ET.parse(f).getroot():
        n=e.findtext("defName")
        if n:
            assert n not in defs, n
            defs[n]=e
def check_asset(path):
    p=root.parent/"Textures"/(path+".png"); data=p.read_bytes()
    assert data[:8]==b"\x89PNG\r\n\x1a\n",p
    w,h=struct.unpack(">II",data[16:24])
    assert w>=64 and h>=64 and data[25]==6,p
    return hashlib.sha256(data).hexdigest()
tank=defs["SW_CIS_SiegeVehicle"]
assert tank.findtext("thingClass")=="SWGalactic.CisSiegeVehicle"
assert tank.findtext("size")=="(2,2)" and tank.findtext("passability")=="Impassable"
assert tank.findtext("tickerType")=="Normal"
assert defs["SW_CIS_BoardSiege"].findtext("driverClass")=="SWGalactic.JobDriver_CisBoardSiege"
assert defs["SW_CIS_RecipeSiege"].findtext("researchPrerequisite")=="SW_CIS_ResearchSiege"
assert defs["SW_CIS_RecipeSiege"].findtext("./products/SW_CIS_SiegeModule")=="1"
assert defs["SW_CIS_RecipeSiege"].findtext("./recipeUsers/li")=="SW_CIS_AssemblyBay"
check_asset(tank.findtext("./graphicData/texPath"))
check_asset(defs["SW_CIS_SiegeModule"].findtext("./graphicData/texPath"))
for f,trader in [("SW_FactionCIS","SW_CIS_IndustrialCaravan"),("SW_FactionSyndicate","SW_CartelContrabandCaravan")]:
    d=defs[f]
    assert d.findtext("goodwillToMakeHostile") is None and d.findtext("goodwillToStopHostile") is None
    assert trader in [e.text for e in d.findall("./caravanTraderKinds/li")]
    assert trader in [e.text for e in d.findall("./baseTraderKinds/li")]
    assert defs[trader].tag=="TraderKindDef"
    for stock in defs[trader].findall("./stockGenerators/li/thingDef"):
        assert stock.text in defs or stock.text in {"Silver","Steel","ComponentIndustrial"}
jobs=[n for n,e in defs.items() if n.startswith("SW_CartelRecipe")]
assert len(jobs)==9, jobs
for n in jobs:
    e=defs[n]
    assert e.findtext("researchPrerequisite").startswith("SW_HuttCartel")
    assert e.findtext("./recipeUsers/li")=="SW_UnderworldWorkshop"
    for ing in e.findall("./ingredients/li/filter/thingDefs/li"):
        assert ing.text in defs or ing.text in {"Steel","Cloth","Silver","MedicineIndustrial","ComponentIndustrial","Neutroamine"}, (n,ing.text)
    for item in e.find("products"):
        assert item.tag in defs and int(item.text)>0
assert defs["SW_CartelGearMedkit"].attrib["ParentName"]=="MedicineBase"
assert defs["SW_CartelGearCache"].findtext("thingClass")=="Building_Storage"
assert defs["SW_CartelGearPulseMine"].findtext("thingClass")=="Building_TrapExplosive"
assert defs["SW_CartelFlashPulse"].findtext("./projectile/damageDef")=="Stun"
for n,e in defs.items():
    if n.startswith(("SW_CartelGear","SW_CartelEliteMask","SW_CartelFlashPulse")):
        check_asset(e.findtext("./graphicData/texPath"))
        worn=e.findtext("./apparel/wornGraphicPath")
        if worn:
            suffixes=[f"_{b}_{d}" for b in ("Male","Female","Thin","Hulk","Fat","Child") for d in ("north","south","east")] if n=="SW_CartelGearVest" else ["_"+d for d in ("north","south","east")]
            assert len({check_asset(worn+s) for s in suffixes})>=3,n
for role in ("Ram","Signal","Scope","Runner","Hook","Medic","Tech","Shade"):
    assert defs["SW_CartelEliteKind"+role].findtext("defaultFactionDef")=="SW_FactionSyndicate"
    assert defs["SW_CartelEliteMask"+role].tag=="ThingDef"
for role in ("Prowler","Oracle"):
    kind=defs["SW_CartelEliteKind"+role]; race=defs["SW_CartelEliteRace"+role]
    assert kind.findtext("race")=="SW_CartelEliteRace"+role
    assert kind.findtext("defaultFactionDef")=="SW_FactionSyndicate"
    assert race.findtext("thingClass")=="SWGalactic.CisDroid"
    assert race.findtext("./race/fleshType")=="Mechanoid"
    assert race.findtext("./race/foodType")=="None" and race.findtext("./race/needsRest")=="false"
    tex=kind.findtext("./lifeStages/li/bodyGraphicData/texPath")
    assert len({check_asset(tex+"_"+d) for d in ("north","south","east","west")})==4
assert defs["SW_CartelHunterFocus"].findtext("./stages/li/statOffsets/ShootingAccuracyPawn")=="0.08"
assert defs["SW_CartelEliteImpactRod"].findtext("./tools/li/capacities/li")=="Blunt"
check_asset(defs["SW_CartelEliteImpactRod"].findtext("./graphicData/texPath"))
src=Path("Source")
def inspect(name,tokens):
    s=(src/(name+".cs")).read_text(encoding="utf-8")
    for token in tokens: assert token in s,(name,token)
    return s
inspect("NativeFactionThresholds", ("nameof(Faction.TryAffectGoodwillWith)", "FactionRelation relation = f.RelationWith(player, true)",
    "FactionRelation reciprocal = player.RelationWith(f, true)", "goodwill <= -50", "FactionRelationKind.Hostile",
    "relation.kind = desired", "reciprocal.kind = desired", "Find.FactionManager.AllFactionsVisible.Where(Ours)"))
v=inspect("CisSiegeVehicle",("Building, IThingHolder","ThingOwner<Thing>","Scribe_Deep.Look(ref crew",
    "GenAdj.OccupiedRect(anchor, Rot4.North, new IntVec2(2, 2))","ClearFootprint(Map, next, this)",
    "GenSpawn.Spawn(this, next, map, Rot4.North)","crew.TryAdd(pawn, false)","crew.TryDrop",
    "pawn.DeSpawn(DestroyMode.Vanish)","Find.WorldPawns.PassToWorld","SkillDefOf.Shooting",
    "FriendlyInBlast(aim, BlastRadius + ScatterRadius)","GenExplosion.DoExplosion","Reload = 900",
    "Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch)","Rand.Chance(hitChance)","ScatterRadius"))
assert v.index("GenSpawn.Spawn(tank, cell")<v.index("GalacticGame.Pay(map, ModuleId, 1)")
assert v.index("nextShot = GalacticGame.Now + Reload")<v.index("GenExplosion.DoExplosion")
inspect("CartelBountyHunts",("swCartelHuntTarget","swCartelHuntRaiders","g.hanDebtRefusals >= 2","now - g.hanDebtSince >= 30 * Day",
    "g.cartelHuntDue = now + 2 * Day","g.nextCartelHunt = GalacticGame.Now + 65 * Day","g.hanDebtBalance <= 0",
    "cartel.HostileTo(Faction.OfPlayer)","IncidentDefOf.RaidEnemy.Worker.TryExecute","target.Downed",
    'GetNamedSilentFail("Kidnap")',"JobMaker.MakeJob(kidnap, target, exit)"))
inspect("HuttCartelRaids",("Math.Min(parms.points","Count(GalacticGame.HasResearch)","CartelBountyHunts.ReserveRaid",
    "points - (elite?.Power ?? 0)","CartelEliteMercenaries.AttachToRaid"))
elite=inspect("CartelEliteMercenaries",("swCartelEliteUsed","g.cartelEliteUsed.Add(p.Id)","GenSpawn.Spawn(pawn,cell,map)",
    'GalacticGame.Pay(map,"Silver",p.Price)',"band!=2","Rand.Chance(.22f)","baseRaider.GetLord().AddPawn(elite)","profile.Mechanical","profile.ExtraSkills.All","droid.InitializeOwner(owner)"))
assert elite.count("new CartelEliteProfile(")==10
inspect("CisDroid",("CartelProwler","CartelOracle","CoordinateHumans","pawn.health.AddHediff(focus)","!CartelHunter && PlayerControlled"))
inspect("CisFactionSystems",("!p.CartelHunter",))
inspect("ForceAlignmentDiplomacy",("swDisclosedRecruitAffiliations","RoutineCheckReady(offer)",'GalacticGame.Pay(map, "SW_CartelGearDocuments", 1)',
    "AffiliationDisclosed(game, offer)","faction == game.politicalAlignment"))
inspect("HuttBountyBoard",("DangerousReward = 500","DangerousDuration = 180000","kind == 3 && !Dangerous(pawn)",
    "game.huttBountyKind == 3","dangerousOnly"))
inspect("IntegratedFactionPages",("CisSiegeVehicle.Deploy(owner)","CartelBountyHunts.Status(g)","CartelEliteMercenaries.Hire(g, map, elite)","choice == 3"))
print("Completion checks: native 2x2 vehicle, crew/persistence/fire guards, 9 recipes, native trap/storage/trade, 10 original elite roles, dossiers and hostile hunts")
