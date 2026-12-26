using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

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
            foreach (string id in new[] { CartelFactionDef, CisFactionSystems.FactionId })
            {
                var factionDef = DefDatabase<FactionDef>.GetNamedSilentFail(id);
                if (factionDef != null && (factionDef.goodwillToMakeHostile != -50 || factionDef.goodwillToStopHostile != -49))
                    Log.Warning("[Galaxy at War] Native diplomacy thresholds were overridden for " + id);
            }
            var harmony = new Harmony(HarmonyId);
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            var tick = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.GameComponentTick));
            if (expose == null || tick == null)
            {
                Log.Error("[Galaxy at War] Hutt Cartel raid system could not find required game methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelRaids), nameof(BeforeExposeData))));
            harmony.Patch(tick, postfix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttCartelRaids), nameof(AfterGameComponentTick))));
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

            if (__instance.nextHuttCartelRaid <= 0)
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(18, 24) * GenDate.TicksPerDay;
                return;
            }
            if (now < __instance.nextHuttCartelRaid) return;

            if (!HuttCartelRules.CanLaunchCartelRaid(cartel.PlayerGoodwill) || !cartel.HostileTo(Faction.OfPlayer))
            {
                __instance.nextHuttCartelRaid = now + Rand.RangeInclusive(5, 9) * GenDate.TicksPerDay;
                return;
            }

            int colonists = home.mapPawns.FreeColonistsCount;
            if (now < 14 * GenDate.TicksPerDay || colonists < 3)
            {
                __instance.nextHuttCartelRaid = now + 5 * GenDate.TicksPerDay;
                return;
            }

            // Respect the native storyteller budget and verified completed research rather than colony age alone.
            if (home.mapPawns.AllPawnsSpawned.Any(p => p.Faction == cartel && !p.Dead && !p.Downed))
            {
                __instance.nextHuttCartelRaid = now + 8 * GenDate.TicksPerDay;
                return;
            }
            float wealth = home.wealthWatcher?.WealthTotal ?? 0f;
            int era = new[] { "SW_BlasterEngineering", "SW_WarEngineering", "SW_DroidEngineering",
                "SW_SpaceLogistics", "SW_MaterialEngineering", "SW_LightsaberEngineering" }.Count(GalacticGame.HasResearch);
            float eraCap = era < 2 ? 380f : era < 4 ? 650f : era < 6 ? 1000f : 1400f;
            float escalation = 1f + Math.Max(0, -cartel.PlayerGoodwill - 50) / 100f;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            if (parms.points < 90f)
            {
                __instance.nextHuttCartelRaid = now + 8 * GenDate.TicksPerDay;
                return;
            }
            float points = Math.Min(parms.points, Math.Min(eraCap, Math.Max(90f, wealth * .028f * escalation)));
            int band = points < 360f ? 0 : points < 650f ? 1 : 2;
            if (CartelBountyHunts.ReserveRaid(__instance, cartel, home, now, band))
            {
                __instance.nextHuttCartelRaid = Math.Max(__instance.nextHuttCartelRaid, now + 10 * GenDate.TicksPerDay);
                return;
            }
            CartelEliteProfile elite = CartelEliteMercenaries.SelectForRaid(__instance, band, points);
            parms.faction = cartel;
            parms.points = points - (elite?.Power ?? 0);

            bool launched = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
            __instance.nextHuttCartelRaid = now + (launched
                ? band == 0 ? Rand.RangeInclusive(24, 34) * GenDate.TicksPerDay
                : band == 1 ? Rand.RangeInclusive(30, 42) * GenDate.TicksPerDay
                : Rand.RangeInclusive(38, 52) * GenDate.TicksPerDay
                : Rand.RangeInclusive(8, 12) * GenDate.TicksPerDay);

            if (launched)
            {
                if (elite != null) CartelEliteMercenaries.AttachToRaid(__instance, elite, cartel, home);
                string bandName = band == 0 ? "небольшой" : band == 1 ? "средний" : "опасный";
                Messages.Message(
                    "Картель отправил " + bandName + " отряд наёмников.",
                    new LookTargets(home.mapPawns.FreeColonists.FirstOrDefault()),
                    MessageTypeDefOf.ThreatBig);
            }
        }
    }
}
