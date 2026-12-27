using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed class PoliticalSector : IExposable
    {
        public int mapId = -1;
        public int empire = 40, alliance = 30, syndicate = 20, clans = 10;
        public int wanted, standing, blockadeUntil, nextEvent;
        public int[] Values => new[] { empire, alliance, syndicate, clans };
        public void Set(int[] x) { empire = x[0]; alliance = x[1]; syndicate = x[2]; clans = x[3]; }
        public void ExposeData()
        {
            Scribe_Values.Look(ref mapId, "swPoliticalMapId", -1);
            Scribe_Values.Look(ref empire, "swPoliticalEmpire", 40);
            Scribe_Values.Look(ref alliance, "swPoliticalAlliance", 30);
            Scribe_Values.Look(ref syndicate, "swPoliticalSyndicate", 20);
            Scribe_Values.Look(ref clans, "swPoliticalClans", 10);
            Scribe_Values.Look(ref wanted, "swPoliticalWanted");
            Scribe_Values.Look(ref standing, "swPoliticalStanding");
            Scribe_Values.Look(ref blockadeUntil, "swPoliticalBlockade");
            Scribe_Values.Look(ref nextEvent, "swPoliticalNextEvent");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Set(PoliticsRules.Normalize(Values, new[] { true, true, true, true }));
                wanted = PoliticsRules.Clamp(wanted, 0, 100);
                standing = PoliticsRules.Clamp(standing, 0, 100);
                blockadeUntil = Math.Max(0, blockadeUntil);
                nextEvent = Math.Max(0, nextEvent);
            }
        }
    }

    public sealed partial class GalacticGame
    {
        private List<PoliticalSector> politicalSectors = new List<PoliticalSector>();
        private int politicalDebt;
        private void ExposePolitics()
        {
            Scribe_Collections.Look(ref politicalSectors, "swPoliticalSectors", LookMode.Deep);
            Scribe_Values.Look(ref politicalDebt, "swPoliticalDebt");
            ExposeWorldCampaigns();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                politicalSectors = (politicalSectors ?? new List<PoliticalSector>())
                    .Where(x => x != null && x.mapId >= 0).GroupBy(x => x.mapId)
                    .Select(g => g.First()).Take(256).ToList();
                politicalDebt = PoliticsRules.Clamp(politicalDebt, 0, PoliticsRules.MaxDebt);
            }
        }

        private Faction[] PoliticalFactions()
        {
            var visible = Find.FactionManager.AllFactionsVisible
                .Where(f => ModContent.OurFaction(f) && !f.defeated && !f.IsPlayer).ToList();
            return PoliticsRules.FactionIds.Select(id => visible.FirstOrDefault(f => f.def.defName == id)).ToArray();
        }

        private static bool[] Present(Faction[] factions) => factions.Select(f => f != null).ToArray();
        private PoliticalSector Sector(Map map, bool create)
        {
            if (map == null || !map.IsPlayerHome) return null;
            var sector = politicalSectors.FirstOrDefault(x => x.mapId == map.uniqueID);
            if (sector != null || !create) return sector;
            if (politicalSectors.Count >= 256) return null;
            sector = new PoliticalSector { mapId = map.uniqueID, nextEvent = Now + 15 * Rules.TicksPerDay };
            sector.Set(PoliticsRules.Normalize(sector.Values, Present(PoliticalFactions())));
            politicalSectors.Add(sector);
            return sector;
        }

        // Read-only summary, placed in the existing Factions → Galactic diplomacy dialog.
        public string PoliticsSummary(Map map)
        {
            if (map == null || !map.IsPlayerHome) return "Политика региона доступна на домашней карте.";
            var sector = Sector(map, false);
            if (sector == null) return "Регион ожидает первого политического обзора.";
            var factions = PoliticalFactions();
            var values = PoliticsRules.Normalize(sector.Values, Present(factions));
            int controller = PoliticsRules.Controller(values);
            return "Контроль региона: " + (controller < 0 ? "спорный" : PoliticsRules.Names[controller])
                + "\n" + string.Join(" · ", Enumerable.Range(0, 4).Select(i => PoliticsRules.Names[i] + " " + values[i] + "%"))
                + "\nВлияние колонии: " + sector.standing + "/100 · Имперский розыск: " + sector.wanted + "/100"
                + "\nДолг синдикату: " + politicalDebt + " серебра"
                + (sector.blockadeUntil > Now ? "\nБлокада поставок мода: " + Powers.Time(sector.blockadeUntil - Now) : "\nТорговый коридор открыт.") + WorldControlSummary(factions);
        }

        private void ShiftPolitics(Map map, Faction faction, int influence, int wanted, int standing)
        {
            var sector = Sector(map, true);
            int slot = PoliticsRules.Slot(faction?.def?.defName);
            if (sector == null || slot < 0) return;
            var present = Present(PoliticalFactions());
            int old = PoliticsRules.Controller(sector.Values);
            sector.Set(PoliticsRules.Shift(sector.Values, present, slot, influence));
            sector.wanted = PoliticsRules.Clamp(sector.wanted + wanted, 0, 100);
            sector.standing = PoliticsRules.Clamp(sector.standing + standing, 0, 100);
            int next = PoliticsRules.Controller(sector.Values);
            if (old != next)
                QueueReport(Now, "Regional political control changed.", "Контроль региона изменился: " + (next < 0 ? "спорный" : PoliticsRules.Names[next]) + ".");
        }

        private void PoliticsDiplomacy(Map map, Faction faction, bool friendly)
        {
            int slot = PoliticsRules.Slot(faction?.def?.defName);
            var sector = Sector(map, true);
            if (slot < 0 || sector == null) return;
            var present = Present(PoliticalFactions());
            if (friendly) ShiftPolitics(map, faction, 4, slot == PoliticsRules.Empire ? -8 : 0, 2);
            else
            {
                int rival = Enumerable.Range(0, 4).Where(i => i != slot && present[i])
                    .OrderByDescending(i => sector.Values[i]).DefaultIfEmpty(-1).First();
                if (rival >= 0) sector.Set(PoliticsRules.Shift(sector.Values, present, rival, 4, slot));
                if (slot == PoliticsRules.Empire) sector.wanted = PoliticsRules.Clamp(sector.wanted + 15, 0, 100);
            }
        }

        private void PoliticsTick(Map home, int now)
        {
            // A single regional event on the main colony map per 15–22 days.
            // No additional raids, new windows, world-object destruction or faction duplication.
            // Every home map gets its state; global capture is separately rate-limited.
            foreach (var map in Find.Maps.Where(m => m.IsPlayerHome)) Sector(map, true);
            if (nextWorldCapture <= 0) nextWorldCapture = now + 30 * Rules.TicksPerDay;
            var sector = Sector(home, true);
            if (sector == null) return;
            var factions = PoliticalFactions();
            var present = Present(factions);
            sector.Set(PoliticsRules.Normalize(sector.Values, present));
            if (sector.nextEvent <= 0) sector.nextEvent = now + 15 * Rules.TicksPerDay;
            if (now < sector.nextEvent) return;
            sector.nextEvent = now + Rand.RangeInclusive(15, 22) * Rules.TicksPerDay;
            sector.wanted = Math.Max(0, sector.wanted - 3);
            if (present.Count(x => x) < 2) return;
            if (factions[0] != null && factions[0].PlayerGoodwill >= 50)
                sector.wanted = Math.Max(0, sector.wanted - 5);
            int before = PoliticsRules.Controller(sector.Values);
            int roll = Rand.Range(0, 4);
            string report;
            if (roll == 0 && factions[0] != null && factions[1] != null && factions[0].RelationKindWith(factions[1]) != FactionRelationKind.Ally)
            {
                // Transfer a regular inactive NPC settlement if all safety gates pass.
                int winner = Rand.Range(0, 100) < sector.empire * 100 / Math.Max(1, sector.empire + sector.alliance)
                    ? PoliticsRules.Empire : PoliticsRules.Alliance;
                int loser = winner == PoliticsRules.Empire ? PoliticsRules.Alliance : PoliticsRules.Empire;
                sector.Set(PoliticsRules.Shift(sector.Values, present, winner, 6, loser));
                report = "Военная кампания: " + PoliticsRules.Names[winner] + " усиливает контроль в регионе."
                    + CampaignCapture(factions[winner], factions[loser], now);
            }
            else if (roll == 1 && factions[0] != null && factions[0].PlayerGoodwill <= -25 && sector.empire >= 35)
            {
                sector.blockadeUntil = now + 6 * Rules.TicksPerDay;
                sector.wanted = PoliticsRules.Clamp(sector.wanted + 5, 0, 100);
                report = "Имперская блокада: автоматические галактические поставки мода задержаны на 6 дней. Обычные караваны и торговля RimWorld не блокируются.";
            }
            else if (roll == 2 && factions[0] != null && factions[1] != null && factions[0].RelationKindWith(factions[1]) != FactionRelationKind.Ally && sector.empire >= 35 && sector.alliance >= 15)
            {
                sector.Set(PoliticsRules.Shift(sector.Values, present, PoliticsRules.Alliance, 7, PoliticsRules.Empire));
                report = "В регионе действует восстание: влияние Альянса выросло, Империи — снизилось.";
                if (sector.alliance >= 45) report += CampaignCapture(factions[1], factions[0], now);
            }
            else
            {
                // A council resolution: delegates vote using the existing diplomatic
                // goodwill, rather than a duplicate relationship or election UI.
                int voters = present.Count(x => x);
                int support = factions.Count(f => f != null && f.PlayerGoodwill >= 0);
                bool passed = support * 2 > voters;
                if (passed) { sector.blockadeUntil = 0; sector.standing = PoliticsRules.Clamp(sector.standing + 3, 0, 100); }
                else if (factions[0] != null && factions[0].PlayerGoodwill < 0)
                    sector.blockadeUntil = Math.Max(sector.blockadeUntil, now + 4 * Rules.TicksPerDay);
                report = "Совет фракций: " + support + " из " + voters + " за свободный торговый коридор. "
                    + (passed ? "Резолюция принята, ограничения поставок сняты." : "Резолюция не принята; возможны торговые санкции.");
            }
            int after = PoliticsRules.Controller(sector.Values);
            if (before != after) report += "\nНовый контроль: " + (after < 0 ? "спорный" : PoliticsRules.Names[after]) + ".";
            Letter("Галактическая политика", report, home);
            QueueReport(now, "A regional political event occurred.", report);
        }

        private bool PoliticsSupplyBlocked(Map map, int now) => Sector(map, false)?.blockadeUntil > now;
        private int PoliticalContractChoice(Faction faction, Map map)
        {
            var options = PoliticsRules.ContractOptions(PoliticsRules.Slot(faction.def.defName), faction.PlayerGoodwill,
                politicalDebt, PoliticsSupplyBlocked(map, Now));
            if (politicalDebt > 0 && PoliticsRules.Slot(faction.def.defName) == PoliticsRules.Syndicate) return 8;
            options = options.Where(k => k < PoliticsRules.TrackerContract).ToArray(); // paid hunter offers have a separate rotation
            return options.Length == 0 ? -1 : options[Rand.Range(0, options.Length)];
        }
        private PoliticsRules.Spec ActivePoliticalSpec() => activeContract == null ? null
            : PoliticsRules.NewContract(activeContract.kind, politicalDebt, PoliticsRules.Slot(activeContract.factionDef));
        private static string ItemText(Dictionary<string, int> values)
        {
            if (values.Count == 0) return "Нет";
            return string.Join(", ", values.Select(x => (DefDatabase<ThingDef>.GetNamedSilentFail(x.Key)?.label ?? x.Key) + " ×" + x.Value));
        }

        private static string PoliticalRewardText(int kind, PoliticsRules.Spec spec) =>
            PoliticsRules.RecruitmentReward(kind) ?? ItemText(spec.Rewards);

        private string PoliticalContractBlock(Map map)
        {
            var spec = ActivePoliticalSpec();
            if (spec == null) return "Условия контракта недоступны.";
            if (map == null || !map.IsPlayerHome) return "Откройте домашнюю карту колонии.";
            if (Now >= activeContract.expiry) return "Срок контракта истёк.";
            var faction = ContractFaction;
            if (faction == null || spec.Slot != PoliticsRules.Slot(faction.def.defName)) return "Фракция недоступна.";
            if (faction.PlayerGoodwill <= -50 && activeContract.kind != 8) return "Фракция не заключает этот договор при вражде.";
            if (activeContract.kind >= PoliticsRules.TrackerContract)
            {
                if (faction.PlayerGoodwill < 20 || politicalDebt > 0) return "Для найма нужны отношения от +20 и погашенный долг.";
                if (PoliticsRules.HunterRecruitContract(activeContract.kind))
                {
                    string block = ContractRecruitBlock(activeContract.kind);
                    if (block != null) return block;
                }
            }
            int delta = PoliticsRules.ActualDelta(faction.PlayerGoodwill, spec.Goodwill);
            if (delta != 0 && !faction.CanChangeGoodwillFor(Faction.OfPlayer, delta)) return "Фракция не принимает помощь.";
            foreach (var item in spec.Costs)
                if (DefDatabase<ThingDef>.GetNamedSilentFail(item.Key) == null || Count(map, item.Key) < item.Value)
                    return "Не хватает: " + ItemText(new Dictionary<string,int> { { item.Key, item.Value } }) + ".";
            foreach (var reward in spec.Rewards)
                if (DefDatabase<ThingDef>.GetNamedSilentFail(reward.Key) == null) return "Награда отсутствует в Def.";
            return null;
        }
        private bool CompletePoliticalContract(Map map)
        {
            if (PoliticalContractBlock(map) != null) return false;
            var spec = ActivePoliticalSpec();
            var faction = ContractFaction;
            int kind = activeContract.kind;
            int delta = PoliticsRules.ActualDelta(faction.PlayerGoodwill, spec.Goodwill);
            if (PoliticsRules.HunterRecruitContract(kind))
            {
                if (!HirePoliticalHunter(map, kind, spec)) return false;
            }
            else
            {
                if (spec.Costs.Count > 0 && !Consume(map, spec.Costs)) return false;
                if (kind == PoliticsRules.RobotContract && !TryGiveStack(map, map.Center, "SW_HunterRobotModule", 1))
                {
                    foreach (var item in spec.Costs) Give(map, map.Center, item.Key, item.Value);
                    return false;
                }
            }
            activeContract = null; // claim once, before emitting rewards/letters
            nextContract = Now + 18 * Rules.TicksPerDay;
            if (kind == 9) politicalDebt = PoliticsRules.MaxDebt;
            if (kind == 8) politicalDebt = 0;
            if (delta != 0) faction.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
            if (kind != PoliticsRules.RobotContract)
                foreach (var reward in spec.Rewards) Give(map, map.Center, reward.Key, reward.Value);
            int wanted = spec.Slot == PoliticsRules.Empire ? -8 : spec.Slot == PoliticsRules.Alliance ? 9 : 0;
            ShiftPolitics(map, faction, spec.Influence, wanted, 5);
            if (kind == 5 || kind == 11)
            {
                var empire = PoliticalFactions()[0];
                if (empire != null)
                {
                    int penalty = PoliticsRules.ActualDelta(empire.PlayerGoodwill, -5);
                    if (penalty != 0 && empire.CanChangeGoodwillFor(Faction.OfPlayer, penalty))
                        empire.TryAffectGoodwillWith(Faction.OfPlayer, penalty, true, true);
                }
            }
            if (kind == 13)
            {
                var sector = Sector(map, true);
                if (sector != null) sector.blockadeUntil = 0;
            }
            Letter("Контракт выполнен", spec.Title + ". Награда: " + PoliticalRewardText(kind, spec) +
                ". Изменение отношений: +" + delta + ". Влияние региона обновлено.", map);
            return true;
        }

        private void RejectPoliticalContract(Map map)
        {
            var spec = ActivePoliticalSpec();
            if (spec == null || spec.Refusal == 0) return;
            var faction = ContractFaction;
            if (faction == null) return;
            int delta = PoliticsRules.ActualDelta(faction.PlayerGoodwill, spec.Refusal);
            if (delta != 0 && faction.CanChangeGoodwillFor(Faction.OfPlayer, delta))
                faction.TryAffectGoodwillWith(Faction.OfPlayer, delta, true, true);
            var sector = Sector(map, true);
            if (sector != null && spec.Slot == PoliticsRules.Empire)
                sector.wanted = PoliticsRules.Clamp(sector.wanted + 8, 0, 100);
        }
    }
}
