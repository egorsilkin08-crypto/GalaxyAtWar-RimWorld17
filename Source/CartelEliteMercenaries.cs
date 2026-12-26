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
        internal CartelEliteProfile(string id, string name, string detail, string weapon, string helmet, int price, int shooting, int melee, int power)
        { Id=id; Name=name; Detail=detail; Weapon=weapon; Helmet=helmet; Price=price; Shooting=shooting; Melee=melee; Power=power; }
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
                "SW_UnderworldMarksman", "SW_CartelEliteMaskScope", 9200, 18, 5, 180)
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
        private static bool Loaded(CartelEliteProfile p) => p != null &&
            DefDatabase<PawnKindDef>.GetNamedSilentFail("SW_CartelEliteKind"+p.Id) != null &&
            DefDatabase<ThingDef>.GetNamedSilentFail(p.Weapon) != null &&
            DefDatabase<ThingDef>.GetNamedSilentFail(p.Helmet) != null &&
            DefDatabase<ThingDef>.GetNamedSilentFail("SW_CartelGearVest") != null;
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
            var pawn=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,faction,forceGenerateNewPawn:true,
                canGeneratePawnRelations:false,mustBeCapableOfViolence:true,developmentalStages:DevelopmentalStage.Adult,
                validatorPreGear: p=>p.skills?.GetSkill(SkillDefOf.Shooting)?.TotallyDisabled==false &&
                                    p.skills?.GetSkill(SkillDefOf.Melee)?.TotallyDisabled==false));
            try
            {
                pawn.Name=new NameSingle(profile.Name);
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
