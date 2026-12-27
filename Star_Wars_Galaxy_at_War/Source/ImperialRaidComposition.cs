using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Only the existing scheduled Imperial reprisal activates this hook.
    // Native raid preparation, arrival, lord assignment, letters and rewards stay native.
    internal static class ImperialRaidComposition
    {
        private const float Reserve = 100f; // existing walker costs 100 combat points
        private static IncidentParms active;
        private static bool checkedPatch, installed;

        internal static bool TryExecute(IncidentParms parms)
        {
            if (parms == null || parms.faction?.def?.defName != "SW_FactionDominion" ||
                !EnsurePatch())
                return IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);

            IncidentParms previous = active;
            float previousPoints = parms.points;
            try
            {
                // Reserve room for one missing role, without increasing the research-era
                // ceiling. The minimum current reprisal budget is 246 points.
                parms.points = Math.Max(140f, previousPoints - Reserve);
                active = parms;
                return IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
            }
            finally
            {
                active = previous;
                parms.points = previousPoints;
            }
        }

        private static bool EnsurePatch()
        {
            if (checkedPatch) return installed;
            checkedPatch = true;
            try
            {
                MethodInfo target = typeof(IncidentWorker_Raid).GetMethod(
                    "TryGenerateRaidInfo",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(IncidentParms), typeof(List<Pawn>).MakeByRefType(), typeof(bool) },
                    null);
                MethodInfo handler = AccessTools.DeclaredMethod(typeof(ImperialRaidComposition), nameof(AddMissingRole));
                if (target == null || target.ReturnType != typeof(bool) || handler == null)
                    throw new MissingMethodException("IncidentWorker_Raid.TryGenerateRaidInfo");
                var harmony = new Harmony("OpenAI.StarWarsGalaxyAtWar.ImperialRaidComposition");
                harmony.Patch(target, postfix: new HarmonyMethod(handler));
                installed = true;
            }
            catch (Exception e)
            {
                // Version differences or another mod may prevent this optional hook.
                // Fall back to the XML composition; never disable or duplicate the raid.
                Log.Warning("[Galaxy at War] Imperial raid composition hook unavailable: " + e);
            }
            return installed;
        }

        // Positional Harmony arguments avoid relying on the game's parameter names.
        private static void AddMissingRole(IncidentParms __0, ref List<Pawn> __1, bool __2, bool __result)
        {
            if (!__result || __2 || !ReferenceEquals(active, __0) || __0 == null ||
                __0.faction?.def?.defName != "SW_FactionDominion" || __1 == null || __1.Count == 0)
                return;
            bool walker = __1.Any(p => p?.kindDef?.defName == "SW_MobileKindWalker");
            bool trooper = __1.Any(p => IsTrooper(p?.kindDef?.defName));

            // The combat-def group includes only these two categories. If a third-party
            // mod replaces the entire group, don't overrun the reserved budget.
            if (walker == trooper) return;
            string missing = walker ? "SW_TrooperLine" : "SW_MobileKindWalker";
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(missing);
            if (kind == null || !ModContent.Own(kind))
            {
                Log.Warning("[Galaxy at War] Imperial reprisal missing pawn kind " + missing);
                return;
            }

            Pawn reinforcement = null;
            try
            {
                reinforcement = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kind, __0.faction, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, developmentalStages: DevelopmentalStage.Adult));
                if (reinforcement == null || reinforcement.Destroyed || reinforcement.Dead ||
                    reinforcement.Faction != __0.faction || reinforcement.kindDef != kind)
                    throw new InvalidOperationException("Invalid Imperial reinforcement " + missing);
                // The incident still owns the entire list: no independent spawn, no second raid.
                __1.Add(reinforcement);
            }
            catch (Exception e)
            {
                if (reinforcement != null && !reinforcement.Destroyed && !reinforcement.Spawned)
                    reinforcement.Destroy(DestroyMode.Vanish);
                Log.Warning("[Galaxy at War] Could not generate Imperial reinforcement: " + e);
            }
        }

        private static bool IsTrooper(string kind) => kind is
            "SW_TrooperLine" or "SW_TrooperScout" or "SW_TrooperHeavy" or "SW_TrooperOfficer";
    }
}
