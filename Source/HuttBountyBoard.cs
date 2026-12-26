using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal Pawn huttBountyTarget;
        internal string huttBountyLabel = "";
        internal int huttBountyState; // 0 idle, 1 accepted, 2 verified, 3 captive transferred and unpaid
        internal int huttBountyDeadline;
        internal int huttBountyNextOffer;
        internal int huttBountyKind; // 0 elimination; 1 capture and transfer; 2 garrison; 3 dangerous hunter
        internal int huttBountyTargetId = -1;
        internal int huttBountyCompletedCount, huttBountyReputation;
        internal List<int> huttBountyCompletedIds = new List<int>();
        internal Settlement huttBountyOutpost;
        internal bool huttBountyOutpostEngaged;
        internal List<int> huttBountyCompletedOutposts = new List<int>();

        // A single stack makes delivery atomic: an unsuccessful placement does not
        // consume the claim, and a successful placement cannot be paid twice.
        internal bool TryDeliverHuttBounty(Map map)
        {
            HuttBountyBoard.Refresh(this);
            if ((huttBountyState != 2 && huttBountyState != 3) || map == null || !map.IsPlayerHome ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill))
                return false;
            if (huttBountyKind == 1 && huttBountyState == 2 && !HuttBountyBoard.TransferCaptive(this, map))
                return false;
            int reward = HuttBountyBoard.RewardFor(huttBountyKind);
            var silver = DefDatabase<ThingDef>.GetNamedSilentFail("Silver");
            if (silver == null || silver.stackLimit < reward) return false;
            // Place one stack directly on an empty, visible cell so a failed
            // delivery cannot partially merge silver into an existing stack.
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 12f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) ||
                    cell.GetThingList(map).Any(t => t.def.category == ThingCategory.Item))
                    continue;
                Thing payment = ThingMaker.MakeThing(silver);
                payment.stackCount = reward;
                if (!GenPlace.TryPlaceThing(payment, cell, map, ThingPlaceMode.Direct))
                {
                    if (!payment.Destroyed) payment.Destroy(DestroyMode.Vanish);
                    continue;
                }
                var completed = huttBountyKind == 2 ? huttBountyCompletedOutposts : huttBountyCompletedIds;
                if (huttBountyTargetId >= 0 && !completed.Contains(huttBountyTargetId))
                    completed.Add(huttBountyTargetId);
                huttBountyCompletedCount++;
                huttBountyReputation = Math.Min(100, huttBountyReputation + (huttBountyKind == 2 ? 4 : huttBountyKind == 3 ? 3 : huttBountyKind == 1 ? 2 : 1));
                HuttBountyBoard.Clear(this);
                return true;
            }
            return false;
        }
    }

    [StaticConstructorOnStartup]
    internal static class HuttBountyBoard
    {
        internal const int Reward = 350;
        internal const int CaptureReward = 450;
        internal const int CaptureDuration = 180000;
        internal const int OutpostReward = 500;
        internal const int DangerousReward = 500, DangerousDuration = 180000;
        internal const int OutpostDuration = 720000;
        internal const int Duration = 120000; // two RimWorld days
        internal const int Cooldown = 300000; // five RimWorld days between offers

        static HuttBountyBoard()
        {
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            var kill = AccessTools.Method(typeof(Pawn), nameof(Pawn.Kill));
            if (expose == null || tick == null || kill == null)
            {
                Log.Error("[Galaxy at War] Cartel bounty board could not resolve its hooks.");
                return;
            }
            var harmony = new Harmony("GalaxyAtWar.1_8.HuttBountyBoard");
            harmony.Patch(expose, prefix: Hook(nameof(Expose)));
            harmony.Patch(tick, postfix: Hook(nameof(Tick)));
            harmony.Patch(kill, prefix: Hook(nameof(BeforeKill)), postfix: Hook(nameof(AfterKill)));
            var destroy = AccessTools.Method(typeof(WorldObject), nameof(WorldObject.Destroy));
            if (destroy != null)
            {
                try { harmony.Patch(destroy, prefix: Hook(nameof(BeforeWorldDestroy))); }
                catch (Exception e) { Log.Warning("[Galaxy at War] Outpost destruction hook failed: " + e.Message); }
            }
            Ready = true;
        }

        internal static int RewardFor(int kind) => kind == 3 ? DangerousReward : kind == 2 ? OutpostReward : kind == 1 ? CaptureReward : Reward;
        internal static bool Ready { get; private set; }
        private static HarmonyMethod Hook(string name) =>
            new HarmonyMethod(AccessTools.Method(typeof(HuttBountyBoard), name));

        private static void Expose(GalacticGame __instance)
        {
            Scribe_References.Look(ref __instance.huttBountyTarget, "swHuttBountyTarget");
            Scribe_Values.Look(ref __instance.huttBountyLabel, "swHuttBountyLabel", "");
            Scribe_Values.Look(ref __instance.huttBountyState, "swHuttBountyState", 0);
            Scribe_Values.Look(ref __instance.huttBountyDeadline, "swHuttBountyDeadline", 0);
            Scribe_Values.Look(ref __instance.huttBountyNextOffer, "swHuttBountyNextOffer", 0);
            Scribe_Values.Look(ref __instance.huttBountyKind, "swHuttBountyKind", 0);
            Scribe_Values.Look(ref __instance.huttBountyTargetId, "swHuttBountyTargetId", -1);
            Scribe_Values.Look(ref __instance.huttBountyCompletedCount, "swHuttBountyCompletedCount", 0);
            Scribe_Values.Look(ref __instance.huttBountyReputation, "swHuttBountyReputation", 0);
            Scribe_Collections.Look(ref __instance.huttBountyCompletedIds, "swHuttBountyCompletedIds", LookMode.Value);
            Scribe_References.Look(ref __instance.huttBountyOutpost, "swHuttBountyOutpost");
            Scribe_Values.Look(ref __instance.huttBountyOutpostEngaged, "swHuttBountyOutpostEngaged", false);
            Scribe_Collections.Look(ref __instance.huttBountyCompletedOutposts, "swHuttBountyCompletedOutposts", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                __instance.huttBountyCompletedIds ??= new List<int>();
                __instance.huttBountyCompletedOutposts ??= new List<int>();
                if (__instance.huttBountyTarget != null)
                    __instance.huttBountyTargetId = __instance.huttBountyTarget.thingIDNumber;
                if (__instance.huttBountyKind < 0 || __instance.huttBountyKind > 3)
                    Clear(__instance);
            }
        }

        internal static bool ValidTarget(Pawn pawn)
        {
            return pawn != null && !pawn.Destroyed && !pawn.Dead && pawn.Spawned &&
                pawn.Map != null && pawn.Map.IsPlayerHome && pawn.RaceProps.Humanlike &&
                !pawn.IsPrisonerOfColony && pawn.Faction != null &&
                pawn.Faction != Faction.OfPlayer && pawn.Faction.def?.defName != "SW_FactionSyndicate" &&
                pawn.Faction.HostileTo(Faction.OfPlayer);
        }

        internal static bool Dangerous(Pawn pawn) => ValidTarget(pawn) &&
            ((pawn.kindDef?.combatPower ?? 0f) >= 95f || (pawn.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 0) >= 12 ||
             (pawn.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 14);

        internal static List<Pawn> FindTargets(Map map, bool dangerousOnly = false)
        {
            var game = GalacticGame.Get;
            if (map == null || !map.IsPlayerHome || game == null) return new List<Pawn>();
            return map.mapPawns.AllPawnsSpawned.Where(p => ValidTarget(p) && !p.Downed && !p.Position.Fogged(map)
                && (!dangerousOnly || Dangerous(p)) && !game.huttBountyCompletedIds.Contains(p.thingIDNumber))
                .OrderBy(p => p.thingIDNumber).Take(20).ToList();
        }

        private static bool Captured(Pawn pawn)
        {
            return pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.Spawned &&
                pawn.Map != null && pawn.Map.IsPlayerHome && pawn.IsPrisonerOfColony &&
                pawn.Faction != Faction.OfPlayer;
        }

        internal static void Clear(GalacticGame game)
        {
            game.huttBountyState = 0;
            game.huttBountyTarget = null;
            game.huttBountyLabel = "";
            game.huttBountyDeadline = 0;
            game.huttBountyKind = 0;
            game.huttBountyTargetId = -1;
            game.huttBountyOutpost = null;
            game.huttBountyOutpostEngaged = false;
            // Do not reset the persisted offer cooldown on failure or claim.
        }

        internal static bool Abandon(GalacticGame game)
        {
            if (game == null || game.huttBountyState != 1) return false;
            Clear(game);
            return true;
        }

        internal static void Refresh(GalacticGame game)
        {
            if (game == null || game.huttBountyState == 0 || game.huttBountyState == 3) return;
            if (game.huttBountyState == 2)
            {
                // A verified capture is payable only while the exact captive remains alive in custody.
                if (game.huttBountyKind == 1 && !Captured(game.huttBountyTarget))
                {
                    Clear(game);
                    GalacticGame.Notice("Пленный утрачен до получения награды.");
                }
                return;
            }
            if (game.huttBountyKind == 2)
            {
                if (GalacticGame.Now >= game.huttBountyDeadline ||
                    !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) || !ValidOutpost(game.huttBountyOutpost))
                {
                    Clear(game);
                    GalacticGame.Notice("Заказ на гарнизон провален.");
                    return;
                }
                CheckGarrison(game);
                return;
            }
            if (GalacticGame.Now < game.huttBountyDeadline &&
                HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) &&
                game.huttBountyKind == 1 && Captured(game.huttBountyTarget))
            {
                game.huttBountyState = 2;
                GalacticGame.Notice("Живой пленник подтверждён. Передайте его картелю в разделе «Фракции → Контракты».");
                return;
            }
            if (GalacticGame.Now >= game.huttBountyDeadline ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidTarget(game.huttBountyTarget))
            {
                Clear(game);
                GalacticGame.Notice(GalacticGame.T("Cartel bounty failed.", "Заказ картеля провален."));
            }
        }

        internal static bool TransferCaptive(GalacticGame game, Map map)
        {
            if (game == null || game.huttBountyKind != 1 || game.huttBountyState != 2 ||
                !Captured(game.huttBountyTarget) || game.huttBountyTarget.Map != map)
                return false;
            Faction cartel = HuttDebtOffice.Cartel;
            Pawn prisoner = game.huttBountyTarget;
            if (cartel == null || prisoner.guest == null || !HuttCartelRules.CanHire(cartel.PlayerGoodwill))
                return false;

            IntVec3 cell = prisoner.Position;
            Rot4 rotation = prisoner.Rotation;
            try
            {
                // Native guest status and world-pawn ownership preserve the living person
                // and original faction; this is a transfer, not destruction or execution.
                prisoner.guest.SetGuestStatus(cartel, GuestStatus.Prisoner);
                prisoner.DeSpawn(DestroyMode.Vanish);
                Find.WorldPawns.PassToWorld(prisoner, PawnDiscardDecideMode.KeepForever);
                game.huttBountyState = 3;
                game.huttBountyTarget = null;
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Captive transfer failed: " + e.Message);
                // Recover an interrupted transfer when possible. Never pay twice.
                try
                {
                    if (Find.WorldPawns.Contains(prisoner) && !prisoner.Spawned)
                    {
                        game.huttBountyState = 3;
                        game.huttBountyTarget = null;
                        return true;
                    }
                    if (!prisoner.Destroyed && !prisoner.Dead)
                    {
                        if (!prisoner.Spawned) GenSpawn.Spawn(prisoner, cell, map, rotation);
                        prisoner.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
                    }
                }
                catch (Exception rollback) { Log.Error("[Galaxy at War] Captive transfer rollback: " + rollback); }
                return false;
            }
        }

        internal static bool ValidOutpost(Settlement target)
        {
            return target != null && !target.Destroyed && target.Faction != null &&
                target.Faction != Faction.OfPlayer && !target.Faction.defeated &&
                target.Faction.def?.defName != "SW_FactionSyndicate" &&
                target.Faction.HostileTo(Faction.OfPlayer);
        }

        internal static List<Settlement> FindOutposts()
        {
            var game = GalacticGame.Get;
            if (game == null || Find.WorldObjects == null) return new List<Settlement>();
            return Find.WorldObjects.Settlements.Where(s => ValidOutpost(s) &&
                !game.huttBountyCompletedOutposts.Contains(s.ID))
                .OrderBy(s => s.ID).Take(12).ToList();
        }

        internal static bool AcceptOutpost(Map home, Settlement target)
        {
            var game = GalacticGame.Get;
            Refresh(game);
            if (!Ready || game == null || home == null || !home.IsPlayerHome || game.huttBountyState != 0 ||
                GalacticGame.Now < game.huttBountyNextOffer ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidOutpost(target) || game.huttBountyCompletedOutposts.Contains(target.ID))
                return false;
            game.huttBountyOutpost = target;
            game.huttBountyOutpostEngaged = false;
            game.huttBountyTargetId = target.ID;
            game.huttBountyLabel = target.Label;
            game.huttBountyKind = 2;
            game.huttBountyDeadline = GalacticGame.Now + OutpostDuration;
            game.huttBountyNextOffer = GalacticGame.Now + Cooldown;
            game.huttBountyState = 1;
            return true;
        }

        private static void CheckGarrison(GalacticGame game)
        {
            var target = game.huttBountyOutpost;
            Map battle = target?.Map;
            if (battle == null || target.Faction == null) return;
            // Observe real player forces and real active defenders on the settlement map.
            bool players = battle.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer &&
                p.RaceProps.Humanlike && !p.Dead && !p.Downed);
            if (!players) return;
            bool defenders = battle.mapPawns.AllPawnsSpawned.Any(p => p.Faction == target.Faction &&
                !p.Dead && !p.Downed && !p.IsPrisonerOfColony);
            if (defenders) game.huttBountyOutpostEngaged = true;
            if (!defenders && game.huttBountyOutpostEngaged)
            {
                game.huttBountyState = 2;
                game.huttBountyOutpost = null;
                GalacticGame.Notice("Гарнизон подавлен. Заберите награду во вкладке «Фракции → Контракты».");
            }
        }

        private static void BeforeWorldDestroy(WorldObject __instance)
        {
            var game = GalacticGame.Get;
            if (game == null || game.huttBountyState != 1 || game.huttBountyKind != 2 ||
                game.huttBountyOutpost != __instance || GalacticGame.Now >= game.huttBountyDeadline ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill)) return;
            CheckGarrison(game);
        }

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 60 == 0) Refresh(__instance);
        }

        internal static bool Accept(Map map, Pawn pawn, int kind)
        {
            var game = GalacticGame.Get;
            Refresh(game);
            if (!Ready || game == null || game.huttBountyState != 0 || (kind != 0 && kind != 1 && kind != 3) ||
                GalacticGame.Now < game.huttBountyNextOffer ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidTarget(pawn) || (kind == 3 && !Dangerous(pawn)) || pawn.Downed || pawn.Map != map || pawn.Position.Fogged(map) || game.huttBountyCompletedIds.Contains(pawn.thingIDNumber))
                return false;

            game.huttBountyTarget = pawn;
            game.huttBountyKind = kind;
            game.huttBountyTargetId = pawn.thingIDNumber;
            game.huttBountyLabel = pawn.LabelShort.ToString();
            game.huttBountyDeadline = GalacticGame.Now + (kind == 3 ? DangerousDuration : kind == 1 ? CaptureDuration : Duration);
            game.huttBountyNextOffer = GalacticGame.Now + Cooldown;
            game.huttBountyState = 1;
            return true;
        }

        private static void BeforeKill(Pawn __instance, out bool __state)
        {
            var game = GalacticGame.Get;
            __state = Ready && game != null && game.huttBountyState == 1 && (game.huttBountyKind == 0 || game.huttBountyKind == 3) &&
                game.huttBountyTarget == __instance && GalacticGame.Now < game.huttBountyDeadline &&
                HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) && ValidTarget(__instance);
        }

        private static void AfterKill(Pawn __instance, bool __state)
        {
            var game = GalacticGame.Get;
            if (!__state || game == null || game.huttBountyState != 1 ||
                game.huttBountyTarget != __instance || !__instance.Dead) return;
            // Confirm the death, not a despawn, temporary downing or faction change.
            game.huttBountyState = 2;
            game.huttBountyTarget = null;
            GalacticGame.Notice(GalacticGame.T("Bounty verified. Claim the reward at the board.",
                "Цель устранена. Заберите награду в разделе «Фракции → Контракты»."));
        }

        internal static string DaysLeft(int tick) =>
            (Math.Max(0, tick - GalacticGame.Now) / 60000f).ToString("0.0");
    }

}
