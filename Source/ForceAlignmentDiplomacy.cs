using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal PathSide politicalAlignment = PathSide.None;
        internal List<string> alignmentAppliedFactions = new List<string>();
        internal List<int> disclosedRecruitAffiliations = new List<int>();
    }

    [StaticConstructorOnStartup]
    internal static class ForceAlignmentDiplomacy
    {
        private static readonly string[] AffectedFactions =
            { "SW_FactionAlliance", "SW_FactionDominion", "SW_FactionCIS" };
        private const string Cartel = "SW_FactionSyndicate";

        static ForceAlignmentDiplomacy()
        {
            var harmony = new Harmony("GalaxyAtWar.1_8.ForceAlignmentDiplomacy");
            Patch(harmony, "ExposeData", nameof(Expose), null);
            Patch(harmony, "SetPath", null, nameof(AfterSetPath));
            Patch(harmony, "GameComponentTick", null, nameof(Tick));
            Patch(harmony, "Recruit", nameof(BeforeRecruit), null);
            Patch(harmony, "ContractBlockReason", null, nameof(AfterContractBlockReason));
        }

        private static void Patch(Harmony harmony, string targetName, string before, string after)
        {
            var target = AccessTools.Method(typeof(GalacticGame), targetName);
            if (target == null)
            {
                Log.Error("[Galaxy at War] Alignment hook missing: " + targetName);
                return;
            }
            harmony.Patch(target,
                prefix: before == null ? null : new HarmonyMethod(AccessTools.Method(typeof(ForceAlignmentDiplomacy), before)),
                postfix: after == null ? null : new HarmonyMethod(AccessTools.Method(typeof(ForceAlignmentDiplomacy), after)));
        }

        private static void Expose(GalacticGame __instance)
        {
            Scribe_Values.Look(ref __instance.politicalAlignment, "swPoliticalAlignment", PathSide.None);
            Scribe_Collections.Look(ref __instance.alignmentAppliedFactions, "swAlignmentAppliedFactions", LookMode.Value);
            Scribe_Collections.Look(ref __instance.disclosedRecruitAffiliations, "swDisclosedRecruitAffiliations", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (!Enum.IsDefined(typeof(PathSide), __instance.politicalAlignment))
                    __instance.politicalAlignment = PathSide.None;
                __instance.disclosedRecruitAffiliations ??= new List<int>();
                __instance.alignmentAppliedFactions ??= new List<string>();
                __instance.alignmentAppliedFactions = __instance.alignmentAppliedFactions
                    .Where(id => AffectedFactions.Contains(id)).Distinct().ToList();
            }
        }

        internal static int Delta(PathSide side, string faction)
        {
            if (side == PathSide.Light)
                return faction == "SW_FactionAlliance" ? 20 : faction == "SW_FactionDominion" ? -30 :
                    faction == "SW_FactionCIS" ? -15 : 0;
            if (side == PathSide.Dark)
                return faction == "SW_FactionAlliance" ? -30 : faction == "SW_FactionDominion" ? 20 :
                    faction == "SW_FactionCIS" ? 15 : 0;
            return 0;
        }

        private static void AfterSetPath(GalacticGame __instance, Progress s, PathSide side)
        {
            if (__instance.politicalAlignment != PathSide.None || s?.pawn == null ||
                s.pawn.Faction != Faction.OfPlayer || (side != PathSide.Light && side != PathSide.Dark)) return;
            __instance.politicalAlignment = side;
            ApplyPending(__instance);
            GalacticGame.Letter(GalacticGame.T("Political alignment", "Политическая ориентация"),
                GalacticGame.T("Your first chosen Force path determines the colony's initial diplomatic alignment. Individual paths may differ; the Cartel and Mandalorians remain independent.",
                    "Первый избранный путь Силы определяет исходную ориентацию колонии. Личные пути могут отличаться; Картель и мандалорцы остаются независимыми."), s.pawn.Map);
        }

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 2500 == 0 && __instance.politicalAlignment != PathSide.None)
                ApplyPending(__instance);
        }

        private static void ApplyPending(GalacticGame game)
        {
            game.alignmentAppliedFactions ??= new List<string>();
            foreach (string id in AffectedFactions)
            {
                if (game.alignmentAppliedFactions.Contains(id)) continue;
                var f = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(x =>
                    x != null && !x.defeated && x.def?.defName == id && ModContent.Own(x.def));
                if (f == null) continue; // A faction added in a later update is handled once when present.
                int delta = Math.Max(-100, Math.Min(100, f.PlayerGoodwill + Delta(game.politicalAlignment, id))) - f.PlayerGoodwill;
                // Mark before applying to avoid duplicate calls if a notification reenters the hook.
                game.alignmentAppliedFactions.Add(id);
                if (delta != 0 && f.CanChangeGoodwillFor(Faction.OfPlayer, delta))
                    f.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
            }
        }

        internal static bool AffiliationDisclosed(GalacticGame g, RecruitOffer offer) =>
            offer != null && offer.hero >= 0 && offer.hero < Heroes.All.Length &&
            (Heroes.All[offer.hero].Side == PathSide.None || g?.disclosedRecruitAffiliations?.Contains(offer.hero) == true);

        private static bool HasInformant(Map map) => map != null && map.mapPawns.FreeColonistsSpawned.Any(p =>
            !p.Dead && !p.Downed && (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= 8);

        private static bool RoutineCheckReady(RecruitOffer offer) => offer != null && GalacticGame.Now >= offer.expiry - 9 * Rules.TicksPerDay;
        internal static string DossierReason(GalacticGame g, RecruitOffer offer, Map map)
        {
            if (g == null || offer == null || !g.offers.Contains(offer) || GalacticGame.Now >= offer.expiry)
                return "Предложение уже недоступно.";
            if (map == null || !map.IsPlayerHome) return "Откройте домашнюю карту.";
            if (AffiliationDisclosed(g, offer)) return "Принадлежность уже раскрыта.";
            return RoutineCheckReady(offer) || HasInformant(map) || GalacticGame.Count(map, "SW_CartelGearDocuments") > 0 ||
                GalacticGame.Count(map, "SW_UnderworldCipher") > 0 ? null :
                "Проверка станет бесплатной через сутки после предложения. Для немедленной нужны общение от 8, досье или шифратор.";
        }
        internal static bool Reveal(GalacticGame g, RecruitOffer offer, Map map)
        {
            if (DossierReason(g, offer, map) != null) return false;
            if (!RoutineCheckReady(offer) && !HasInformant(map) && !GalacticGame.Pay(map, "SW_CartelGearDocuments", 1) &&
                !GalacticGame.Pay(map, "SW_UnderworldCipher", 1)) return false;
            g.disclosedRecruitAffiliations ??= new List<int>();
            if (!g.disclosedRecruitAffiliations.Contains(offer.hero))
                g.disclosedRecruitAffiliations.Add(offer.hero);
            return true;
        }

        internal static string RecruitBlockReason(GalacticGame game, RecruitOffer offer)
        {
            if (game == null || offer == null || offer.hero < 0 || offer.hero >= Heroes.All.Length) return null;
            if (!AffiliationDisclosed(game, offer))
                return "Сначала раскройте принадлежность кандидата в его досье.";
            PathSide faction = Heroes.All[offer.hero].Side;
            if (game.politicalAlignment == PathSide.None || faction == PathSide.None || faction == game.politicalAlignment)
                return null;
            return GalacticGame.T("This hero's Force allegiance conflicts with the colony's political alignment.",
                "Путь Силы этого героя несовместим с политической ориентацией колонии.");
        }

        private static bool BeforeRecruit(GalacticGame __instance, RecruitOffer offer, ref bool __result)
        {
            string reason = RecruitBlockReason(__instance, offer);
            if (reason == null) return true;
            __result = false;
            Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        private static void AfterContractBlockReason(GalacticGame __instance, ref string __result)
        {
            if (__instance.activeContract?.factionDef == Cartel && !HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill))
                __result = GalacticGame.T("Normal Cartel contracts are suspended at goodwill -50 or lower.",
                    "Обычные контракты картеля приостановлены при отношениях -50 и ниже.");
        }
    }
}
