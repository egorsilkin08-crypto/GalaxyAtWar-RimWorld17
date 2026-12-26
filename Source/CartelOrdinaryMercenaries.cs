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
        internal int nextOrdinaryMercenary;
        internal int ordinaryMercenariesHired;
    }

    internal sealed class OrdinaryMercenaryProfile
    {
        internal readonly string Id, Label, Description, Weapon, Armor, Helmet;
        internal readonly int Price;
        internal readonly Dictionary<SkillDef, int> Skills;
        internal OrdinaryMercenaryProfile(string id, string label, string description, int price,
            string weapon, string armor, string helmet, Dictionary<SkillDef, int> skills)
        {
            Id = id; Label = label; Description = description; Price = price;
            Weapon = weapon; Armor = armor; Helmet = helmet; Skills = skills;
        }
    }

    [StaticConstructorOnStartup]
    internal static class CartelOrdinaryMercenaries
    {
        internal const int HireCooldown = 300000;

        internal static readonly OrdinaryMercenaryProfile[] Profiles =
        {
            new OrdinaryMercenaryProfile("Guard", "Охранник", "Стрельба 12 · ближний бой 8 · винтовка и усиленная броня.", 2600,
                "SW_BlasterRifle", "SW_FieldArmor", "SW_PilotHelmet", new Dictionary<SkillDef,int>
                { { SkillDefOf.Shooting, 12 }, { SkillDefOf.Melee, 8 } }),
            new OrdinaryMercenaryProfile("Scout", "Разведчик", "Стрельба 10 · животные 8 · компактное оружие и лёгкая экипировка.", 1250,
                "SW_UnderworldScatterPistol", null, "SW_PilotHelmet", new Dictionary<SkillDef,int>
                { { SkillDefOf.Shooting, 10 }, { SkillDefOf.Animals, 8 } }),
            new OrdinaryMercenaryProfile("Medic", "Полевой медик", "Медицина 13 · стрельба 7 · пистолет и бронежилет.", 1750,
                "SW_BlasterPistol", "Apparel_FlakVest", null, new Dictionary<SkillDef,int>
                { { SkillDefOf.Medicine, 13 }, { SkillDefOf.Shooting, 7 } }),
            new OrdinaryMercenaryProfile("Engineer", "Техник", "Ремесло 12 · строительство 10 · карабин и бронежилет.", 2100,
                "SW_PulseCarbine", "Apparel_FlakVest", null, new Dictionary<SkillDef,int>
                { { SkillDefOf.Crafting, 12 }, { SkillDefOf.Construction, 10 }, { SkillDefOf.Shooting, 8 } })
        };

        static CartelOrdinaryMercenaries()
        {
            var target = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            if (target != null) new Harmony("GalaxyAtWar.1_8.CartelOrdinaryMercenaries").Patch(target,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(CartelOrdinaryMercenaries), nameof(Expose))));
        }

        private static void Expose(GalacticGame __instance)
        {
            Scribe_Values.Look(ref __instance.nextOrdinaryMercenary, "swNextOrdinaryMercenary", 0);
            Scribe_Values.Look(ref __instance.ordinaryMercenariesHired, "swOrdinaryMercenariesHired", 0);
        }

        internal static string BlockReason(Map map, OrdinaryMercenaryProfile profile)
        {
            var game = GalacticGame.Get;
            if (game == null || map == null || !map.IsPlayerHome) return "Откройте домашнюю карту.";
            if (!HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill)) return "Найм закрыт при отношениях -50 и ниже.";
            if (GalacticGame.Now < game.nextOrdinaryMercenary) return "До следующего найма " + HuttBountyBoard.DaysLeft(game.nextOrdinaryMercenary) + " дн.";
            if (profile == null || DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_CartelOrdinary" + profile.Id) == null)
                return "Тип наёмника недоступен.";
            foreach (string item in new[] { profile.Weapon, profile.Armor, profile.Helmet })
                if (item != null && DefDatabase<ThingDef>.GetNamedSilentFail(item) == null) return "Предмет экипировки не загружен.";
            return GalacticGame.Count(map, "Silver") >= profile.Price ? null : "Недостаточно серебра на складе.";
        }

        private static Thing MakeEquipment(string id)
        {
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(id);
            if (def == null) return null;
            return ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        }

        internal static bool Hire(Map map, OrdinaryMercenaryProfile profile)
        {
            if (BlockReason(map, profile) != null) return false;
            var game = GalacticGame.Get;
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_CartelOrdinary" + profile.Id);
            if (!CellFinder.TryFindRandomSpawnCellForPawnNear(map.Center, map, out IntVec3 cell, 8)) return false;
            Pawn pawn = null;
            try
            {
                pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer,
                    forceGenerateNewPawn: true, canGeneratePawnRelations: false, mustBeCapableOfViolence: true,
                    developmentalStages: DevelopmentalStage.Adult,
                    validatorPreGear: candidate => profile.Skills.All(skill => candidate.skills?.GetSkill(skill.Key)?.TotallyDisabled == false)));
                if (pawn == null || pawn.skills == null || pawn.equipment == null)
                    throw new InvalidOperationException("Mercenary generation incomplete");
                foreach (var skill in profile.Skills)
                    pawn.skills.GetSkill(skill.Key).Level = skill.Value;
                pawn.equipment.DestroyAllEquipment();
                if (MakeEquipment(profile.Weapon) is not ThingWithComps weapon)
                    throw new InvalidOperationException("Mercenary weapon not available");
                pawn.equipment.AddEquipment(weapon);
                if (pawn.apparel != null)
                    foreach (string id in new[] { profile.Armor, profile.Helmet })
                        if (id != null && MakeEquipment(id) is Apparel apparel)
                            pawn.apparel.Wear(apparel, false);
                GenSpawn.Spawn(pawn, cell, map);
                if (!pawn.Spawned || pawn.Destroyed || !GalacticGame.Pay(map, "Silver", profile.Price))
                {
                    if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                    return false;
                }
            }
            catch (Exception e)
            {
                if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                Log.Warning("[Galaxy at War] Ordinary mercenary hiring failed: " + e.Message);
                return false;
            }
            game.nextOrdinaryMercenary = GalacticGame.Now + HireCooldown;
            game.ordinaryMercenariesHired++;
            GalacticGame.Letter("Наёмник прибыл", pawn.LabelShort + " · " + profile.Label +
                ". Присоединился к колонии на постоянной основе.", map);
            return true;
        }
    }
}
