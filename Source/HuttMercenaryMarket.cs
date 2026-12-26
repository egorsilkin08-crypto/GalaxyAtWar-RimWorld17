using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal List<string> huttMercenariesRecruited = new List<string>();
    }

    [StaticConstructorOnStartup]
    internal static class HuttMercenaryMarket
    {
        private const string CartelFactionDef = "SW_FactionSyndicate";
        private const string HarmonyId = "GalaxyAtWar.1_8.HuttMercenaryMarket";

        static HuttMercenaryMarket()
        {
            var harmony = new Harmony(HarmonyId);
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            if (expose == null)
            {
                Log.Error("[Galaxy at War] Hutt mercenary market could not find required methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttMercenaryMarket), nameof(BeforeExposeData))));
            Log.Message("[Galaxy at War] Hutt mercenary market persistence connected.");
        }

        private static void BeforeExposeData(GalacticGame __instance)
        {
            if (__instance == null) return;
            __instance.huttMercenariesRecruited ??= new List<string>();
            Scribe_Collections.Look(ref __instance.huttMercenariesRecruited,
                "swHuttMercenariesRecruited", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                __instance.huttMercenariesRecruited ??= new List<string>();
        }

        internal static int CartelGoodwill
        {
            get
            {
                Faction cartel = Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
                    f != null && !f.defeated && f.def?.defName == CartelFactionDef);
                return cartel?.PlayerGoodwill ?? -100;
            }
        }

        internal static bool HasBeenRecruited(string id)
        {
            return GalacticGame.Get?.huttMercenariesRecruited?.Contains(id) == true;
        }

        internal static string BlockReason(Map map, HuttMercenaryProfile profile)
        {
            if (map == null || !map.IsPlayerHome) return "Нужна домашняя карта колонии.";
            int goodwill = CartelGoodwill;
            if (!HuttCartelRules.CanHire(goodwill)) return "Картель враждебен: найм закрыт при -50 и ниже.";
            if (profile == null) return "Неизвестный наёмник.";
            if (HasBeenRecruited(profile.Id)) return "Этот уникальный охотник уже состоит в колонии.";
            string kindName = "SW_HuttMercenary_" + profile.Id;
            if (DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName) == null)
                return "Уникальные PawnKindDef, экипировка и проверенные спрайты этого персонажа ещё не готовы.";
            if (!HasFourDirectionArt(profile.Id))
                return "Четыре оригинальных направления спрайтов ещё не готовы. Подмена обычной пешкой запрещена.";
            if (GalacticGame.Count(map, "Silver") < profile.Price)
                return "Недостаточно серебра: нужно " + profile.Price + ".";
            return null;
        }

        private static bool HasFourDirectionArt(string hunterId)
        {
            if (string.IsNullOrEmpty(hunterId)) return false;
            string[] directions = { "North", "East", "South", "West" };
            foreach (string direction in directions)
            {
                string texturePath = "SWGAW/HuttCartel/" + hunterId + "/" + direction;
                if (ContentFinder<Texture2D>.Get(texturePath, false) == null)
                    return false;
            }
            return true;
        }

        internal static bool Hire(Map map, HuttMercenaryProfile profile)
        {
            if (profile == null || BlockReason(map, profile) != null) return false;
            var game = GalacticGame.Get;
            if (game == null) return false;

            string kindName = "SW_HuttMercenary_" + profile.Id;
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
            if (kind == null || !GalacticGame.Pay(map, "Silver", profile.Price)) return false;

            Pawn pawn = null;
            try
            {
                pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kind, Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
                if (pawn == null) throw new InvalidOperationException("PawnGenerator returned null.");
                pawn.Name = new NameSingle(profile.Name);

                IntVec3 cell;
                if (!CellFinder.TryFindRandomSpawnCellForPawnNear(map.Center, map, out cell, 8))
                    throw new InvalidOperationException("No safe arrival cell is available.");

                GenSpawn.Spawn(pawn, cell, map);
                if (!pawn.Spawned || pawn.Destroyed)
                    throw new InvalidOperationException("The mercenary could not be spawned.");

                // Record the unique recruit only after a successful spawn; the save-persistent
                // ID prevents duplicate hiring after reloads and repeated UI clicks.
                game.huttMercenariesRecruited ??= new List<string>();
                game.huttMercenariesRecruited.Add(profile.Id);
            }
            catch (Exception e)
            {
                Log.Warning("[Galaxy at War] Hutt mercenary hire failed for " + profile.Id + ": " + e);
                if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                GalacticGame.Give(map, map.Center, "Silver", profile.Price);
                return false;
            }
            // A notification failure must never roll back an already committed hire.
            try
            {
                GalacticGame.Letter(
                    GalacticGame.T("Mercenary hired", "Наёмник нанят"),
                    profile.Name + GalacticGame.T(" has joined the colony as a full colonist.", " вступает в колонию как полноценный поселенец."),
                    map);
            }
            catch (Exception e) { Log.Warning("[Galaxy at War] Mercenary notification failed: " + e); }
            return true;
        }
    }

}
