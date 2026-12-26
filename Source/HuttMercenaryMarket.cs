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
            var gizmos = AccessTools.Method(typeof(Pawn), nameof(Pawn.GetGizmos));
            if (expose == null || gizmos == null)
            {
                Log.Error("[Galaxy at War] Hutt mercenary market could not find required methods.");
                return;
            }

            harmony.Patch(expose, prefix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttMercenaryMarket), nameof(BeforeExposeData))));
            harmony.Patch(gizmos, postfix: new HarmonyMethod(
                AccessTools.Method(typeof(HuttMercenaryMarket), nameof(AddMarketGizmo))));
            Log.Message("[Galaxy at War] Hutt mercenary market interface connected.");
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

        private static void AddMarketGizmo(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.IsFreeColonist || __instance.Faction != Faction.OfPlayer ||
                !__instance.Spawned || __instance.Map == null || !__instance.Map.IsPlayerHome ||
                Find.Selector.SingleSelectedThing != __instance)
                return;

            __result = AppendMarketGizmo(__result, __instance.Map);
        }

        private static IEnumerable<Gizmo> AppendMarketGizmo(IEnumerable<Gizmo> original, Map map)
        {
            foreach (var gizmo in original) yield return gizmo;
            yield return new Command_Action
            {
                defaultLabel = "Картель Хаттов",
                defaultDesc = "Чёрный рынок и наёмники. Найм доступен при отношениях от -49 до +100.",
                icon = TexCommand.Attack,
                action = () => Find.WindowStack.Add(new HuttMercenaryMarketWindow(map))
            };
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

    internal sealed class HuttMercenaryMarketWindow : Window
    {
        private readonly Map map;
        private Vector2 scroll;

        internal HuttMercenaryMarketWindow(Map map)
        {
            this.map = map;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Math.Min(760, UI.screenWidth - 24), Math.Min(650, UI.screenHeight - 32));

        public override void DoWindowContents(Rect rect)
        {
            Widgets.Label(new Rect(rect.x, rect.y, Math.Max(1, rect.width - 272), 34), "КАРТЕЛЬ ХАТТОВ · ЧЁРНЫЙ РЫНОК");
            if (Widgets.ButtonText(new Rect(rect.xMax - 264, rect.y, 130, 32), "Доска заказов"))
                Find.WindowStack.Add(new HuttBountyBoardWindow(map));
            if (Widgets.ButtonText(new Rect(rect.xMax - 126, rect.y, 126, 32), "Долги"))
                Find.WindowStack.Add(new HuttDebtOfficeWindow(map));
            int goodwill = HuttMercenaryMarket.CartelGoodwill;
            Widgets.Label(new Rect(rect.x, rect.y + 36, rect.width, 28),
                "Отношения: " + goodwill + "   ·   Серебро: " + GalacticGame.Count(map, "Silver"));
            Rect viewport = new Rect(rect.x, rect.y + 72, rect.width, Math.Max(1, rect.height - 106));
            Rect content = new Rect(0, 0, Math.Max(1, viewport.width - 22),
                Math.Max(viewport.height, HuttMercenaryRoster.All.Count * 65f));
            Widgets.BeginScrollView(viewport, ref scroll, content);
            try
            {
                float y = 0;
                foreach (var profile in HuttMercenaryRoster.All)
                {
                    Rect row = new Rect(0, y, content.width, 62);
                    Widgets.DrawLightHighlight(row);
                    Widgets.Label(new Rect(row.x + 8, row.y + 3, row.width * 0.24f, 56),
                        profile.Name + (profile.Elite ? " · ЭЛИТА" : ""));
                    Widgets.Label(new Rect(row.x + row.width * 0.25f, row.y + 3, row.width * 0.37f, 56),
                        profile.Role + "\n" + profile.SignatureEquipment);
                    Widgets.Label(new Rect(row.x + row.width * 0.63f, row.y + 3, row.width * 0.15f, 56), profile.Price + " серебра");
                    string reason = HuttMercenaryMarket.BlockReason(map, profile);
                    Rect button = new Rect(row.x + row.width * 0.79f, row.y + 12, row.width * 0.20f, 32);
                    if (reason == null)
                    {
                        if (Widgets.ButtonText(button, "Нанять"))
                        {
                            if (HuttMercenaryMarket.Hire(map, profile))
                            {
                                Close();
                                return;
                            }
                            else Messages.Message("Найм не удался. Серебро не должно быть списано.", MessageTypeDefOf.RejectInput, false);
                        }
                    }
                    else
                    {
                        GUI.color = Color.gray;
                        Widgets.ButtonText(button, HuttMercenaryMarket.HasBeenRecruited(profile.Id) ? "Нанят" : "Недоступен");
                        GUI.color = Color.white;
                        TooltipHandler.TipRegion(button, reason);
                    }
                    y += 65;
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
            Widgets.Label(new Rect(rect.x, rect.yMax - 32, rect.width, 32),
                "Найм доступен от -49. При -50 и ниже обычные контракты прекращаются.");
        }
    }
}

