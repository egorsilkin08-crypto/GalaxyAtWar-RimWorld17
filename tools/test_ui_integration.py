#!/usr/bin/env python3
"""Static UI topology and new gameplay guardrails; actual RimWorld runtime is separate."""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

src = Path("Source")
read = lambda n: (src / (n + ".cs")).read_text(encoding="utf-8")
ui, dialog, dip, tabs = map(read, ["IntegratedFactionPages", "ColonyDialog", "Diplomacy", "ColonyTabs"])
for method in ("RenderMercenaries(G, view, map)", "RenderBounty(G, view, map)",
               "RenderCisSupply(G, view, map)", "RenderCisDeployment(view, s.pawn)"):
    assert dialog.count(method) == 1, method
assert dip.count("RenderDebt(g, p, m)") == 1
for entry in ("MainTabWindow_Factions", "MainTabWindow_Quests", "ColonyPage.Droids"):
    assert entry in tabs
for source, obsolete in [("HuttMercenaryMarket", "HuttMercenaryMarketWindow"),
                          ("HuttBountyBoard", "HuttBountyBoardWindow"),
                          ("HuttDebtOffice", "HuttDebtWindow"),
                          ("CisFactionSystems", "CisConsoleWindow")]:
    data = read(source)
    assert obsolete not in data and "Pawn.GetGizmos" not in data
assert "HuttMercenaryRoster.All" in ui
merc = read("CartelOrdinaryMercenaries")
for token in ('Scribe_Values.Look(ref __instance.nextOrdinaryMercenary', 'HireCooldown = 300000',
             'HuttCartelRules.CanHire', 'GalacticGame.Pay(map, "Silver", profile.Price)',
             'PawnGenerationRequest(kind, Faction.OfPlayer', 'pawn.skills.GetSkill(skill.Key).Level',
             'pawn.equipment.AddEquipment', 'pawn.Destroy(DestroyMode.Vanish)'):
    assert token in merc, token
assert merc.index("GenSpawn.Spawn(pawn") < merc.index('GalacticGame.Pay(map, "Silver", profile.Price)')
bounty = read("HuttBountyBoard")
for token in ('OutpostReward = 500', 'OutpostDuration = 720000',
              'Scribe_References.Look(ref __instance.huttBountyOutpost',
              'Scribe_Collections.Look(ref __instance.huttBountyCompletedOutposts',
              'game.huttBountyOutpostEngaged', 'defenders && game.huttBountyOutpostEngaged',
              'prisoner.guest.SetGuestStatus(cartel, GuestStatus.Prisoner)',
              'Find.WorldPawns.PassToWorld', 'game.huttBountyState = 3',
              'game.huttBountyState != 1', 'game.huttBountyCompletedOutposts.Contains'):
    assert token in bounty, token
droid = read("CisDroid")
for token in ('Hold, Move, Attack, Follow, Patrol', 'Scribe_References.Look(ref owner',
              'Scribe_Values.Look(ref patrolAnchor', 'CanFold', 'Hediff_MissingPart',
              'SetOrder(CisOrder.Follow', 'SetOrder(CisOrder.Patrol', 'TryFoldCis(this)'):
    assert token in droid, token
systems = read("CisFactionSystems")
assert "droid.InitializeOwner(colonist)" in systems and "TryGiveStack(droid.Map" in systems
defs = {e.findtext("defName"): e for f in Path(sys.argv[1]).rglob("*.xml") for e in ET.parse(f).getroot() if e.findtext("defName")}
roles = {"SW_CartelOrdinary" + r for r in ("Guard", "Scout", "Medic", "Engineer")}
for name in roles:
    assert defs[name].tag == "PawnKindDef" and defs[name].findtext("defaultFactionDef") == "SW_FactionSyndicate"
for group in defs["SW_FactionSyndicate"].findall("./pawnGroupMakers/li"):
    if group.findtext("kindDef") in {"Combat", "Settlement"}:
        assert roles <= {e.tag for e in group.findall("./options/*")}
print("Unified UI, four mercenaries, faction group integration, live transfer/outpost/robot order guards OK")
