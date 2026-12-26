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
    // Extends the existing read-only Diagnostics.Run command.
    [StaticConstructorOnStartup]
    internal static class ReleaseDiagnostics
    {
        private static readonly (Type type, string name)[] Required =
        {
            (typeof(ThingDef), "SW_CIS_AssemblyBay"),
            (typeof(JobDef), "SW_CIS_BoardSiege"),
            (typeof(TraderKindDef), "SW_CIS_IndustrialCaravan"),
            (typeof(ResearchTabDef), "SW_CIS_IndustryTab"),
            (typeof(PawnKindDef), "SW_CIS_KindBulwark"),
            (typeof(PawnKindDef), "SW_CIS_KindCommand"),
            (typeof(PawnKindDef), "SW_CIS_KindHeavy"),
            (typeof(PawnKindDef), "SW_CIS_KindLine"),
            (typeof(ThingDef), "SW_CIS_ModuleBulwark"),
            (typeof(ThingDef), "SW_CIS_ModuleCommand"),
            (typeof(ThingDef), "SW_CIS_ModuleHeavy"),
            (typeof(ThingDef), "SW_CIS_ModuleLine"),
            (typeof(ThingDef), "SW_CIS_RaceBulwark"),
            (typeof(ThingDef), "SW_CIS_RaceCommand"),
            (typeof(ThingDef), "SW_CIS_RaceHeavy"),
            (typeof(ThingDef), "SW_CIS_RaceLine"),
            (typeof(RecipeDef), "SW_CIS_RecipeBulwark"),
            (typeof(RecipeDef), "SW_CIS_RecipeCommand"),
            (typeof(RecipeDef), "SW_CIS_RecipeHeavy"),
            (typeof(RecipeDef), "SW_CIS_RecipeLine"),
            (typeof(RecipeDef), "SW_CIS_RecipeSiege"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchBulwark"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchCommand"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchFoundation"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchHeavy"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchLine"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchLogistics"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchRepair"),
            (typeof(ResearchProjectDef), "SW_CIS_ResearchSiege"),
            (typeof(ThingDef), "SW_CIS_SiegeModule"),
            (typeof(ThingDef), "SW_CIS_SiegeVehicle"),
            (typeof(ThinkTreeDef), "SW_CIS_Think"),
            (typeof(TraderKindDef), "SW_CartelContrabandCaravan"),
            (typeof(ThingDef), "SW_CartelEliteImpactRod"),
            (typeof(PawnKindDef), "SW_CartelEliteKindHook"),
            (typeof(PawnKindDef), "SW_CartelEliteKindMedic"),
            (typeof(PawnKindDef), "SW_CartelEliteKindOracle"),
            (typeof(PawnKindDef), "SW_CartelEliteKindProwler"),
            (typeof(PawnKindDef), "SW_CartelEliteKindRam"),
            (typeof(PawnKindDef), "SW_CartelEliteKindRunner"),
            (typeof(PawnKindDef), "SW_CartelEliteKindScope"),
            (typeof(PawnKindDef), "SW_CartelEliteKindShade"),
            (typeof(PawnKindDef), "SW_CartelEliteKindSignal"),
            (typeof(PawnKindDef), "SW_CartelEliteKindTech"),
            (typeof(ThingDef), "SW_CartelEliteMaskHook"),
            (typeof(ThingDef), "SW_CartelEliteMaskMedic"),
            (typeof(ThingDef), "SW_CartelEliteMaskRam"),
            (typeof(ThingDef), "SW_CartelEliteMaskRunner"),
            (typeof(ThingDef), "SW_CartelEliteMaskScope"),
            (typeof(ThingDef), "SW_CartelEliteMaskShade"),
            (typeof(ThingDef), "SW_CartelEliteMaskSignal"),
            (typeof(ThingDef), "SW_CartelEliteMaskTech"),
            (typeof(ThingDef), "SW_CartelEliteRaceOracle"),
            (typeof(ThingDef), "SW_CartelEliteRaceProwler"),
            (typeof(ThingDef), "SW_CartelFlashPulse"),
            (typeof(ThingDef), "SW_CartelGearCache"),
            (typeof(ThingDef), "SW_CartelGearDocuments"),
            (typeof(ThingDef), "SW_CartelGearFlashLauncher"),
            (typeof(ThingDef), "SW_CartelGearHeavyPistol"),
            (typeof(ThingDef), "SW_CartelGearHelmet"),
            (typeof(ThingDef), "SW_CartelGearMedkit"),
            (typeof(ThingDef), "SW_CartelGearPulseMine"),
            (typeof(ThingDef), "SW_CartelGearRifle"),
            (typeof(ThingDef), "SW_CartelGearVest"),
            (typeof(HediffDef), "SW_CartelHunterFocus"),
            (typeof(PawnKindDef), "SW_CartelOrdinaryEngineer"),
            (typeof(PawnKindDef), "SW_CartelOrdinaryGuard"),
            (typeof(PawnKindDef), "SW_CartelOrdinaryMedic"),
            (typeof(PawnKindDef), "SW_CartelOrdinaryScout"),
            (typeof(RecipeDef), "SW_CartelRecipeDocuments"),
            (typeof(RecipeDef), "SW_CartelRecipeFlashLauncher"),
            (typeof(RecipeDef), "SW_CartelRecipeHeavyPistol"),
            (typeof(RecipeDef), "SW_CartelRecipeHelmet"),
            (typeof(RecipeDef), "SW_CartelRecipeMedkit"),
            (typeof(RecipeDef), "SW_CartelRecipeRecovery"),
            (typeof(RecipeDef), "SW_CartelRecipeRifle"),
            (typeof(RecipeDef), "SW_CartelRecipeTonic"),
            (typeof(RecipeDef), "SW_CartelRecipeVest"),
            (typeof(FactionDef), "SW_FactionCIS"),
            (typeof(FactionDef), "SW_FactionSyndicate"),
            (typeof(ResearchProjectDef), "SW_HuttCartelArmor"),
            (typeof(ResearchProjectDef), "SW_HuttCartelBlackMarket"),
            (typeof(ResearchProjectDef), "SW_HuttCartelDisguise"),
            (typeof(ResearchProjectDef), "SW_HuttCartelExplosives"),
            (typeof(ResearchProjectDef), "SW_HuttCartelInfrastructure"),
            (typeof(ResearchProjectDef), "SW_HuttCartelMedicine"),
            (typeof(ResearchProjectDef), "SW_HuttCartelWeapons"),
            (typeof(ThingDef), "SW_UnderworldCipher"),
            (typeof(RecipeDef), "SW_UnderworldGrenades"),
            (typeof(RecipeDef), "SW_UnderworldHelmet"),
            (typeof(RecipeDef), "SW_UnderworldMakeCipher"),
            (typeof(RecipeDef), "SW_UnderworldMakeMarksman"),
            (typeof(RecipeDef), "SW_UnderworldMakeScatterPistol"),
            (typeof(ThingDef), "SW_UnderworldMarksman"),
            (typeof(RecipeDef), "SW_UnderworldMedicine"),
            (typeof(RecipeDef), "SW_UnderworldSalvage"),
            (typeof(ThingDef), "SW_UnderworldScatterPistol"),
            (typeof(RecipeDef), "SW_UnderworldSmoke"),
            (typeof(ThingDef), "SW_UnderworldWorkshop"),
        };
        private static readonly string[] Art =
        {
            "SWGAW/CIS/AssemblyBay",
            "SWGAW/CIS/Bulwark_east",
            "SWGAW/CIS/Bulwark_north",
            "SWGAW/CIS/Bulwark_south",
            "SWGAW/CIS/Bulwark_west",
            "SWGAW/CIS/Command_east",
            "SWGAW/CIS/Command_north",
            "SWGAW/CIS/Command_south",
            "SWGAW/CIS/Command_west",
            "SWGAW/CIS/Heavy_east",
            "SWGAW/CIS/Heavy_north",
            "SWGAW/CIS/Heavy_south",
            "SWGAW/CIS/Heavy_west",
            "SWGAW/CIS/Insignia",
            "SWGAW/CIS/Line_east",
            "SWGAW/CIS/Line_north",
            "SWGAW/CIS/Line_south",
            "SWGAW/CIS/Line_west",
            "SWGAW/CIS/ModuleBulwark",
            "SWGAW/CIS/ModuleCommand",
            "SWGAW/CIS/ModuleHeavy",
            "SWGAW/CIS/ModuleLine",
            "SWGAW/CIS/SiegeModule",
            "SWGAW/CIS/SiegeVehicle",
            "SWGAW/CartelGear/Cache",
            "SWGAW/CartelGear/Documents",
            "SWGAW/CartelGear/EliteHook",
            "SWGAW/CartelGear/EliteHook_east",
            "SWGAW/CartelGear/EliteHook_north",
            "SWGAW/CartelGear/EliteHook_south",
            "SWGAW/CartelGear/EliteImpactRod",
            "SWGAW/CartelGear/EliteMedic",
            "SWGAW/CartelGear/EliteMedic_east",
            "SWGAW/CartelGear/EliteMedic_north",
            "SWGAW/CartelGear/EliteMedic_south",
            "SWGAW/CartelGear/EliteOracle_east",
            "SWGAW/CartelGear/EliteOracle_north",
            "SWGAW/CartelGear/EliteOracle_south",
            "SWGAW/CartelGear/EliteOracle_west",
            "SWGAW/CartelGear/EliteProwler_east",
            "SWGAW/CartelGear/EliteProwler_north",
            "SWGAW/CartelGear/EliteProwler_south",
            "SWGAW/CartelGear/EliteProwler_west",
            "SWGAW/CartelGear/EliteRam",
            "SWGAW/CartelGear/EliteRam_east",
            "SWGAW/CartelGear/EliteRam_north",
            "SWGAW/CartelGear/EliteRam_south",
            "SWGAW/CartelGear/EliteRunner",
            "SWGAW/CartelGear/EliteRunner_east",
            "SWGAW/CartelGear/EliteRunner_north",
            "SWGAW/CartelGear/EliteRunner_south",
            "SWGAW/CartelGear/EliteScope",
            "SWGAW/CartelGear/EliteScope_east",
            "SWGAW/CartelGear/EliteScope_north",
            "SWGAW/CartelGear/EliteScope_south",
            "SWGAW/CartelGear/EliteShade",
            "SWGAW/CartelGear/EliteShade_east",
            "SWGAW/CartelGear/EliteShade_north",
            "SWGAW/CartelGear/EliteShade_south",
            "SWGAW/CartelGear/EliteSignal",
            "SWGAW/CartelGear/EliteSignal_east",
            "SWGAW/CartelGear/EliteSignal_north",
            "SWGAW/CartelGear/EliteSignal_south",
            "SWGAW/CartelGear/EliteTech",
            "SWGAW/CartelGear/EliteTech_east",
            "SWGAW/CartelGear/EliteTech_north",
            "SWGAW/CartelGear/EliteTech_south",
            "SWGAW/CartelGear/FlashLauncher",
            "SWGAW/CartelGear/FlashPulse",
            "SWGAW/CartelGear/HeavyPistol",
            "SWGAW/CartelGear/Helmet",
            "SWGAW/CartelGear/Helmet_east",
            "SWGAW/CartelGear/Helmet_north",
            "SWGAW/CartelGear/Helmet_south",
            "SWGAW/CartelGear/Medkit",
            "SWGAW/CartelGear/PulseMine",
            "SWGAW/CartelGear/Rifle",
            "SWGAW/CartelGear/Vest",
            "SWGAW/CartelGear/Vest_Child_east",
            "SWGAW/CartelGear/Vest_Child_north",
            "SWGAW/CartelGear/Vest_Child_south",
            "SWGAW/CartelGear/Vest_Fat_east",
            "SWGAW/CartelGear/Vest_Fat_north",
            "SWGAW/CartelGear/Vest_Fat_south",
            "SWGAW/CartelGear/Vest_Female_east",
            "SWGAW/CartelGear/Vest_Female_north",
            "SWGAW/CartelGear/Vest_Female_south",
            "SWGAW/CartelGear/Vest_Hulk_east",
            "SWGAW/CartelGear/Vest_Hulk_north",
            "SWGAW/CartelGear/Vest_Hulk_south",
            "SWGAW/CartelGear/Vest_Male_east",
            "SWGAW/CartelGear/Vest_Male_north",
            "SWGAW/CartelGear/Vest_Male_south",
            "SWGAW/CartelGear/Vest_Thin_east",
            "SWGAW/CartelGear/Vest_Thin_north",
            "SWGAW/CartelGear/Vest_Thin_south",
            "SWGAW/Underworld/Cipher",
            "SWGAW/Underworld/Marksman",
            "SWGAW/Underworld/ScatterPistol",
            "SWGAW/Underworld/Workshop",
        };
        static ReleaseDiagnostics()
        {
            var method=AccessTools.Method(typeof(Diagnostics),nameof(Diagnostics.Run),new[]{typeof(bool)});
            if(method!=null)
                new Harmony("GalaxyAtWar.1_8.ReleaseDiagnostics").Patch(method,
                    postfix:new HarmonyMethod(AccessTools.Method(typeof(ReleaseDiagnostics),nameof(AfterRun))));
        }
        private static void AfterRun(bool includeTextures, ref string __result)
        {
            var issues=new List<string>();
            foreach(var requirement in Required)
            {
                try
                {
                    var def=GenDefDatabase.GetDef(requirement.type,requirement.name,false);
                    if(def==null || !ModContent.Own(def)) {issues.Add("Не найдено: "+requirement.name);continue;}
                    if(def is RecipeDef recipe && (recipe.products==null || recipe.products.Count==0))
                        issues.Add("Нет результата рецепта: "+requirement.name);
                    if(def is PawnKindDef pawn && pawn.race==null)issues.Add("Не указан вид: "+requirement.name);
                }
                catch(Exception ex){issues.Add(requirement.name+": "+ex.GetType().Name);}
            }
            if(includeTextures)
                foreach(var path in Art)
                    if(ContentFinder<Texture2D>.Get(path,false)==null)issues.Add("Текстура 1.8: "+path);
            foreach(string id in new[]{"SW_FactionCIS","SW_FactionSyndicate"})
            {
                var f=Find.FactionManager?.AllFactionsVisible.FirstOrDefault(x=>x.def?.defName==id&&!x.defeated);
                if(f!=null && ((f.PlayerGoodwill<=-50)!=f.HostileTo(Faction.OfPlayer)))
                    issues.Add("Несогласованная дипломатия: "+id);
            }
            if(Find.CurrentMap is Map map)
            {
                var tankDef=DefDatabase<ThingDef>.GetNamedSilentFail(CisSiegeVehicle.VehicleId);
                if(tankDef!=null)
                {
                    if(tankDef.size!=new IntVec2(2,2) || tankDef.passability!=Traversability.Impassable || tankDef.thingClass!=typeof(CisSiegeVehicle))
                        issues.Add("Неверное определение габаритов Вал-12");
                    foreach(var tank in map.listerThings.ThingsOfDef(tankDef).OfType<CisSiegeVehicle>())
                        if(GenAdj.OccupiedRect(tank.Position,tank.Rotation,tank.def.size).Any(cell=>!cell.InBounds(map)||!cell.GetThingList(map).Contains(tank)))
                            issues.Add("Неверная регистрация клеток Вал-12: "+tank.ThingID);
                }
            }
            var g=GalacticGame.Get;
            if(g!=null)
            {
                if(g.cartelEliteUsed!=null && g.cartelEliteUsed.Count!=g.cartelEliteUsed.Distinct().Count())
                    issues.Add("Дубли идентификаторов элитных охотников");
                if(g.huttBountyState==1 && ((g.huttBountyKind==2&&g.huttBountyOutpost==null)||(g.huttBountyKind!=2&&g.huttBountyTarget==null)))
                    issues.Add("У действующего заказа отсутствует цель");
            }
            string summary="Проверка 1.8 RC1: "+Required.Length+" определений, "+(includeTextures?Art.Length:0)+" текстур, замечаний: "+issues.Count+".";
            if(issues.Count==0)Log.Message("[Galaxy at War] "+summary);
            else Log.Warning("[Galaxy at War] "+summary+"\n"+string.Join("\n",issues));
            __result=__result.Replace("Галактика 1.7.0","Галактика 1.8.0 RC1")+"\n\n"+summary+
                "\n"+string.Join("\n",issues.Take(8))+"\nПроверка ресурсов и состояния, не симуляция игровых действий. Полный список в Player.log.";
        }
    }
}
