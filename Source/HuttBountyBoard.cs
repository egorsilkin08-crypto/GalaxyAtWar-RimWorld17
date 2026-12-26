using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal Pawn huttBountyTarget;
        internal string huttBountyLabel = "";
        internal int huttBountyState; // 0 idle, 1 accepted, 2 verified and unpaid
        internal int huttBountyDeadline;
        internal int huttBountyNextOffer;

        // A single stack makes delivery atomic: an unsuccessful placement does not
        // consume the claim, and a successful placement cannot be paid twice.
        internal bool TryDeliverHuttBounty(Map map)
        {
            if (huttBountyState != 2 || map == null || !map.IsPlayerHome ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill))
                return false;
            var silver = DefDatabase<ThingDef>.GetNamedSilentFail("Silver");
            if (silver == null || silver.stackLimit < HuttBountyBoard.Reward) return false;
            // Place one stack directly on an empty, visible cell so a failed
            // delivery cannot partially merge silver into an existing stack.
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 12f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) ||
                    cell.GetThingList(map).Any(t => t.def.category == ThingCategory.Item))
                    continue;
                Thing payment = ThingMaker.MakeThing(silver);
                payment.stackCount = HuttBountyBoard.Reward;
                if (!GenPlace.TryPlaceThing(payment, cell, map, ThingPlaceMode.Direct))
                {
                    if (!payment.Destroyed) payment.Destroy(DestroyMode.Vanish);
                    continue;
                }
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
            Ready = true;
        }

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
        }

        internal static bool ValidTarget(Pawn pawn)
        {
            return pawn != null && !pawn.Destroyed && !pawn.Dead && pawn.Spawned &&
                pawn.Map != null && pawn.Map.IsPlayerHome && pawn.RaceProps.Humanlike &&
                !pawn.IsPrisonerOfColony && pawn.Faction != null &&
                pawn.Faction != Faction.OfPlayer && pawn.Faction.def?.defName != "SW_FactionSyndicate" &&
                pawn.Faction.HostileTo(Faction.OfPlayer);
        }

        internal static Pawn FindTarget(Map map)
        {
            if (map == null || !map.IsPlayerHome) return null;
            return map.mapPawns.AllPawnsSpawned.Where(p => ValidTarget(p) && !p.Downed && !p.Position.Fogged(map))
                .OrderBy(p => p.thingIDNumber).FirstOrDefault();
        }

        internal static void Clear(GalacticGame game)
        {
            game.huttBountyState = 0;
            game.huttBountyTarget = null;
            game.huttBountyLabel = "";
            game.huttBountyDeadline = 0;
            // Do not reset the persisted offer cooldown on failure or claim.
        }

        internal static void Refresh(GalacticGame game)
        {
            if (game == null || game.huttBountyState != 1) return;
            if (GalacticGame.Now >= game.huttBountyDeadline ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidTarget(game.huttBountyTarget))
            {
                Clear(game);
                GalacticGame.Notice(GalacticGame.T("Cartel bounty failed.", "Заказ картеля провален."));
            }
        }

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 60 == 0) Refresh(__instance);
        }

        internal static bool Accept(Map map, Pawn pawn)
        {
            var game = GalacticGame.Get;
            Refresh(game);
            if (!Ready || game == null || game.huttBountyState != 0 ||
                GalacticGame.Now < game.huttBountyNextOffer ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidTarget(pawn) || pawn.Downed || pawn.Map != map || pawn.Position.Fogged(map))
                return false;

            game.huttBountyTarget = pawn;
            game.huttBountyLabel = pawn.LabelShort.ToString();
            game.huttBountyDeadline = GalacticGame.Now + Duration;
            game.huttBountyNextOffer = GalacticGame.Now + Cooldown;
            game.huttBountyState = 1;
            return true;
        }

        private static void BeforeKill(Pawn __instance, out bool __state)
        {
            var game = GalacticGame.Get;
            __state = Ready && game != null && game.huttBountyState == 1 &&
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
                "Цель устранена. Заберите награду на доске заказов."));
        }

        internal static string DaysLeft(int tick) =>
            (Math.Max(0, tick - GalacticGame.Now) / 60000f).ToString("0.0");
    }

    internal sealed class HuttBountyBoardWindow : Window
    {
        private readonly Map map;
        internal HuttBountyBoardWindow(Map map)
        {
            this.map = map;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Math.Min(590, UI.screenWidth - 24),
            Math.Min(390, UI.screenHeight - 32));

        public override void DoWindowContents(Rect rect)
        {
            var game = GalacticGame.Get;
            string T(string en, string ru) => GalacticGame.T(en, ru);
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 32), T("CARTEL BOUNTY BOARD", "ДОСКА ЗАКАЗОВ КАРТЕЛЯ"));
            if (!HuttBountyBoard.Ready || game == null || map == null || !map.IsPlayerHome)
            {
                Widgets.Label(new Rect(rect.x, rect.y + 42, rect.width, 70),
                    T("Bounty service unavailable.", "Служба заказов недоступна."));
                return;
            }
            HuttBountyBoard.Refresh(game);
            int goodwill = HuttMercenaryMarket.CartelGoodwill;
            bool access = HuttCartelRules.CanHire(goodwill);
            string body;
            if (game.huttBountyState == 2)
            {
                body = T("Target verified: ", "Цель устранена: ") + game.huttBountyLabel +
                    "\n" + T("Unclaimed silver: ", "Невыплаченная награда: ") + HuttBountyBoard.Reward;
                if (access && Widgets.ButtonText(new Rect(rect.x, rect.y + 190, rect.width, 38),
                    T("Claim reward", "Забрать награду")))
                {
                    if (game.TryDeliverHuttBounty(map)) Close();
                    else GalacticGame.Notice(T("Delivery failed; the claim remains pending.",
                        "Не удалось доставить серебро. Награда сохранена."));
                }
                if (!access) body += "\n" + T("Payment paused until relations recover.", "Выплата приостановлена до улучшения отношений.");
            }
            else if (game.huttBountyState == 1)
            {
                body = T("Active target: ", "Активная цель: ") + game.huttBountyLabel +
                    "\n" + T("Days remaining: ", "Дней до истечения: ") + HuttBountyBoard.DaysLeft(game.huttBountyDeadline) +
                    "\n" + T("Reward: ", "Награда: ") + HuttBountyBoard.Reward +
                    "\n" + T("Failure: target escapes, is captured, changes allegiance, or time expires.",
                        "Провал: цель сбежала, попала в плен, сменила сторону или истёк срок.");
            }
            else if (!access)
                body = T("Unavailable at goodwill -50 or lower.", "Недоступно при отношениях -50 и ниже.");
            else if (GalacticGame.Now < game.huttBountyNextOffer)
                body = T("Next offer in days: ", "До нового заказа (дней): ") + HuttBountyBoard.DaysLeft(game.huttBountyNextOffer);
            else
            {
                Pawn target = HuttBountyBoard.FindTarget(map);
                if (target == null)
                    body = T("No eligible hostile humanlike targets on this colony map.",
                        "На карте колонии нет подходящих вражеских гуманоидов.");
                else
                {
                    body = T("Target: ", "Цель: ") + target.LabelShort.ToString() +
                        "\n" + T("Objective: eliminate the target within 2 days.", "Задача: устранить цель за 2 дня.") +
                        "\n" + T("Reward: 350 silver; one contract every 5 days.", "Награда: 350 серебра; один заказ каждые 5 дней.") +
                        "\n" + T("Failure: escape, capture, peace, expiry or hostile Cartel relations.",
                            "Провал: побег, плен, примирение, истечение срока или вражда с картелем.");
                    if (Widgets.ButtonText(new Rect(rect.x, rect.y + 190, rect.width, 38),
                        T("Accept contract", "Принять заказ")))
                    {
                        if (!HuttBountyBoard.Accept(map, target))
                            GalacticGame.Notice(T("Contract is no longer valid.", "Заказ больше не доступен."));
                    }
                }
            }
            Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 145), body);
            Widgets.Label(new Rect(rect.x, rect.y + 242, rect.width, 48),
                T("Cartel goodwill: ", "Отношения с картелем: ") + goodwill);
        }
    }
}
