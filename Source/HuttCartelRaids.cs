using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;\nusing System;

namespace SWGalactic
{
    // Periodic, save-persistent Hutt Cartel retaliation. The Cartel remains neutral
    // to Force alignment; only its own goodwill controls this system.
    public sealed partial class GalacticGame
    {
        internal int nextHuttCartelRaid;
    }

    [StaticConstructorOnStartup]
    internal static class HuttCartelRaids
    {
        private const string CartelFactionDef = "SW_FactionSyndicate";
        private const string HarmonyId = "GalaxyAtWar.1_8.HuttCartelRaids";

        static HuttCartelRaids()
        {
            var harmony = new Harmony(HarmonyId);
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            var save = AccessTools.Method(typeof(HuttCartelRaids), nameof(BeforeExposeData));
            var afterTick = AccessTools.Method(typeof(HuttCartelRaids), nameof(AfterGameComponentTick));

            if (expose == null || tick == null || save == null || afterTick == null)
            {
                Log.Error("[Galaxy at War] Hutt Cartel raid system could not find required game methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(save));
            harmony.Patch(tick, postfix: new HarmonyMethod(afterTick));
            Log.Message("[Galaxy at War] Hutt Cartel periodic raid system connected.");
        }

        private static void BeforeExposeData(GalacticGame __instance)
        {
            if (__instance == null) return;
            Scribe_Values.Look(ref __instance.nextHuttCartelRaid, "swNextHuttCartelRaid", 0);
        }

        private static void AfterGameComponentTick(GalacticGame __instance)
        {
            if (__instance == null || Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0)
                return;

            int now = Find.TickManager.TicksGame;
            Map home = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome);
            if (home == null) return;

            Faction cartel = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                f != null && !f.defeated && f.def?.defName == CartelFactionDef);
            if (cartel == null) return;

            // A first check is delayed, avoiding an immediate attack when a new colony starts.
            if (__instance.nextHuttCartelRaid <= 0)
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(18, 24) * GenDate.TicksPerDay;
                return;
            }
            if (now < __instance.nextHuttCartelRaid) return;

            if (!HuttCartelRules.CanLaunchCartelRaid(cartel.PlayerGoodwill))
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(5, 9) * GenDate.TicksPerDay;
                return;
            }

            // Do not attack a tiny starting colony or repeatedly punish a wiped settlement.
            int colonists = home.mapPawns.FreeColonistsCount;
            if (now < 14 * GenDate.TicksPerDay || colonists < 3)
            {
                __instance.nextHuttCartelRaid = now + 5 * GenDate.TicksPerDay;
                return;
            }

            // Wealth and colony progression both matter. RimWorld's vanilla ResearchManager
            // does not expose a string-key lookup; use elapsed colony age as a safe progression
            // tier until a dedicated technology-era service is wired to the mod's real research defs.
            float wealth = home.wealthWatcher?.WealthTotal ?? 0f;
            int colonyDays = now / GenDate.TicksPerDay;
            int era = colonyDays < 45 ? 0 : colonyDays < 120 ? 1 : colonyDays < 240 ? 2 : 3;

            float wealthPoints = wealth * 0.035f;
            float eraCap = era == 0 ? 380f : era == 1 ? 600f : era == 2 ? 850f : 1100f;
            float points = Math.Max(180f, Math.Min(wealthPoints, eraCap));
            int band = points < 360f ? 0 : points < 650f ? 1 : 2;
