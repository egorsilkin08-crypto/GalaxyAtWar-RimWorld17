using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        internal List<string> cartelEliteUsed = new List<string>();
        internal int nextCartelEliteHire;
    }
    internal sealed class CartelEliteProfile
    {
        internal readonly string Id, Name, Detail, Weapon, Helmet;
        internal readonly int Price, Shooting, Melee, Power;
        internal readonly bool Mechanical;
        internal readonly Dictionary<SkillDef,int> ExtraSkills;
        internal CartelEliteProfile(string id, string name, string detail, string weapon, string helmet, int price, int shooting, int melee, int power, bool mechanical = false, Dictionary<SkillDef,int> extra = null)
        { Id=id; Name=name; Detail=detail; Weapon=weapon; Helmet=helmet; Price=price; Shooting=shooting; Melee=melee; Power=power;
            Mechanical=mechanical; ExtraSkills=extra ?? new Dictionary<SkillDef,int>(); }
    }
    // Original individual hunters, a separate roster from the still-locked named references.
    [StaticConstructorOnStartup]
    internal static class CartelEliteMercenaries
    {
        internal static readonly CartelEliteProfile[] All =
        {
            new CartelEliteProfile("Ram", "Грант Орик «Таран»", "Тяжёлый штурмовик · стрельба 15 · ближний бой 13 · усиленная маска и импульсный карабин.",
                "SW_CartelGearRifle", "SW_CartelEliteMaskRam", 7800, 15, 13, 150),
            new CartelEliteProfile("Signal", "Вела Нок «Сигнал»", "Подавление · стрельба 14 · ближний бой 8 · особая маска и пускатель оглушающих импульсов.",
                "SW_CartelGearFlashLauncher", "SW_CartelEliteMaskSignal", 6600, 14, 8, 140),
            new CartelEliteProfile("Scope", "Тесс Аркен «Дальний взгляд»", "Дальний бой · стрельба 18 · ближний бой 5 · оптический визор и точная винтовка.",
                "SW_UnderworldMarksman", "SW_CartelEliteMaskScope", 9200, 18, 5, 180),
            new CartelEliteProfile("Runner", "Рута Мерс «Стрела»", "Подвижный стрелок · стрельба 14 · отдельный лёгкий шлем ускоряет движение и уклонение.",
                "SW_CartelGearHeavyPistol", "SW_CartelEliteMaskRunner", 5900, 14, 10, 130),
            new CartelEliteProfile("Hook", "Савор Дрей «Крюк»", "Ближний бой 18 · усилённый ударный жезл (тупой урон) · прочная лицевая защита. Захват живым не гарантирован.",
                "SW_CartelEliteImpactRod", "SW_CartelEliteMaskHook", 6300, 5, 18, 145),
            new CartelEliteProfile("Medic", "Жанна Терн «Пластырь»", "Полевой медик · медицина 17 · стрельба 10 · работает штатными медицинскими заданиями.",
                "SW_BlasterPistol", "SW_CartelEliteMaskMedic", 6200, 10, 8, 125,
                extra:new Dictionary<SkillDef,int>{{SkillDefOf.Medicine,17}}),
            new CartelEliteProfile("Tech", "Нив Кас «Провод»", "Техник · ремесло 16 · строительство 14 · стрельба 11 · работает штатными заданиями колонии.",
                "SW_PulseCarbine", "SW_CartelEliteMaskTech", 6500, 11, 9, 135,
                extra:new Dictionary<SkillDef,int>{{SkillDefOf.Crafting,16},{SkillDefOf.Construction,14}}),
            new CartelEliteProfile("Shade", "Альдо Мирр «Сумрак»", "Разведчик · стрельба 13 · животные 12 · лёгкая маска повышает скорость и уклонение, не делает невидимым.",
                "SW_UnderworldScatterPistol", "SW_CartelEliteMaskShade", 6400, 13, 10, 140,
                extra:new Dictionary<SkillDef,int>{{SkillDefOf.Animals,12}}),
            new CartelEliteProfile("Prowler", "Р-77 «Гранит»", "Тяжёлый механический охотник · 17 импульсного урона · 16 клеток · не ест, не спит, ремонтируется.",
                null, null, 10200, 0, 0, 205, mechanical:true),
            new CartelEliteProfile("Oracle", "О-15 «Призма»", "Механический аналитик · точность союзных людей в радиусе 7 клеток +0,08 · координирует дроидов.",
                null, null, 8800, 0, 0, 165, mechanical:true)
        };
        static CartelEliteMercenaries()
        {
            var expose = AccessTools.Method(typeof(GalacticGame), nameof(GalacticGame.ExposeData));
            if (expose != null) new Harmony("GalaxyAtWar.1_8.CartelElite").Patch(expose,
                prefix:new HarmonyMethod(AccessTools.Method(typeof(CartelEliteMercenaries), nameof(Expose))));
        }
        private static void Expose(GalacticGame __instance)
        {
            Scribe_Collections.Look(ref __instance.cartelEliteUsed, "swCartelEliteUsed", LookMode.Value);
            Scribe_Values.Look(ref __instance.nextCartelEliteHire, "swNextCartelEliteHire", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) __instance.cartelEliteUsed ??= new List<string>();
        }
        internal static bool Used(GalacticGame g, CartelEliteProfile p) => g?.cartelEliteUsed?.Contains(p.Id) == true;
        private static bool Loaded(CartelEliteProfile p)
        {
            if (p == null) return false;
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_CartelEliteKind"+p.Id);
            if (kind?.race == null || !ModContent.Own(kind)) return false;
            if (p.Mechanical)
            {
                if (kind.race.thingClass != typeof(CisDroid) || kind.race.race?.IsMechanoid != true) return false;
                return new[] {"north","east","south","west"}.All(d =>
                    ContentFinder<UnityEngine.Texture2D>.Get("SWGAW/CartelGear/Elite"+p.Id+"_"+d,false)!=null);
            }
            return DefDatabase<ThingDef>.GetNamedSilentFail(p.Weapon) != null &&
                DefDatabase<ThingDef>.GetNamedSilentFail(p.Helmet) != null &&
                DefDatabase<ThingDef>.GetNamedSilentFail("SW_CartelGearVest") != null;
        }
        internal static string BlockReason(GalacticGame g, Map map, CartelEliteProfile p)
        {
            if (g == null || map == null || !map.IsPlayerHome) return "Откройте домашнюю карту.";
            if (Used(g,p)) return "Этот индивидуальный охотник уже появлялся в кампании.";
            if (!Loaded(p)) return "Недоступны собственные данные или экипировка.";
            if (!HuttCartelRules.CanHire(HuttMercenaryMarket.CartelGoodwill)) return "Картель враждебен.";
            if (GalacticGame.Now < g.nextCartelEliteHire) return "Следующий элитный найм через " + HuttBountyBoard.DaysLeft(g.nextCartelEliteHire) + " дн.";
            return GalacticGame.Count(map, "Silver") >= p.Price ? null : "Недостаточно серебра.";
        }
        private static Thing Make(string name)
        {
            var def=DefDatabase<ThingDef>.GetNamedSilentFail(name);
            return def == null ? null : ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        }
        private static Pawn Generate(CartelEliteProfile profile, Faction faction)
        {
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_CartelEliteKind"+profile.Id);
            var pawn=PawnGenerator.GeneratePawn(profile.Mechanical
                ? new PawnGenerationRequest(kind,faction,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
                    developmentalStages:DevelopmentalStage.Adult)
                : new PawnGenerationRequest(kind,faction,forceGenerateNewPawn:true,
                    canGeneratePawnRelations:false,mustBeCapableOfViolence:true,developmentalStages:DevelopmentalStage.Adult,
                    validatorPreGear: p=>p.skills?.GetSkill(SkillDefOf.Shooting)?.TotallyDisabled==false &&
                        p.skills?.GetSkill(SkillDefOf.Melee)?.TotallyDisabled==false &&
                        profile.ExtraSkills.All(x=>p.skills?.GetSkill(x.Key)?.TotallyDisabled==false)));
            try
            {
                if (pawn == null) throw new InvalidOperationException("Elite pawn missing");
                pawn.Name=new NameSingle(profile.Name);
                if (profile.Mechanical)
                {
                    if (pawn is not CisDroid) throw new InvalidOperationException("Elite mechanical race mismatch");
                    return pawn;
                }
                foreach (var skill in profile.ExtraSkills) pawn.skills.GetSkill(skill.Key).Level=skill.Value;
                pawn.skills.GetSkill(SkillDefOf.Shooting).Level=profile.Shooting;
                pawn.skills.GetSkill(SkillDefOf.Melee).Level=profile.Melee;
                pawn.equipment.DestroyAllEquipment();
                if (Make(profile.Weapon) is not ThingWithComps weapon) throw new InvalidOperationException("Elite weapon missing");
                pawn.equipment.AddEquipment(weapon);
                foreach (string id in new[]{ "SW_CartelGearVest",profile.Helmet })
                {
                    if (Make(id) is not Apparel apparel) throw new InvalidOperationException("Elite apparel missing");
                    pawn.apparel.Wear(apparel,false);
                }
                return pawn;
            }
            catch { if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish); throw; }
        }
        internal static bool Hire(GalacticGame g, Map map, CartelEliteProfile p)
        {
            if (BlockReason(g,map,p)!=null || !CellFinder.TryFindRandomSpawnCellForPawnNear(map.Center,map,out IntVec3 cell,8)) return false;
            Pawn pawn=null;
            try
            {
                pawn=Generate(p,Faction.OfPlayer);
                if (pawn is CisDroid droid)
                {
                    var owner=map.mapPawns.FreeColonistsSpawned.FirstOrDefault(GalacticGame.Active);
                    if (owner!=null) droid.InitializeOwner(owner);
                }
                GenSpawn.Spawn(pawn,cell,map);
                if (!pawn.Spawned || !GalacticGame.Pay(map,"Silver",p.Price))
                { if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish); return false; }
                g.cartelEliteUsed.Add(p.Id);
                g.nextCartelEliteHire=GalacticGame.Now+900000;
            }
            catch (Exception e)
            {
                if (pawn!=null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                Log.Warning("[Galaxy at War] Elite hire failed: "+e.Message);return false;
            }
            GalacticGame.Letter("Охотник прибыл",p.Name+" вступает в колонию на постоянной основе.",map);
            return true;
        }
        internal static CartelEliteProfile SelectForRaid(GalacticGame g, int band, float points)
        {
            if (g==null || band!=2 || points<650 || !Rand.Chance(.22f)) return null;
            var pool=All.Where(p=>!Used(g,p)&&Loaded(p)&&points-p.Power>=400).ToList();
            return pool.Count>0 ? pool.RandomElement() : null;
        }
        internal static bool AttachToRaid(GalacticGame g, CartelEliteProfile p, Faction faction, Map map)
        {
            if (p==null || Used(g,p) || !Loaded(p) || faction==null || !faction.HostileTo(Faction.OfPlayer)) return false;
            Pawn baseRaider=map.mapPawns.AllPawnsSpawned.FirstOrDefault(a=>a.Faction==faction&&!a.Dead&&!a.Downed&&a.GetLord()!=null);
            if (baseRaider==null || !CellFinder.TryFindRandomSpawnCellForPawnNear(baseRaider.Position,map,out IntVec3 cell,6)) return false;
            Pawn elite=null;
            try
            {
                elite=Generate(p,faction); GenSpawn.Spawn(elite,cell,map);
                if (!elite.Spawned || elite.Destroyed) throw new InvalidOperationException("Elite arrival failed");
                baseRaider.GetLord().AddPawn(elite);
                g.cartelEliteUsed.Add(p.Id);
            }
            catch(Exception e)
            { if(elite!=null&&!elite.Destroyed)elite.Destroy(DestroyMode.Vanish);Log.Warning("[Galaxy at War] Elite attack reinforcement: "+e.Message);return false; }
            GalacticGame.Letter("Элитный охотник",p.Name+" присоединился к отряду картеля.",map);
            return true;
        }
    }
}
