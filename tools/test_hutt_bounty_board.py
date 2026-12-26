#!/usr/bin/env python3
"""Static integration guardrails for the first Cartel bounty contract.
These checks do not simulate Pawn.Kill or RimWorld save/load.
"""
from pathlib import Path
s = Path("Source/HuttBountyBoard.cs").read_text(encoding="utf-8")
m = Path("Source/HuttMercenaryMarket.cs").read_text(encoding="utf-8")
for token in (
    "Reward = 350", "Duration = 120000", "Cooldown = 300000",
    'Scribe_References.Look(ref __instance.huttBountyTarget',
    'Scribe_Values.Look(ref __instance.huttBountyState',
    'Scribe_Values.Look(ref __instance.huttBountyDeadline',
    'Scribe_Values.Look(ref __instance.huttBountyNextOffer',
    'pawn.Faction != Faction.OfPlayer', '!pawn.IsPrisonerOfColony',
    'pawn.Faction.HostileTo(Faction.OfPlayer)', 'pawn.Map.IsPlayerHome',
    'pawn.Faction.def?.defName != "SW_FactionSyndicate"',
    'game.huttBountyTarget == __instance', '!__instance.Dead',
    'game.huttBountyState = 2;', 'game.huttBountyTarget = null;',
    'GalacticGame.Now < game.huttBountyNextOffer', 'game.huttBountyNextOffer = GalacticGame.Now + Cooldown',
    'huttBountyState != 2', 'ThingPlaceMode.Direct',
    'HuttBountyBoard.Clear(this);',
    'HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill)',
):
    assert token in s, f"Missing bounty contract safeguard: {token}"
claim = s.split("internal bool TryDeliverHuttBounty", 1)[1].split("[StaticConstructorOnStartup]", 1)[0]
assert claim.index("GenPlace.TryPlaceThing") < claim.index("HuttBountyBoard.Clear(this)")
clear = s.split("internal static void Clear", 1)[1].split("internal static void Refresh", 1)[0]
assert "huttBountyNextOffer =" not in clear, "Cooldown must survive claim/failure"
ui = Path("Source/IntegratedFactionPages.cs").read_text(encoding="utf-8")
assert "HuttBountyBoardWindow" not in m and "HuttBountyBoardWindow" not in s
assert "HuttBountyBoard.Accept(map, t, choice)" in ui and "g.TryDeliverHuttBounty(map)" in ui
assert claim.index("TransferCaptive") < claim.index("GenPlace.TryPlaceThing")
print("Bounty board static integration checks passed")
