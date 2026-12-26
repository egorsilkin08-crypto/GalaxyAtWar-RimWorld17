#!/usr/bin/env python3
"""Static checks for the CIS faction, real mechanical race definitions and packaged original art."""
from pathlib import Path
import sys, hashlib, struct
import xml.etree.ElementTree as ET
root = Path(sys.argv[1])
defs = {}
for file in root.rglob("*.xml"):
    for e in ET.parse(file).getroot():
        name = e.findtext("defName")
        if name:
            assert name not in defs, f"duplicate {name}"
            defs[name] = e

profiles = ("Line","Heavy","Bulwark","Command")
art = root.parent / "Textures"
def check_png(path):
    data = path.read_bytes()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", path
    w, h = struct.unpack(">II", data[16:24])
    assert w >= 64 and h >= 64 and data[25] == 6, path
    return hashlib.sha256(data).hexdigest()

hashes = set()
for role in profiles:
    k = defs["SW_CIS_Kind" + role]
    assert k.tag == "PawnKindDef" and k.findtext("defaultFactionDef") == "SW_FactionCIS"
    race_id = k.findtext("race")
    assert race_id == "SW_CIS_Race" + role and race_id in defs
    race = defs[race_id]
    assert race.tag == "ThingDef" and race.findtext("thingClass") == "SWGalactic.CisDroid"
    assert race.findtext("./race/fleshType") == "Mechanoid"
    assert race.findtext("./race/foodType") == "None"
    assert race.findtext("./race/needsRest") == "false"
    assert race.findtext("./race/thinkTreeMain") == "SW_CIS_Think"
    assert k.findtext("./lifeStages/li/bodyGraphicData/graphicClass") == "Graphic_Multi"
    base = k.findtext("./lifeStages/li/bodyGraphicData/texPath")
    for direction in ("north", "east", "south", "west"):
        p = art / (base + "_" + direction + ".png")
        digest = check_png(p)
        assert digest not in hashes, f"duplicate directional sprite {p}"
        hashes.add(digest)
    module = defs["SW_CIS_Module"+role]
    check_png(art/(module.findtext("./graphicData/texPath")+".png"))
    recipe=defs["SW_CIS_Recipe"+role]
    assert recipe.findtext("researchPrerequisite")=="SW_CIS_Research"+role
    assert recipe.findtext("./products/SW_CIS_Module"+role)=="1"
    assert recipe.findtext("./recipeUsers/li")=="SW_CIS_AssemblyBay"
    for item in recipe.findall("./ingredients/li/filter/thingDefs/li"):
        assert item.text in defs or item.text in {"ComponentIndustrial","Plasteel"}, item.text

f = defs["SW_FactionCIS"]
assert f.tag == "FactionDef" and f.findtext("startingCountAtWorldCreation") == "1"
combat = next(e for e in f.findall("./pawnGroupMakers/li") if e.findtext("kindDef")=="Combat")
assert {e.tag for e in combat.findall("./options/*")} == {"SW_CIS_Kind"+r for r in profiles}
check_png(art/(f.findtext("factionIconPath")+".png"))
factory=defs["SW_CIS_AssemblyBay"]
assert factory.findtext("thingClass")=="Building_WorkTable"
check_png(art/(factory.findtext("./graphicData/texPath")+".png"))
assert factory.findtext("./researchPrerequisites/li") == "SW_CIS_ResearchFoundation"
projects=[e for n,e in defs.items() if n.startswith("SW_CIS_Research")]
assert len(projects)==8 and all(e.tag=="ResearchProjectDef" for e in projects)
for e in projects:
    for pre in e.findall("./prerequisites/li"): assert pre.text in defs, pre.text
s = Path("Source/CisFactionSystems.cs").read_text()
d = Path("Source/CisDroid.cs").read_text()
for token in ("goodwill >= 20","goodwill >= -49","goodwill <= -50","Scribe_Values.Look(ref __instance.nextCisRaid",
              "faction.HostileTo(Faction.OfPlayer)","IncidentDefOf.RaidEnemy.Worker.TryExecute",
              "Scribe_Values.Look(ref __instance.cisSupplyRewardPending","GalacticGame.Pay(map, profile.Module, 1)",
              "GenSpawn.Spawn(droid, cell, map","cisSupplyRewardPending = false;","Math.Min(parms.points",
              "SW_CIS_ResearchLogistics","ModContent.Own(f.def)"):
    assert token in s, f"missing integration: {token}"
for token in ("Scribe_References.Look(ref attackTarget","Scribe_Values.Look(ref shieldCharge","shieldCharge -= absorbed",
              "damage.SetAmount","Chassis != CisChassis.Command","p.Faction == Faction","VisibleEnemy(enemy)",
              "p.HostileTo(this)","d.Faction?.HostileTo(Faction.OfPlayer)","GalacticGame.Consume(Map",
              "injury.Heal(8f)","GenDraw.DrawRadiusRing","Retiring"):
    assert token in d, f"missing pawn behavior: {token}"
print(f"CIS validation passed: 4 distinct mechanical chassis, {len(hashes)} independent directions, 4 modules, 8 research projects, faction and factory")
