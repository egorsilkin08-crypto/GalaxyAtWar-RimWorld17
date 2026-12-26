#!/usr/bin/env python3
"""Static validation for Galaxy at War 1.8 XML overlays.

Checks XML syntax, duplicate Def names, faction references, the CIS droid race
safeguard, and the complete Hutt Cartel research gate contract. This does not
replace RimWorld Def loading or in-game testing.
"""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

root = Path(sys.argv[1])
xml_files = sorted(root.rglob("*.xml"))
if not xml_files:
    print("No 1.8 XML overlays yet; validating stable baseline definitions only.")
    raise SystemExit(0)

defs = {}
errors = []
trees = []
for path in xml_files:
    try:
        tree = ET.parse(path)
        trees.append((path, tree))
    except ET.ParseError as exc:
        errors.append(f"{path}: malformed XML: {exc}")
        continue
    for node in tree.getroot().iter():
        if node.tag == "defName" and node.text:
            name = node.text.strip()
            if name in defs:
                errors.append(f"duplicate defName '{name}': {defs[name]} and {path}")
            else:
                defs[name] = path

for path, tree in trees:
    for pawn_kind in tree.getroot().iter("PawnKindDef"):
        name_node = pawn_kind.find("defName")
        kind_name = name_node.text.strip() if name_node is not None and name_node.text else "<unnamed>"
        faction_node = pawn_kind.find("defaultFactionDef")
        if faction_node is not None and faction_node.text:
            faction = faction_node.text.strip()
            if faction not in defs:
                errors.append(f"{path}: PawnKindDef '{kind_name}' references missing defaultFactionDef '{faction}'")
        race_node = pawn_kind.find("race")
        if kind_name.startswith("SW_CIS_") and race_node is not None and (race_node.text or "").strip() == "Human":
            errors.append(f"{path}: '{kind_name}' uses race=Human; add a dedicated droid race/ThingDef and renderer.")

hutt_projects = {name for name in defs if name.startswith("SW_HuttCartel")}
required_hutt_projects = {
    "SW_HuttCartelBlackMarket",
    "SW_HuttCartelWeapons",
    "SW_HuttCartelExplosives",
    "SW_HuttCartelDisguise",
    "SW_HuttCartelArmor",
    "SW_HuttCartelMedicine",
    "SW_HuttCartelInfrastructure",
}
if hutt_projects != required_hutt_projects:
    errors.append("Hutt Cartel research branch mismatch: expected exactly " + ", ".join(sorted(required_hutt_projects)))

for path, tree in trees:
    for project in tree.getroot().iter("ResearchProjectDef"):
        project_name = project.findtext("defName", default="").strip()
        if project_name.startswith("SW_HuttCartel"):
            for prerequisite in project.findall("./prerequisites/li"):
                ref = (prerequisite.text or "").strip()
                if ref.startswith("SW_") and ref not in defs:
                    errors.append(f"{path}: research '{project_name}' references missing project '{ref}'")

gate_source = Path(__file__).resolve().parent.parent / "Source" / "HuttCartelResearchGate.cs"
if not gate_source.is_file():
    errors.append("Missing Source/HuttCartelResearchGate.cs for the Hutt Cartel research gate.")
else:
    source_text = gate_source.read_text(encoding="utf-8")
    for required in ('"SW_HuttCartel"', '"SW_FactionSyndicate"', "CanUseBlackMarketResearch", "ResearchManager", "AddProgress"):
        if required not in source_text:
            errors.append(f"Hutt Cartel research gate is missing required logic: {required}")


# Contract checks for the independent Hutt Cartel systems. These are static
# integration guards; they do not replace runtime/save-load tests in RimWorld.
rules_source = Path(__file__).resolve().parent.parent / "Source" / "HuttCartelRules.cs"
if not rules_source.is_file():
    errors.append("Missing Source/HuttCartelRules.cs for centralized Cartel goodwill thresholds.")
