using System;
using System.Linq;
using System.Collections.Generic;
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
        internal int huttBountyKind; // 0 elimination; 1 capture alive
        internal int huttBountyTargetId = -1;
        internal int huttBountyCompletedCount, huttBountyReputation;
        internal List<int> huttBountyCompletedIds = new List<int>();

        // A single stack makes delivery atomic: an unsuccessful placement does not
        // consume the claim, and a successful placement cannot be paid twice.
        internal bool TryDeliverHuttBounty(Map map)
        {
            HuttBountyBoard.Refresh(this);
            if (huttBountyState != 2 || map == null || !map.IsPlayerHome ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill))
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
                if (huttBountyTargetId >= 0 && !huttBountyCompletedIds.Contains(huttBountyTargetId))
                    huttBountyCompletedIds.Add(huttBountyTargetId);
                huttBountyCompletedCount++;
                huttBountyReputation = Math.Min(100, huttBountyReputation + (huttBountyKind == 1 ? 2 : 1));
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

        internal static int RewardFor(int kind) => kind == 1 ? CaptureReward : Reward;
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
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                __instance.huttBountyCompletedIds ??= new List<int>();
                if (__instance.huttBountyTarget != null)
                    __instance.huttBountyTargetId = __instance.huttBountyTarget.thingIDNumber;
                if (__instance.huttBountyKind != 0 && __instance.huttBountyKind != 1)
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

        internal static List<Pawn> FindTargets(Map map)
        {
            var game = GalacticGame.Get;
            if (map == null || !map.IsPlayerHome || game == null) return new List<Pawn>();
            return map.mapPawns.AllPawnsSpawned.Where(p => ValidTarget(p) && !p.Downed && !p.Position.Fogged(map)
                && !game.huttBountyCompletedIds.Contains(p.thingIDNumber))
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
            // Do not reset the persisted offer cooldown on failure or claim.
        }

        internal static void Refresh(GalacticGame game)
        {
            if (game == null || game.huttBountyState == 0) return;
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
            if (GalacticGame.Now < game.huttBountyDeadline &&
                HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) &&
                game.huttBountyKind == 1 && Captured(game.huttBountyTarget))
            {
                game.huttBountyState = 2;
                GalacticGame.Notice("Живой пленник подтверждён. Получите награду на доске заказов.");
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

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 60 == 0) Refresh(__instance);
        }

        internal static bool Accept(Map map, Pawn pawn, int kind)
        {
            var game = GalacticGame.Get;
            Refresh(game);
            if (!Ready || game == null || game.huttBountyState != 0 || (kind != 0 && kind != 1) ||
                GalacticGame.Now < game.huttBountyNextOffer ||
                !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill) ||
                !ValidTarget(pawn) || pawn.Downed || pawn.Map != map || pawn.Position.Fogged(map) || game.huttBountyCompletedIds.Contains(pawn.thingIDNumber))
                return false;

            game.huttBountyTarget = pawn;
            game.huttBountyKind = kind;
            game.huttBountyTargetId = pawn.thingIDNumber;
            game.huttBountyLabel = pawn.LabelShort.ToString();
            game.huttBountyDeadline = GalacticGame.Now + (kind == 1 ? CaptureDuration : Duration);
            game.huttBountyNextOffer = GalacticGame.Now + Cooldown;
            game.huttBountyState = 1;
            return true;
        }

        private static void BeforeKill(Pawn __instance, out bool __state)
        {
            var game = GalacticGame.Get;
            __state = Ready && game != null && game.huttBountyState == 1 && game.huttBountyKind == 0 &&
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
        private Pawn chosenTarget;
        internal HuttBountyBoardWindow(Map map)
        {
            this.map = map;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Math.Min(590, UI.screenWidth - 24),
            Math.Min(480, UI.screenHeight - 32));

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
                body = (game.huttBountyKind == 1 ? "Пленник под стражей: " : "Цель устранена: ") + game.huttBountyLabel +
                    "\nНевыплаченная награда: " + HuttBountyBoard.RewardFor(game.huttBountyKind) + " серебра.";
                if (access && Widgets.ButtonText(new Rect(rect.x, rect.y + 220, rect.width, 38), "Забрать награду"))
                {
                    if (game.TryDeliverHuttBounty(map)) Close();
                    else GalacticGame.Notice("Выплата невозможна: проверьте свободное место и условия заказа.");
                }
                if (!access) body += "\nВыплата приостановлена до улучшения отношений.";
            }
            else if (game.huttBountyState == 1)
            {
                body = (game.huttBountyKind == 1 ? "Захватить живым: " : "Устранить: ") + game.huttBountyLabel +
                    "\nДней до истечения: " + HuttBountyBoard.DaysLeft(game.huttBountyDeadline) +
                    "\nНаграда: " + HuttBountyBoard.RewardFor(game.huttBountyKind) + " серебра." +
                    "\nДля захвата нужно взять цель в плен и сохранить её жизнь до выплаты. Для устранения плен означает провал. Побег, мир или просрочка отменяют заказ.";
            }
            else if (!access) body = "Недоступно при отношениях -50 и ниже.";
            else if (GalacticGame.Now < game.huttBountyNextOffer)
                body = "До нового заказа (дней): " + HuttBountyBoard.DaysLeft(game.huttBountyNextOffer);
            else
            {
                var targets = HuttBountyBoard.FindTargets(map);
                if (targets.Count == 0)
                    body = "На карте колонии нет подходящих видимых вражеских гуманоидов.";
                else
                {
                    if (!targets.Contains(chosenTarget)) chosenTarget = targets[0];
                    var target = chosenTarget;
                    body = "Цель: " + target.LabelShort.ToString() +
                        "\nУстранение: 350 серебра, 2 дня. Захват: 450 серебра, 3 дня." +
                        "\nОдин заказ каждые 5 дней. Уже оплаченная цель не выбирается повторно.";
                    if (targets.Count > 1 && Widgets.ButtonText(new Rect(rect.x, rect.y + 148, rect.width, 34), "Выбрать другую цель"))
                        Find.WindowStack.Add(new FloatMenu(targets.Select(p =>
                            new FloatMenuOption(p.LabelShort.ToString(), () => chosenTarget = p)).ToList()));
                    float half = (rect.width - 8) / 2;
                    if (Widgets.ButtonText(new Rect(rect.x, rect.y + 194, half, 42), "Устранить · 350"))
                        HuttBountyBoard.Accept(map, target, 0);
                    if (Widgets.ButtonText(new Rect(rect.x + half + 8, rect.y + 194, half, 42), "Захватить · 450"))
                        HuttBountyBoard.Accept(map, target, 1);
                }
            }
            Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 105), body);
            Widgets.Label(new Rect(rect.x, rect.y + 276, rect.width, 80),
                "Отношения с картелем: " + goodwill +
                "\nВыполнено заказов: " + game.huttBountyCompletedCount +
                " · Репутация охотника: " + game.huttBountyReputation + "/100");
        }
    }
}

