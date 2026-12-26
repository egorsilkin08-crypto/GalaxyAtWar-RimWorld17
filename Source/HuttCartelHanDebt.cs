using System;
using HarmonyLib;
using RimWorld;
using System.Linq;
using Verse;

namespace SWGalactic
{
    // Save-persistent Han Solo easter egg. Slot 7 is the existing Kellan pilot
    // recruit whose player-facing nickname is Han Solo in Heroes.Nickname().
    public sealed partial class GalacticGame
    {
        internal bool hanDebtPenaltyApplied;
    }

    [StaticConstructorOnStartup]
    internal static class HuttCartelHanDebt
    {
        internal const int HanHeroSlot = 7;
        private const string CartelFactionDef = "SW_FactionSyndicate";

        static HuttCartelHanDebt()
        {
            var harmony = new Harmony("GalaxyAtWar.1_8.HuttCartelHanDebt");

            var exposeData = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var recruit = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.Recruit));

            if (exposeData == null || recruit == null)
            {
                Log.Error("[Galaxy at War] Han debt easter egg could not find GalacticGame methods.");
                return;
            }

            // Scribe calls must execute while ExposeData is running, not in its postfix.
            harmony.Patch(exposeData, prefix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelHanDebt), nameof(BeforeExposeData))));
            harmony.Patch(recruit, postfix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelHanDebt), nameof(AfterRecruit))));

            Log.Message("[Galaxy at War] Han Solo debt easter egg connected.");
        }

        private static void BeforeExposeData(GalacticGame __instance)
        {
            if (__instance == null) return;
            Scribe_Values.Look(ref __instance.hanDebtPenaltyApplied, "swHanDebtPenaltyApplied", false);
        }

        private static void AfterRecruit(RecruitOffer offer, Map map, bool __result, GalacticGame __instance)
        {
            if (!__result || offer == null || offer.hero != HanHeroSlot ||
                __instance == null || __instance.hanDebtPenaltyApplied)
                return;

            ApplyInitialPenalty(__instance, map);
        }

        internal static void ApplyInitialPenalty(GalacticGame game, Map map)
        {
            if (game == null || game.hanDebtPenaltyApplied) return;
            Faction cartel = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == CartelFactionDef);

            if (cartel == null)
            {
                Log.Warning("[Galaxy at War] Han Solo joined, but the Hutt Cartel faction was not found; debt penalty remains pending.");
                return;
            }

            int before = cartel.PlayerGoodwill;
            // Mark before the side effect; loading or reentrant notifications cannot charge twice.
            game.hanDebtPenaltyApplied = true;
            int penalty = Math.Max(-100, before - 10) - before;
            if (penalty != 0 && cartel.CanChangeGoodwillFor(Faction.OfPlayer, penalty))
                cartel.TryAffectGoodwillWith(Faction.OfPlayer, penalty, true, true);

            int after = cartel.PlayerGoodwill;
            GalacticGame.Letter(
                GalacticGame.T("Debts to Jabba", "Долги перед Джаббой"),
                GalacticGame.T(
                    "Han Solo has joined the colony. The Hutt Cartel remembers his outstanding debt. Goodwill: " + before + " -> " + after + ".",
                    "Хан Соло присоединился к колонии. Картель Хаттов помнит о его старом долге. Отношения: " + before + " -> " + after + "."),
                map);
        }
    }
}

