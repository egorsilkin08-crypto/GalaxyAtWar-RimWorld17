#!/usr/bin/env python3
"""Static safety checks for Hutt market hiring integration."""
from pathlib import Path

source = Path("Source/HuttMercenaryMarket.cs").read_text(encoding="utf-8")
required = [
    'HuttCartelRules.CanHire(goodwill)',
    'SW_HuttMercenary_',
    'GalacticGame.Pay(map, "Silver", profile.Price)',
    'GalacticGame.Give(map, map.Center, "Silver", profile.Price)',
    'huttMercenariesRecruited.Add(profile.Id)',
    'Scribe_Collections.Look',
    'forceGenerateNewPawn: true',
    'GenSpawn.Spawn(pawn, cell, map)',
    'HasFourDirectionArt(profile.Id)',
    'ContentFinder<Texture2D>.Get(texturePath, false)',
    'North',
    'East',
    'South',
    'West',
]
for token in required:
    assert token in source, f"missing market safety behavior: {token}"
assert 'profile.Id' in source and 'Contains(id)' in source, "unique recruit persistence/duplicate guard missing"
ui = Path("Source/IntegratedFactionPages.cs").read_text(encoding="utf-8")
assert "HuttMercenaryMarket.Hire(map, profile)" in ui and "HuttMercenaryRoster.All" in ui
assert "HuttMercenaryMarketWindow" not in source and "Pawn.GetGizmos" not in source
print("Hutt market integration checks passed")
