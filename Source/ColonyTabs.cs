using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    internal enum ColonyPage { Heroes, Loyalty, Expedition, Companions, Reports, Droids, Diplomacy, Contracts }

    // Add commands to existing windows without replacing their selection, tables or search controls.
    [StaticConstructorOnStartup]
    internal static class ColonyTabs
    {
        private const float Row = 44f;
        private static Texture2D droidIcon;
        static ColonyTabs()
        {
            var harmony = new Harmony("OpenAI.StarWarsGalaxyAtWar.ColonyTabs");
            foreach (var type in new[] { typeof(MainTabWindow_Factions), typeof(MainTabWindow_History), typeof(MainTabWindow_Quests) })
                Compatibility.Attach(harmony, type, "DoWindowContents", new[] { typeof(Rect) }, typeof(ColonyTabs), nameof(Bar), true);
            if (Compatibility.Attach(harmony, typeof(MainTabWindow_PawnTable), "get_ExtraBottomSpace", Type.EmptyTypes, typeof(ColonyTabs), nameof(AnimalsSpace), false))
                animalsEnabled = Compatibility.Attach(harmony, typeof(MainTabWindow_Animals), "DoWindowContents", new[] { typeof(Rect) }, typeof(ColonyTabs), nameof(Bar), true);
        }

        private static readonly bool animalsEnabled;
        private static void AnimalsSpace(MainTabWindow_PawnTable __instance, ref float __result)
        {
            if (animalsEnabled && __instance is MainTabWindow_Animals && GalacticGame.Get != null) __result += Row;
        }
        private static void Bar(MainTabWindow __instance, ref Rect __0)
        {
            var g = GalacticGame.Get;
            if (g == null || __0.width < 180 || __0.height < Row) return;
            Rect row = new Rect(__0.x, __0.yMax - Row + 5, __0.width, 34);
            if (__instance is MainTabWindow_Animals)
            {
                Button(row, ColonyPage.Companions, "Ездовые спутники", "Выбрать всадника, назначить или отпустить животное, заказать питомца.");
                return;
            }
            if (__0.height < 160) return;
            __0.height -= Row;
            if (__instance is MainTabWindow_Factions)
            {
                if (row.width < 375)
                {
                    if (Widgets.ButtonText(row, "Галактика"))
                        Find.WindowStack.Add(new FloatMenu(new System.Collections.Generic.List<FloatMenuOption> {
                            new FloatMenuOption("Дипломатия галактики",()=>Find.WindowStack.Add(new ColonyDialog(ColonyPage.Diplomacy))),
                            new FloatMenuOption("Контракты",()=>Find.WindowStack.Add(new ColonyDialog(ColonyPage.Contracts)))
                        }));
                    return;
                }
                float half = (row.width - 6) / 2f;
                var left = new Rect(row.x, row.y, half, row.height);
                var right = new Rect(row.x + half + 6, row.y, half, row.height);
                Button(left, ColonyPage.Diplomacy, g.EnvoyAvailable ? "Дипломатия · Ультиматум" : "Дипломатия галактики", "Переговоры, подарки, долговые обязательства и ответ на ультиматум.");
                Button(right, ColonyPage.Contracts, g.activeContract == null && g.huttBountyState == 0 && !g.cisSupplyRewardPending ? "Контракты" : "Контракт · активен", "Запросы фракций, заказы картеля и поставки КНС.");
                return;
            }
            if (__instance is MainTabWindow_History)
            {
                Button(row, ColonyPage.Reports, "Донесения · " + g.reportArchive.Count, "Прочитать последние донесения и узнать срок следующей доставки.");
                return;
            }
            if (row.width < 375)
            {
                if (Widgets.ButtonText(row, "Галактические задания"))
                    Find.WindowStack.Add(new FloatMenu(new System.Collections.Generic.List<FloatMenuOption> {
                        new FloatMenuOption("Вербовка",()=>Find.WindowStack.Add(new ColonyDialog(ColonyPage.Heroes))),
                        new FloatMenuOption("Лояльность",()=>Find.WindowStack.Add(new ColonyDialog(ColonyPage.Loyalty))),
                        new FloatMenuOption("Экспедиции",()=>Find.WindowStack.Add(new ColonyDialog(ColonyPage.Expedition)))
                    }));
                return;
            }
            int risks = g.states.Count(s => s != null && s.loyaltyDue > 0 && s.pawn != null && !s.pawn.Dead && s.pawn.Faction == Faction.OfPlayer);
            float slot = Math.Min(row.width / 3, 218);
            row.width = slot - 5;
            Button(row, ColonyPage.Heroes, "Вербовка · " + g.offers.Count, "Герои, штурмовики и наёмники: стоимость и условия найма.");
            row.x += slot;
            Button(row, ColonyPage.Loyalty, "Лояльность · " + risks, "Предупреждения об уходе героев и помощь с лояльностью.");
            row.x += slot;
            Button(row, ColonyPage.Expedition, "Экспедиции", "Выбрать руководителя и отправить экспедицию за артефактами.");
        }
        private static void Button(Rect r, ColonyPage page, string label, string tip)
        {
            r.width = Math.Min(264, r.width);
            Color accent = page == ColonyPage.Diplomacy ? Panel.Amber
                : page == ColonyPage.Reports ? Panel.Aqua
                : page == ColonyPage.Droids ? Panel.Good
                : page == ColonyPage.Loyalty ? Panel.Warning
                : page == ColonyPage.Contracts ? Panel.Amber : Panel.LightSide;
            Widgets.DrawBoxSolid(r, Panel.Card);
            Widgets.DrawHighlightIfMouseover(r);
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, 3, r.height), accent);
            TooltipHandler.TipRegion(r, tip);
            if (Widgets.ButtonInvisible(r))
                Find.WindowStack.Add(new ColonyDialog(page));
            Panel.Label(r.ContractedBy(7), label, accent, TextAnchor.MiddleCenter);
        }
        internal static Gizmo Droids(Pawn owner, int count)
        {
            return new Command_Action
            {
                groupable = false,
                icon = droidIcon ??= ContentFinder<Texture2D>.Get("SWGAW/Resources/ResearchDroid", false) ?? TexCommand.Attack,
                defaultLabel = "Дроиды " + count + "/3",
                defaultDesc = "Дроиды · " + owner.LabelShort + "\nРазвёртывание личных и боевых дроидов КНС из модулей.",
                action = () =>
                {
                    if (GalacticGame.Active(owner) && !owner.Drafted && owner.Map == Find.CurrentMap)
                        Find.WindowStack.Add(new ColonyDialog(ColonyPage.Droids, owner));
                }
            };
        }
    }
}
