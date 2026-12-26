#!/usr/bin/env python3
"""Static integration/definition checks. RimWorld execution remains a separate acceptance gate."""
from pathlib import Path
import struct
import sys
import xml.etree.ElementTree as ET

root = Path(sys.argv[1])
defs = {}
for p in root.rglob("*.xml"):
    for element in ET.parse(p).getroot():
        name = element.findtext("defName")
        if name:
            defs[name] = element
underworld = {k: v for k, v in defs.items() if k.startswith("SW_Underworld")}
assert len(underworld) == 12, f"expected four things and eight recipes: {list(underworld)}"
things = {k: v for k, v in underworld.items() if v.tag == "ThingDef"}
recipes = {k: v for k, v in underworld.items() if v.tag == "RecipeDef"}
assert len(things) == 4 and len(recipes) == 8
vanilla = {
    "Steel", "Plasteel", "Silver", "ComponentIndustrial", "Chemfuel",
    "Cloth", "MedicineHerbal", "Neutroamine", "MedicineIndustrial",
    "Weapon_GrenadeFrag", "Gun_SmokeLauncher", "TableMachining", "FabricationBench"
}
projects = set()
for key, recipe in recipes.items():
    project = recipe.findtext("researchPrerequisite")
    assert project in defs and defs[project].tag == "ResearchProjectDef", key
    projects.add(project)
    for item in recipe.findall("./ingredients/li/filter/thingDefs/li") + recipe.findall("./fixedIngredientFilter/thingDefs/li"):
        assert item.text in defs or item.text in vanilla, (key, item.text)
    for product in recipe.findall("./products/*"):
        assert product.tag in defs or product.tag in vanilla, (key, product.tag)
        assert int(product.text) > 0
    for user in recipe.findall("./recipeUsers/li"):
        assert user.text in defs or user.text in vanilla, (key, user.text)
    assert "SW_UnderworldWorkshop" in [i.text for i in recipe.findall("./recipeUsers/li")]
assert projects == {"SW_HuttCartelBlackMarket", "SW_HuttCartelWeapons", "SW_HuttCartelExplosives",
                    "SW_HuttCartelDisguise", "SW_HuttCartelArmor", "SW_HuttCartelMedicine"}
assert things["SW_UnderworldWorkshop"].findtext("./researchPrerequisites/li") == "SW_HuttCartelInfrastructure"
for key, thing in things.items():
    path = root.parent / "Textures" / (thing.findtext("./graphicData/texPath") + ".png")
    data = path.read_bytes()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", path
    width, height = struct.unpack(">II", data[16:24])
    assert width >= 64 and height >= 64 and data[25] == 6, f"expected RGBA sprite: {path}"
    for projectile in thing.findall("./verbs/li/defaultProjectile"):
        assert projectile.text in defs

src = Path("Source")
alignment = (src / "ForceAlignmentDiplomacy.cs").read_text()
assert 'SW_FactionAlliance" ? 20 : faction == "SW_FactionDominion" ? -30' in alignment
assert 'SW_FactionAlliance" ? -30 : faction == "SW_FactionDominion" ? 20' in alignment
assert 'faction == "SW_FactionCIS" ? -15 : 0' in alignment
assert 'faction == "SW_FactionCIS" ? 15 : 0' in alignment
assert 'alignmentAppliedFactions.Contains(id)' in alignment and 'Scribe_Collections.Look' in alignment
assert '"SetPath"' in alignment and 'politicalAlignment != PathSide.None' in alignment
assert 'faction == PathSide.None || faction == game.politicalAlignment' in alignment
assert 'ForceAlignmentDiplomacy.RecruitBlockReason(G, offer)' in (src / "ColonyDialog.cs").read_text()

debt = (src / "HuttDebtOffice.cs").read_text()
for t in ('FullDebt = 900', 'DiscountDebt = 600', 'MaxRefusals = 3',
          'hanDebtRefusals >= MaxRefusals', 'game.hanDebtBalance = 0;',
          'Scribe_Values.Look(ref __instance.hanDebtOpened', 'PilotAtHome(game)',
          'HuttCartelHanDebt.ApplyInitialPenalty', 'GalacticGame.Pay(map, "SW_UnderworldCipher", 1)',
          'GalacticGame.Pay(map, "Silver", game.hanDebtBalance)'):
    assert t in debt, t
bounty = (src / "HuttBountyBoard.cs").read_text()
for t in ('CaptureReward = 450', 'CaptureDuration = 180000',
          'Captured(game.huttBountyTarget)', 'huttBountyCompletedIds.Contains',
          'Scribe_Collections.Look(ref __instance.huttBountyCompletedIds',
          'game.huttBountyKind == 0', 'huttBountyReputation = Math.Min(100'):
    assert t in bounty, t
print("Expansion checks: 8 recipes, 4 original assets, contract/debt/alignment integration OK")
