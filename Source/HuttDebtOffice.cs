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
        internal bool hanDebtOpened, hanDebtNegotiated;
        internal int hanDebtBalance, hanDebtDemandUntil, hanDebtNextDemand, hanDebtRefusals;
    }

    [StaticConstructorOnStartup]
    internal static class HuttDebtOffice
    {
        internal const int FullDebt = 900, DiscountDebt = 600, MaxRefusals = 3;
        private const int Day = 60000;

        static HuttDebtOffice()
        {
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            if (expose == null || tick == null) return;
            var harmony = new Harmony("GalaxyAtWar.1_8.HuttDebtOffice");
            harmony.Patch(expose, prefix: new HarmonyMethod(AccessTools.Method(typeof(HuttDebtOffice), nameof(Expose))));
            harmony.Patch(tick, postfix: new HarmonyMethod(AccessTools.Method(typeof(HuttDebtOffice), nameof(Tick))));
        }

        private static void Expose(GalacticGame __instance)
        {
            Scribe_Values.Look(ref __instance.hanDebtOpened, "swHanDebtOpened", false);
            Scribe_Values.Look(ref __instance.hanDebtNegotiated, "swHanDebtNegotiated", false);
            Scribe_Values.Look(ref __instance.hanDebtBalance, "swHanDebtBalance", 0);
            Scribe_Values.Look(ref __instance.hanDebtDemandUntil, "swHanDebtDemandUntil", 0);
            Scribe_Values.Look(ref __instance.hanDebtNextDemand, "swHanDebtNextDemand", 0);
            Scribe_Values.Look(ref __instance.hanDebtRefusals, "swHanDebtRefusals", 0);
        }

        internal static Faction Cartel => Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
            f != null && !f.defeated && f.def?.defName == "SW_FactionSyndicate");

        internal static Pawn Pilot(GalacticGame game) => game?.states?.FirstOrDefault(s =>
            s != null && s.heroIndex == HuttCartelHanDebt.HanHeroSlot && s.pawn != null &&
            !s.pawn.Dead && !s.pawn.Destroyed && s.pawn.Faction == Faction.OfPlayer)?.pawn;

        internal static bool PilotAtHome(GalacticGame game)
        {
            var p = Pilot(game);
            return p != null && !p.Downed && p.IsFreeColonist && p.Spawned && p.Map != null && p.Map.IsPlayerHome;
        }

        internal static bool DemandActive(GalacticGame game) =>
            game != null && game.hanDebtBalance > 0 && game.hanDebtDemandUntil > GalacticGame.Now;

        private static void Goodwill(Faction faction, int delta)
        {
            if (faction == null) return;
            int bounded = Math.Max(-100, Math.Min(100, faction.PlayerGoodwill + delta)) - faction.PlayerGoodwill;
            if (bounded != 0 && faction.CanChangeGoodwillFor(Faction.OfPlayer, bounded))
                faction.TryAffectGoodwillWith(Faction.OfPlayer, bounded, true, true);
        }

        internal static void Refresh(GalacticGame game)
        {
            if (game == null) return;
            Faction cartel = Cartel;
            if (cartel == null) return;
            var pilot = Pilot(game);
            if (pilot != null && !game.hanDebtPenaltyApplied)
                HuttCartelHanDebt.ApplyInitialPenalty(game, pilot.MapHeld);
            if (game.hanDebtPenaltyApplied && !game.hanDebtOpened)
            {
                game.hanDebtOpened = true;
                game.hanDebtBalance = FullDebt;
                game.hanDebtNextDemand = GalacticGame.Now + 7 * Day;
            }
            if (!game.hanDebtOpened || game.hanDebtBalance <= 0) return;
            int now = GalacticGame.Now;
            if (game.hanDebtDemandUntil > 0 && now >= game.hanDebtDemandUntil)
            {
                // An absent/dead pilot cannot incur a missed-demand penalty.
                if (PilotAtHome(game)) ResolveRefusal(game, cartel);
                else
                {
                    game.hanDebtDemandUntil = 0;
                    game.hanDebtNextDemand = now + 3 * Day;
                }
                return;
            }
            if (game.hanDebtDemandUntil == 0 && game.hanDebtRefusals < MaxRefusals &&
                now >= game.hanDebtNextDemand && PilotAtHome(game))
            {
                game.hanDebtDemandUntil = now + 5 * Day;
                GalacticGame.Letter("Требование картеля", "Картель требует погасить долг: " +
                    game.hanDebtBalance + " серебра. До окончания срока 5 дней. Откройте «Картель → Долги»: оплатите, договоритесь или откажитесь.", pilot.Map);
            }
        }

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 250 == 0) Refresh(__instance);
        }

        private static void ResolveRefusal(GalacticGame game, Faction cartel)
        {
            game.hanDebtDemandUntil = 0;
            game.hanDebtNextDemand = GalacticGame.Now + 12 * Day;
            if (game.hanDebtRefusals >= MaxRefusals) return;
            game.hanDebtRefusals++;
            Goodwill(cartel, -5);
            GalacticGame.Notice("Требование картеля отклонено. Отношения ухудшены не более чем на 5.");
        }

        internal static bool Refuse(GalacticGame game)
        {
            Refresh(game);
            Faction cartel = Cartel;
            if (cartel == null || !DemandActive(game) || !PilotAtHome(game)) return false;
            ResolveRefusal(game, cartel);
            return true;
        }

        private static bool HasNegotiator(Map map) => map != null && map.mapPawns.FreeColonists.Any(p =>
            !p.Dead && !p.Downed && p.skills?.GetSkill(SkillDefOf.Social)?.Level >= 10);

        internal static bool CanNegotiate(GalacticGame game, Map map)
        {
            return game != null && game.hanDebtBalance == FullDebt && !game.hanDebtNegotiated &&
                DemandActive(game) && PilotAtHome(game) && map != null && map.IsPlayerHome &&
                Cartel?.PlayerGoodwill >= -20 && (HasNegotiator(map) || GalacticGame.Count(map, "SW_UnderworldCipher") >= 1);
        }

        internal static bool Negotiate(GalacticGame game, Map map)
        {
            Refresh(game);
            if (!CanNegotiate(game, map)) return false;
            if (!HasNegotiator(map) && !GalacticGame.Pay(map, "SW_UnderworldCipher", 1)) return false;
            game.hanDebtNegotiated = true;
            game.hanDebtBalance = DiscountDebt;
            game.hanDebtDemandUntil = GalacticGame.Now + 5 * Day;
            GalacticGame.Notice("Долг снижен до 600 серебра. Повторная скидка невозможна.");
            return true;
        }

        internal static bool Pay(GalacticGame game, Map map)
        {
            Refresh(game);
            Faction cartel = Cartel;
            if (game == null || cartel == null || !PilotAtHome(game) || map == null || !map.IsPlayerHome ||
                !game.hanDebtOpened || game.hanDebtBalance <= 0 ||
                !GalacticGame.Pay(map, "Silver", game.hanDebtBalance)) return false;
            // The balance is cleared before goodwill or notification side effects.
            game.hanDebtBalance = 0;
            game.hanDebtDemandUntil = 0;
            game.hanDebtNextDemand = 0;
            Goodwill(cartel, 5);
            GalacticGame.Letter("Долг погашен", "Картель получил оплату. Новых требований по этому долгу не будет.", map);
            return true;
        }
    }

    internal sealed class HuttDebtOfficeWindow : Window
    {
        private readonly Map map;
        internal HuttDebtOfficeWindow(Map map)
        {
            this.map = map;
            doCloseX = true; closeOnClickedOutside = true; absorbInputAroundWindow = true; forcePause = true;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(610, UI.screenWidth - 24), Math.Min(430, UI.screenHeight - 32));

        public override void DoWindowContents(Rect rect)
        {
            var game = GalacticGame.Get;
            HuttDebtOffice.Refresh(game);
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 32), "ДОЛГОВЫЕ ОБЯЗАТЕЛЬСТВА");
            if (game == null || !game.hanDebtOpened || HuttDebtOffice.Cartel == null)
            {
                Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 70), "Нет доступных долговых обязательств.");
                return;
            }
            if (game.hanDebtBalance <= 0)
            {
                Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 80), "Долг погашен. История сохранена; повторное требование не появится.");
                return;
            }
            bool present = HuttDebtOffice.PilotAtHome(game);
            bool demand = HuttDebtOffice.DemandActive(game);
            string status = demand ? "До истечения требования: " + HuttBountyBoard.DaysLeft(game.hanDebtDemandUntil) + " дн."
                : game.hanDebtRefusals >= HuttDebtOffice.MaxRefusals ? "Повторные штрафы прекращены; долг доступен к оплате."
                : "До следующего возможного требования: " + HuttBountyBoard.DaysLeft(game.hanDebtNextDemand) + " дн.";
            Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 100),
                "Остаток: " + game.hanDebtBalance + " серебра. Отказов: " + game.hanDebtRefusals + "/3.\n" + status +
                "\nСеребро на складе: " + GalacticGame.Count(map, "Silver") + ". Оплата возможна даже при вражде.");
            if (!present)
            {
                Widgets.Label(new Rect(rect.x, rect.y + 145, rect.width, 50), "Должник должен находиться в домашней колонии.");
                return;
            }
            if (GalacticGame.Count(map, "Silver") >= game.hanDebtBalance &&
                Widgets.ButtonText(new Rect(rect.x, rect.y + 148, rect.width, 35), "Погасить долг"))
                HuttDebtOffice.Pay(game, map);
            if (HuttDebtOffice.CanNegotiate(game, map) &&
                Widgets.ButtonText(new Rect(rect.x, rect.y + 190, rect.width, 35), "Договориться: снизить долг до 600"))
                HuttDebtOffice.Negotiate(game, map);
            Widgets.Label(new Rect(rect.x, rect.y + 230, rect.width, 44),
                "Скидка: активное требование, отношения от −20, социальный навык 10 или 1 шифратор. Один раз.");
            if (demand && Widgets.ButtonText(new Rect(rect.x, rect.y + 280, rect.width, 35), "Отказаться (до −5 отношений)"))
                HuttDebtOffice.Refuse(game);
        }
    }
}