else:
    rules_text = rules_source.read_text(encoding="utf-8")
    for required in (
        "goodwill <= -50",
        "goodwill >= 20",
        "goodwill >= -49",
        "CanLaunchCartelRaid",
        "CanUseBlackMarketResearch",
    ):
        if required not in rules_text:
            errors.append(f"Cartel threshold rules are missing: {required}")

raid_source = Path(__file__).resolve().parent.parent / "Source" / "HuttCartelRaids.cs"
if not raid_source.is_file():
    errors.append("Missing Source/HuttCartelRaids.cs for periodic hostile Cartel raids.")
else:
    raid_text = raid_source.read_text(encoding="utf-8")
    for required in (
        "CanLaunchCartelRaid",
        "nextHuttCartelRaid",
        "Scribe_Values.Look",
        "IncidentDefOf.RaidEnemy",
        "WealthTotal",
        "GenDate.TicksPerDay",
    ):
        if required not in raid_text:
            errors.append(f"Cartel raid implementation is missing: {required}")

han_source = Path(__file__).resolve().parent.parent / "Source" / "HuttCartelHanDebt.cs"
if not han_source.is_file():
    errors.append("Missing Source/HuttCartelHanDebt.cs for the Han Solo debt easter egg.")
else:
    han_text = han_source.read_text(encoding="utf-8")
    for required in (
        "hanDebtPenaltyApplied",
        "Scribe_Values.Look",
        "TryAffectGoodwillWith",
        "HanHeroSlot",
    ):
        if required not in han_text:
            errors.append(f"Han debt easter egg is missing: {required}")

visual_spec = Path(__file__).resolve().parent.parent / "docs" / "1.8-HUTT-CARTEL-VISUAL-ASSET-SPEC.md"
if not visual_spec.is_file():
    errors.append("Missing Hutt Cartel visual asset acceptance specification.")


market_source = Path(__file__).resolve().parent.parent / "Source" / "HuttMercenaryMarket.cs"
if not market_source.is_file():
    errors.append("Missing Source/HuttMercenaryMarket.cs for the Cartel hiring UI.")
else:
    market_text = market_source.read_text(encoding="utf-8")
    for required in (
        "HuttCartelRules.CanHire",
        "GalacticGame.Pay(map, \"Silver\", profile.Price)",
        "GalacticGame.Give(map, map.Center, \"Silver\", profile.Price)",
        "huttMercenariesRecruited",
        "SW_HuttMercenary_",
        "GenSpawn.Spawn",
    ):
        if required not in market_text:
            errors.append(f"Hutt mercenary market is missing: {required}")


ui_source = Path(__file__).resolve().parent.parent / "Source" / "IntegratedFactionPages.cs"
if not ui_source.is_file() or "HuttMercenaryRoster.All" not in ui_source.read_text(encoding="utf-8"):
    errors.append("Unified recruitment page must expose the complete hunter roster.")

# Visual authenticity gate: a named mercenary is not hireable until all four
# directional textures exist. This intentionally blocks generic pawn placeholders.
market_source = Path(__file__).resolve().parent.parent / "Source" / "HuttMercenaryMarket.cs"
if market_source.is_file():
    market_text = market_source.read_text(encoding="utf-8")
    if "HasFourDirectionArt(profile.Id)" not in market_text:
        errors.append("Hutt mercenary market must require four-direction original art before hiring.")
    if 'ContentFinder<Texture2D>.Get(texturePath, false)' not in market_text:
        errors.append("Hutt mercenary market is missing texture existence validation.")

if errors:
    print("\n".join(errors))
    raise SystemExit(1)

print(f"XML syntax OK: {len(xml_files)} files")
print(f"Unique defName values: {len(defs)}")
print(f"Hutt Cartel research projects: {len(hutt_projects)}")
print("PawnKindDef faction references and Hutt research gate contract: OK")
