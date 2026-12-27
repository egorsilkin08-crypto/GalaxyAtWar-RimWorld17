using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        private int nextWorldCapture, worldCaptures, nextHunterOffer, hunterOfferIndex;
        private string lastWorldCapture;
        private bool fennecHired;

        private void ExposeWorldCampaigns()
        {
            Scribe_Values.Look(ref nextWorldCapture, "swNextWorldCapture");
            Scribe_Values.Look(ref worldCaptures, "swWorldCaptures");
            Scribe_Values.Look(ref lastWorldCapture, "swLastWorldCapture");
            Scribe_Values.Look(ref fennecHired, "swFennecHired");
            Scribe_Values.Look(ref nextHunterOffer, "swNextHunterOffer");
            Scribe_Values.Look(ref hunterOfferIndex, "swHunterOfferIndex");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                nextWorldCapture = Math.Max(0, nextWorldCapture);
                worldCaptures = Math.Max(0, worldCaptures);
                nextHunterOffer = Math.Max(0, nextHunterOffer);
                hunterOfferIndex = PoliticsRules.Clamp(hunterOfferIndex, 0, 2);
            }
        }

        private string WorldControlSummary(Faction[] factions)
        {
            var settlements = Find.WorldObjects?.Settlements;
            if (settlements == null) return "";
            string counts = string.Join(" · ", Enumerable.Range(0, 4)
                .Select(i => PoliticsRules.Names[i] + ": " + (factions[i] == null ? 0 : settlements.Count(s => s.Faction == factions[i]))));
            return "\nПоселения на глобальной карте: " + counts
                + "\nСмен владельца в кампаниях: " + worldCaptures
                + (string.IsNullOrEmpty(lastWorldCapture) ? "" : "\nПоследняя: " + lastWorldCapture);
        }

        // Only regular, inactive NPC settlements can change hands. Fail closed
        // when quest protections cannot be inspected on a different game version.
        private static bool UnprotectedSettlement(Settlement settlement)
        {
            if (settlement == null || settlement.Destroyed || settlement.HasMap
                || settlement.def?.defName != "Settlement" || settlement.Faction == null
                || settlement.Faction.IsPlayer || !ModContent.OurFaction(settlement.Faction)) return false;
            var tagsField = AccessTools.Field(settlement.GetType(), "questTags");
            var tagsProperty = AccessTools.Property(settlement.GetType(), "QuestTags");
            if (tagsField == null && tagsProperty == null) return false;
            object tags = tagsField != null ? tagsField.GetValue(settlement) : tagsProperty.GetValue(settlement);
            if (tags is IEnumerable list && list.Cast<object>().Any()) return false;
            // Protect quest parts referencing a settlement or its tile even if an
            // optional quest or another mod omitted quest tags.
            foreach (var quest in Find.QuestManager.QuestsListForReading)
            {
                if (quest.State != QuestState.Ongoing && quest.State != QuestState.NotYetAccepted) continue;
                foreach (var part in quest.PartsListForReading)
                    for (var t = part.GetType(); t != null; t = t.BaseType)
                        foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            object value = field.GetValue(part);
                            if (ReferenceEquals(value, settlement)) return false;
                            if (value is PlanetTile tile && tile == settlement.Tile) return false;
                            if (value is IEnumerable<WorldObject> objects && objects.Any(o => o == settlement)) return false;
                            if (value is IEnumerable<PlanetTile> tiles && tiles.Contains(settlement.Tile)) return false;
                        }
            }
            return true;
        }

        private string CampaignCapture(Faction winner, Faction loser, int now)
        {
            if (nextWorldCapture <= 0) nextWorldCapture = now + 30 * Rules.TicksPerDay;
            if (winner == null || loser == null || winner == loser || winner.IsPlayer || loser.IsPlayer
                || winner.defeated || loser.defeated || !ModContent.OurFaction(winner) || !ModContent.OurFaction(loser)
                || winner.RelationKindWith(loser) == FactionRelationKind.Ally || now < nextWorldCapture) return "";
            // No changes while a player's caravan is in the world: protects both
            // current and destination tiles without redirecting native pathfinders.
            nextWorldCapture = now + 15 * Rules.TicksPerDay; // failed safety gates retry at a later political event
            try
            {
                var settlements = Find.WorldObjects.Settlements;
                int owned = settlements.Count(s => s.Faction == loser && !s.Destroyed);
                bool winnerPresent = settlements.Any(s => s.Faction == winner && !s.Destroyed);
                bool playerTravel = Find.WorldObjects.Caravans.Any(c => c.Faction == Faction.OfPlayer);
                if (!PoliticsRules.CaptureAllowed(owned, winnerPresent, playerTravel)) return "";
                var candidates = settlements.Where(s => s.Faction == loser && UnprotectedSettlement(s)).ToList();
                if (candidates.Count == 0) return "";
                var target = candidates[Rand.Range(0, candidates.Count)];
                // Reassign the existing world object; no deletion, new map, raid,
                // extra settlement or edit of the player's faction relations.
                if (target.Faction != loser || !UnprotectedSettlement(target)) return "";
                target.SetFaction(winner);
                if (target.Faction != winner) return "";
                nextWorldCapture = now + 45 * Rules.TicksPerDay;
                worldCaptures = Math.Min(int.MaxValue - 1, worldCaptures) + 1;
                lastWorldCapture = target.Label + " — " + loser.Name + " → " + winner.Name;
                return "\nНа глобальной карте сменился владелец поселения: " + lastWorldCapture + ".";
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] World campaign transfer skipped: " + e);
                return "";
            }
        }

        private bool FennecAvailable()
        {
            if (fennecHired) return false;
            return !PawnsFinder.AllMapsWorldAndTemporary_Alive.Any(p => (p.Faction == Faction.OfPlayer || p.IsPrisonerOfColony) && p.kindDef?.defName == "SW_HunterMoth");
        }

        private int ChooseHunterOffer(int now)
        {
            int kind = PoliticsRules.NextHunterOffer(hunterOfferIndex, FennecAvailable(), out hunterOfferIndex);
            nextHunterOffer = now + 45 * Rules.TicksPerDay;
            return kind;
        }

        private string ContractRecruitBlock(int kind)
        {
            if (kind == PoliticsRules.FennecContract && !FennecAvailable()) return "Феннек уже состоит или ранее состояла в колонии.";
            string id = kind == PoliticsRules.FennecContract ? "SW_HunterMoth" : "SW_HunterTracker";
            if (!ModContent.Own(DefDatabase<PawnKindDef>.GetNamedSilentFail(id))
                || !ModContent.Own(DefDatabase<ThingDef>.GetNamedSilentFail(kind == PoliticsRules.FennecContract ? "SW_HunterMothWeapon" : "SW_HunterTrackerWeapon"))
                || !ModContent.Own(DefDatabase<ThingDef>.GetNamedSilentFail("SW_ShipSmugglerIncoming")))
                return "Не найдены данные охотника и транспортного шаттла.";
            return null;
        }

        // Same native shuttle delivery as the existing recruits. Debit only after
        // pawn generation and a valid landing spot, refund if delivery never takes ownership.
        private bool HirePoliticalHunter(Map map, int kind, PoliticsRules.Spec spec)
        {
            if (ContractRecruitBlock(kind) != null || !LandingSpot(map, "SW_ShipSmugglerIncoming", out IntVec3 cell)) return false;
            string id = kind == PoliticsRules.FennecContract ? "SW_HunterMoth" : "SW_HunterTracker";
            var def = DefDatabase<PawnKindDef>.GetNamedSilentFail(id);
            var ship = DefDatabase<ThingDef>.GetNamedSilentFail("SW_ShipSmugglerIncoming");
            Pawn pawn = null;
            bool paid = false;
            try
            {
                pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(def, Faction.OfPlayer, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, mustBeCapableOfViolence: true, developmentalStages: DevelopmentalStage.Adult,
                    validatorPreGear: p => p.skills?.GetSkill(SkillDefOf.Shooting)?.TotallyDisabled == false));
                if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.Faction != Faction.OfPlayer || pawn.kindDef != def)
                    throw new InvalidOperationException("Invalid hunter recruitment.");
                if (kind == PoliticsRules.FennecContract)
                    pawn.Name = new NameTriple("Феннек", "Феннек Шанд", "Шанд");
                else pawn.Name = new NameSingle("Босск");
                var weapon = DefDatabase<ThingDef>.GetNamedSilentFail(kind == PoliticsRules.FennecContract ? "SW_HunterMothWeapon" : "SW_HunterTrackerWeapon");
                if (pawn.equipment == null || weapon == null) throw new InvalidOperationException("Hunter weapon missing.");
                if (pawn.equipment.Primary?.def != weapon)
                {
                    pawn.equipment.DestroyAllEquipment();
                    pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(weapon));
                }
                if (!Consume(map, spec.Costs)) { pawn.Destroy(DestroyMode.Vanish); return false; }
                paid = true;
                SkyfallerMaker.SpawnSkyfaller(ship, pawn, cell, map);
                if (!pawn.Spawned && pawn.holdingOwner == null)
                    throw new InvalidOperationException("Hunter not delivered.");
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Hunter arrival failed: " + e);
                if (pawn == null || (!pawn.Spawned && pawn.holdingOwner == null))
                {
                    if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                    if (paid) foreach (var item in spec.Costs) Give(map, cell, item.Key, item.Value);
                    return false;
                }
            }
            if (kind == PoliticsRules.FennecContract) fennecHired = true;
            return true;
        }
    }
}
