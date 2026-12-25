#!/usr/bin/env python3
"""Static validation for Galaxy at War 1.8 XML overlays.

This deliberately checks only invariants that can be verified without launching RimWorld:
XML well-formedness, duplicate Def names, and PawnKindDef faction references.
It does not claim that game-side Def schemas or textures have been validated.
"""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

root = Path(sys.argv[1])
xml_files = sorted(root.rglob("*.xml"))
if not xml_files:
    raise SystemExit("ERROR: no XML files found")

defs = {}
errors = []
for path in xml_files:
    try:
        tree = ET.parse(path)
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

faction_names = {name for name in defs if name.startswith("SW_Faction")}
for path in xml_files:
    try:
        tree = ET.parse(path)
    except ET.ParseError:
        continue
    for pawn_kind in tree.getroot().iter("PawnKindDef"):
        name_node = pawn_kind.find("defName")
        faction_node = pawn_kind.find("defaultFactionDef")
        if faction_node is not None and faction_node.text:
            faction = faction_node.text.strip()
            if faction not in defs:
                errors.append(
                    f"{path}: PawnKindDef '{name_node.text if name_node is not None else '<unnamed>'}' "
                    f"references missing defaultFactionDef '{faction}'"
                )

if errors:
    print("\n".join(errors))
    raise SystemExit(1)

print(f"XML syntax OK: {len(xml_files)} files")
print(f"Unique defName values: {len(defs)}")
print("PawnKindDef defaultFactionDef references: OK")
