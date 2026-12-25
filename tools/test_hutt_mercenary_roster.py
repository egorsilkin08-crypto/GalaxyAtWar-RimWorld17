#!/usr/bin/env python3
"""Static acceptance checks for the ten named Hutt hunter roster."""
from pathlib import Path
import re

source = Path("Source/HuttMercenaryRoster.cs").read_text(encoding="utf-8")
entries = re.findall(
    r'new HuttMercenaryProfile\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*(\d+),\s*(true|false)\)',
    source,
)
assert len(entries) == 10, f"expected 10 hunters, found {len(entries)}"
ids = [entry[0] for entry in entries]
assert len(set(ids)) == 10, "hunter IDs must be unique"
for hunter_id, name, role, equipment, price, elite in entries:
    assert name and role and equipment, f"incomplete roster profile: {hunter_id}"
    assert int(price) > 0, f"non-positive hiring price: {hunter_id}"
print("Hutt hunter roster checks passed: 10 unique named profiles")
