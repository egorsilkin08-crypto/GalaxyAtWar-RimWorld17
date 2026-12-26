using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal int nextCisRaid, nextCisSupply;
        internal bool cisSupplyRewardPending;

        internal bool DeliverCisSupply(Map map)
        {
            if (!cisSupplyRewardPending || map == null || !map.IsPlayerHome) return false;
            var silver = DefDatabase<ThingDef>.GetNamedSilentFail("Silver");
            if (silver == null || silver.stackLimit < CisFactionSystems.SupplyReward) return false;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 12f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) ||
                    cell.GetThingList(map).Any(t => t.def.category == ThingCategory.Item)) continue;
                Thing payment = ThingMaker.MakeThing(silver);
                payment.stackCount = CisFactionSystems.SupplyReward;
                if (!GenPlace.TryPlaceThing(payment, cell, map, ThingPlaceMode.Direct))
                {
                    if (!payment.Destroyed) payment.Destroy(DestroyMode.Vanish);
                    continue;
                }
                cisSupplyRewardPending = false;
                return true;
            }
            return false;
        }
    }

    internal sealed class CisModuleProfile
    {
        internal readonly string Name, Kind, Module, Research, Role;
        internal CisModuleProfile(string name, string id, string role)
        {
            Name = name; Kind = "SW_CIS_Kind" + id; Module = "SW_CIS_Module" + id;
            Research = "SW_CIS_Research" + id; Role = role;
        }
    }

    [StaticConstructorOnStartup]
    internal static class CisFactionSystems
    {
        internal const string FactionId = "SW_FactionCIS";
        internal const string ResearchPrefix = "SW_CIS_Research";
        internal const int SupplyReward = 420;
        private const int Day = 60000;
        internal static readonly CisModuleProfile[] Profiles = {
            new CisModuleProfile("Л-4 «Искра»", "Line", "Лёгкий · 8 урона · 13 клеток"),
            new CisModuleProfile("Т-8 «Бастион»", "Heavy", "Тяжёлый · 19 урона · 15 клеток"),
            new CisModuleProfile("Щ-6 «Купол»", "Bulwark", "Барьер 60 · двойной импульс · 11 клеток"),
            new CisModuleProfile("К-2 «Орион»", "Command", "Координатор · усиление союзных дроидов в 8 клетках")
        };

        static CisFactionSystems()
        {
            var h = new Harmony("GalaxyAtWar.1_8.CisFactionSystems");
            Patch(h, typeof(GalacticGame), nameof(GalacticGame.ExposeData), nameof(Expose), true);
            Patch(h, typeof(GalacticGame), nameof(GalacticGame.GameComponentTick), nameof(Tick), false);
            Patch(h, typeof(ResearchManager), "AddProgress", nameof(ResearchGate), true);
            Patch(h, typeof(Pawn), nameof(Pawn.GetGizmos), nameof(AddConsole), false);
        }

        private static void Patch(Harmony h, Type type, string targetName, string hook, bool before)
        {
            var target = AccessTools.Method(type, targetName);
            if (target == null)
            {
                Log.Warning("[Galaxy at War] CIS hook unavailable: " + targetName);
                return;
            }
            var method = new HarmonyMethod(AccessTools.Method(typeof(CisFactionSystems), hook));
            try
            {
                if (before) h.Patch(target, prefix: method);
                else h.Patch(target, postfix: method);
            }
            catch (Exception e) { Log.Warning("[Galaxy at War] CIS hook failed: " + targetName + " " + e.Message); }
        }

        private static void Expose(GalacticGame __instance)
        {
            Scribe_Values.Look(ref __instance.nextCisRaid, "swNextCisRaid", 0);
            Scribe_Values.Look(ref __instance.nextCisSupply, "swNextCisSupply", 0);
            Scribe_Values.Look(ref __instance.cisSupplyRewardPending, "swCisSupplyRewardPending", false);
        }
        internal static Faction CisFaction => Find.FactionManager?.AllFactionsVisible?.FirstOrDefault(f =>
            f != null && !f.defeated && f.def?.defName == FactionId && ModContent.Own(f.def));
        internal static bool ResearchAccess(int goodwill) => goodwill >= 20;
        internal static bool TradeAccess(int goodwill) => goodwill >= -49;
        internal static bool RaidAccess(int goodwill) => goodwill <= -50;

        private static bool ResearchGate(object[] __args)
        {
            var project = __args?.OfType<ResearchProjectDef>().FirstOrDefault();
            if (project == null || !project.defName.StartsWith(ResearchPrefix, StringComparison.Ordinal))
                return true;
            Faction cis = CisFaction;
            // Disallow progress only; never erase already completed research or accumulated points.
            return cis != null && ResearchAccess(cis.PlayerGoodwill);
        }

        private static void Tick(GalacticGame __instance)
        {
            if (GalacticGame.Now % 250 != 0) return;
            int now = GalacticGame.Now;
            Faction faction = CisFaction;
            Map home = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome);
            if (faction == null || home == null) return;
            if (__instance.nextCisRaid <= 0)
            {
                __instance.nextCisRaid = now + 20 * Day;
                return;
            }
            if (now < __instance.nextCisRaid) return;
            if (!RaidAccess(faction.PlayerGoodwill) || !faction.HostileTo(Faction.OfPlayer) ||
                now < 15 * Day || home.mapPawns.FreeColonistsCount < 3)
            {
                __instance.nextCisRaid = now + 5 * Day;
                return;
            }
            // No overlapping dedicated raids on a colony already hosting active hostile CIS machines.
            if (home.mapPawns.AllPawnsSpawned.OfType<CisDroid>().Any(d => !d.Dead && d.Faction == faction))
            {
                __instance.nextCisRaid = now + 8 * Day;
                return;
            }
            var parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, home);
            if (parms.points < 75f)
            {
                __instance.nextCisRaid = now + 8 * Day;
                return;
            }
            float wealth = home.wealthWatcher?.WealthTotal ?? 0f;
            int days = now / Day;
            float cap = days < 45 ? 400f : days < 120 ? 700f : days < 240 ? 1000f : 1400f;
            float points = Math.Min(parms.points, Math.Min(cap, Math.Max(100f, wealth * .025f)));
            parms.points = points;
            parms.faction = faction;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            bool launched = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
            __instance.nextCisRaid = now + (launched ? Rand.RangeInclusive(24, 36) : Rand.RangeInclusive(8, 12)) * Day;
        }

        internal static int UnitLimit => GalacticGame.HasResearch("SW_CIS_ResearchLogistics") ? 12 : 6;
        internal static int UnitCount(Map map) => map == null ? 0 : map.mapPawns.AllPawnsSpawned.OfType<CisDroid>()
            .Count(p => !p.Dead && !p.Destroyed && p.Faction == Faction.OfPlayer);

        internal static string DeployReason(Pawn colonist, CisModuleProfile profile)
        {
            if (colonist == null || !GalacticGame.Active(colonist) || !colonist.Map.IsPlayerHome)
                return "Нужен свободный дееспособный поселенец на домашней карте.";
            if (profile == null || !GalacticGame.HasResearch(profile.Research))
                return "Технология ещё не изучена.";
            if (UnitCount(colonist.Map) >= UnitLimit) return "Достигнут лимит дроидов на карте.";
            if (GalacticGame.Count(colonist.Map, profile.Module) < 1) return "Нет готового модуля на складе.";
            if (DefDatabase<PawnKindDef>.GetNamedSilentFail(profile.Kind)?.race?.thingClass != typeof(CisDroid))
                return "Механическое шасси не загружено.";
            return null;
        }

        internal static bool Deploy(Pawn colonist, CisModuleProfile profile)
        {
            if (DeployReason(colonist, profile) != null) return false;
            Map map = colonist.Map;
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(profile.Kind);
            if (!CellFinder.TryFindRandomCellNear(colonist.Position, map, 5,
                c => c.Standable(map) && !c.Fogged(map) && c.GetFirstPawn(map) == null &&
                    colonist.CanReach(c, PathEndMode.OnCell, Danger.Some), out IntVec3 cell)) return false;
            Pawn generated = null;
            try
            {
                generated = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer,
                    forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                    developmentalStages: DevelopmentalStage.Adult));
                if (generated is not CisDroid droid)
                    throw new InvalidOperationException("Unexpected pawn class");
                GenSpawn.Spawn(droid, cell, map, Rot4.South);
                if (!droid.Spawned || droid.Destroyed || !GalacticGame.Pay(map, profile.Module, 1))
                {
                    if (!droid.Destroyed) droid.Destroy(DestroyMode.Vanish);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                if (generated != null && !generated.Destroyed) generated.Destroy(DestroyMode.Vanish);
                Log.Warning("[Galaxy at War] CIS deployment failed: " + e.Message);
                return false;
            }
        }

        internal static string SupplyReason(GalacticGame game, Map map)
        {
            Faction cis = CisFaction;
            if (game == null || map == null || !map.IsPlayerHome) return "Нужна домашняя карта.";
            if (game.cisSupplyRewardPending) return "Сначала заберите предыдущую награду.";
            if (cis == null || !TradeAccess(cis.PlayerGoodwill)) return "Торговая связь недоступна при отношениях -50 и ниже.";
            if (GalacticGame.Now < game.nextCisSupply) return "Следующий заказ через " + HuttBountyBoard.DaysLeft(game.nextCisSupply) + " дн.";
            if (GalacticGame.Count(map, "SW_Durasteel") < 10 || GalacticGame.Count(map, "SW_ElectronicParts") < 2)
                return "Нужно 10 дюрастали и 2 микросхемы на складе.";
            return null;
        }

        internal static bool Supply(GalacticGame game, Map map)
        {
            if (SupplyReason(game, map) != null) return false;
            Faction faction = CisFaction;
            if (faction == null || !GalacticGame.Consume(map, new Dictionary<string, int> { { "SW_Durasteel", 10 }, { "SW_ElectronicParts", 2 } }))
                return false;
            game.nextCisSupply = GalacticGame.Now + 12 * Day;
            game.cisSupplyRewardPending = true;
            int up = Math.Min(8, 100 - faction.PlayerGoodwill);
            if (up > 0 && faction.CanChangeGoodwillFor(Faction.OfPlayer, up))
                faction.TryAffectGoodwillWith(Faction.OfPlayer, up, true, true);
            game.DeliverCisSupply(map);
            return true;
        }

        private static void AddConsole(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.IsFreeColonist || __instance.Faction != Faction.OfPlayer ||
                !__instance.Spawned || !__instance.Map.IsPlayerHome || Find.Selector.SingleSelectedThing != __instance ||
                (CisFaction == null && !GalacticGame.HasResearch("SW_CIS_ResearchFoundation"))) return;
            __result = Append(__result, __instance);
        }
        private static IEnumerable<Gizmo> Append(IEnumerable<Gizmo> original, Pawn colonist)
        {
            if (original != null) foreach (var item in original) yield return item;
            yield return new Command_Action { defaultLabel = "Промышленность КНС", defaultDesc = "Производство, развёртывание и промышленные контракты.",
                icon = ContentFinder<Texture2D>.Get("SWGAW/CIS/Insignia", false) ?? TexCommand.Attack,
                groupable = false, action = () => Find.WindowStack.Add(new CisConsoleWindow(colonist)) };
        }
    }

    internal sealed class CisConsoleWindow : Window
    {
        private readonly Pawn colonist;
        private Vector2 scroll;
        internal CisConsoleWindow(Pawn colonist)
        {
            this.colonist = colonist;
            doCloseX = true; closeOnClickedOutside = true; absorbInputAroundWindow = true; forcePause = true;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(730, UI.screenWidth - 24),
            Math.Min(650, UI.screenHeight - 32));

        public override void DoWindowContents(Rect rect)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 32), "ПРОМЫШЛЕННОСТЬ КНС");
            Map map = colonist?.Map;
            if (map == null || !map.IsPlayerHome)
            {
                Widgets.Label(new Rect(rect.x, rect.y + 40, rect.width, 60), "Нужна домашняя карта колонии.");
                return;
            }
            Faction cis = CisFactionSystems.CisFaction;
            bool access = cis != null && CisFactionSystems.ResearchAccess(cis.PlayerGoodwill);
            Widgets.Label(new Rect(rect.x, rect.y + 36, rect.width, 62),
                "Отношения: " + (cis == null ? "фракции нет в мире" : cis.PlayerGoodwill.ToString()) +
                " · Исследования: " + (access ? "доступны" : "пауза до +20") +
                "\nМеханические юниты на карте: " + CisFactionSystems.UnitCount(map) + "/" + CisFactionSystems.UnitLimit);
            Rect viewport = new Rect(rect.x, rect.y + 100, rect.width, Math.Max(1, rect.height - 104));
            Rect content = new Rect(0, 0, Math.Max(1, viewport.width - 22), Math.Max(viewport.height, 435));
            Widgets.BeginScrollView(viewport, ref scroll, content);
            try
            {
                float y = 0;
                foreach (var profile in CisFactionSystems.Profiles)
                {
                    Rect row = new Rect(0, y, content.width, 65);
                    Widgets.DrawLightHighlight(row);
                    Widgets.Label(new Rect(8, y + 4, row.width * .71f, 55),
                        profile.Name + " · модулей: " + GalacticGame.Count(map, profile.Module) + "\n" + profile.Role);
                    string reason = CisFactionSystems.DeployReason(colonist, profile);
                    Rect button = new Rect(row.width * .73f, y + 12, row.width * .26f, 38);
                    if (reason == null)
                    {
                        if (Widgets.ButtonText(button, "Развернуть") && !CisFactionSystems.Deploy(colonist, profile))
                            GalacticGame.Notice("Развёртывание не удалось. Проверьте свободную клетку и модуль.");
                    }
                    else
                    {
                        Widgets.Label(button, "Недоступно");
                        TooltipHandler.TipRegion(button, reason);
                    }
                    y += 69;
                }
                var game = GalacticGame.Get;
                Widgets.Label(new Rect(0, y + 5, content.width, 45),
                    "Промышленный заказ: 10 дюрастали + 2 микросхемы → 420 серебра и до +8 отношений. Интервал 12 дней.");
                if (game?.cisSupplyRewardPending == true)
                {
                    if (Widgets.ButtonText(new Rect(0, y + 60, content.width, 38), "Забрать ожидающую выплату") &&
                        !game.DeliverCisSupply(map)) GalacticGame.Notice("Нет подходящего места для награды.");
                }
                else
                {
                    string reason = CisFactionSystems.SupplyReason(game, map);
                    if (reason == null)
                    {
                        if (Widgets.ButtonText(new Rect(0, y + 60, content.width, 38), "Выполнить заказ"))
                            CisFactionSystems.Supply(game, map);
                    }
                    else Widgets.Label(new Rect(0, y + 60, content.width, 64), reason);
                }
            }
            finally { Widgets.EndScrollView(); }
        }
    }
}
