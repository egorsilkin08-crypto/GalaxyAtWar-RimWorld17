using System;
using System.Collections.Generic;
using System.Linq;

namespace SWGalactic
{
    // No Verse/Unity dependency: this file can be tested independently.
    internal static class PoliticsRules
    {
        internal const int Empire = 0, Alliance = 1, Syndicate = 2, Clans = 3;
        internal const int FirstNewContract = 3, TrackerContract = 14, RobotContract = 15, FennecContract = 16, LastContract = 16;
        internal const int MaxDebt = 500;
        internal const int HunterRobotDamage = 11, HunterRobotInterval = 240;
        internal const float HunterRobotRange = 12f;
        internal static readonly string[] FactionIds =
            { "SW_FactionDominion", "SW_FactionAlliance", "SW_FactionSyndicate", "SW_FactionMandalorians" };
        internal static readonly string[] Names =
            { "Империя", "Альянс", "Синдикат", "Мандалорцы" };

        internal static int Slot(string faction) => Array.IndexOf(FactionIds, faction);
        internal static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        // Integer percentages are conserved. Missing factions never receive influence.
        internal static int[] Normalize(int[] values, bool[] present)
        {
            var result = new int[4];
            var slots = Enumerable.Range(0, 4).Where(i => present[i]).ToArray();
            if (slots.Length == 0) return result;
            long total = slots.Sum(i => (long)Clamp(values[i], 0, 100));
            if (total == 0)
            {
                for (int i = 0; i < 100; i++) result[slots[i % slots.Length]]++;
                return result;
            }
            int assigned = 0;
            foreach (int i in slots)
            {
                result[i] = (int)(100L * Clamp(values[i], 0, 100) / total);
                assigned += result[i];
            }
            // Distribute remainder deterministically, favoring the largest fractional remainder.
            var ranked = slots.OrderByDescending(i => 100L * Clamp(values[i], 0, 100) % total).ThenBy(i => i).ToArray();
            for (int i = 0; assigned < 100; i++, assigned++) result[ranked[i % ranked.Length]]++;
            return result;
        }

        internal static int[] Shift(int[] values, bool[] present, int winner, int amount, int donor = -1)
        {
            var result = Normalize(values, present);
            if (winner < 0 || winner >= 4 || !present[winner]) return result;
            for (int step = 0; step < Clamp(amount, 0, 100); step++)
            {
                int from = donor >= 0 && donor < 4
                    ? (donor != winner && present[donor] && result[donor] > 0 ? donor : -1) : Enumerable.Range(0, 4).Where(i => i != winner && present[i] && result[i] > 0)
                        .OrderByDescending(i => result[i]).ThenBy(i => i).DefaultIfEmpty(-1).First();
                if (from < 0) break;
                result[from]--; result[winner]++;
            }
            return result;
        }

        internal static int Controller(int[] value)
        {
            int winner = Array.IndexOf(value, value.Max());
            return value[winner] >= 50 && value.Count(x => x == value[winner]) == 1 ? winner : -1;
        }

        // Each present delegation has one vote. Hostile delegations abstain,
        // trade factions favor open commerce, military factions favor de-escalation.
        internal static int DelegateVote(int slot, int goodwill)
        {
            if (slot < 0 || slot > 3 || goodwill <= -50) return -1;
            return slot == Alliance || slot == Syndicate ? 0 : 1;
        }
        internal static int SenateWinner(int trade, int amnesty, int player)
        {
            trade = Clamp(trade, 0, 4) + (player == 0 ? 1 : 0);
            amnesty = Clamp(amnesty, 0, 4) + (player == 1 ? 1 : 0);
            return trade == amnesty ? -1 : trade > amnesty ? 0 : 1;
        }
        internal static bool CaptureAllowed(int loserSettlements, bool winnerPresent, bool playerTravel) =>
            loserSettlements >= 3 && winnerPresent && !playerTravel;
        internal static int RaidCooldownDays(int baseDays, int wanted) =>
            Math.Max(25, baseDays - (wanted >= 75 ? 5 : wanted >= 50 ? 3 : 0));
        internal static int NextHunterOffer(int index, bool fennecAvailable, out int nextIndex)
        {
            int[] order = { FennecContract, TrackerContract, RobotContract };
            index = Clamp(index, 0, 2);
            for (int i = 0; i < order.Length; i++)
            {
                int current = (index + i) % order.Length;
                if (order[current] == FennecContract && !fennecAvailable) continue;
                nextIndex = (current + 1) % order.Length;
                return order[current];
            }
            nextIndex = 0;
            return TrackerContract;
        }
        internal static bool HunterRecruitContract(int kind) => kind == TrackerContract || kind == FennecContract;
        internal static string RecruitmentReward(int kind) => kind == FennecContract ? "Феннек Шанд вступает в колонию"
            : kind == TrackerContract ? "Босск вступает в колонию" : null;
        internal static float RaidMultiplier(int goodwill) => goodwill <= -100 ? 1.25f : goodwill <= -75 ? 1.15f : 1f;
        internal static int ActualDelta(int goodwill, int requested) => Clamp(goodwill + requested, -100, 100) - goodwill;
        internal static bool IsValidContract(int kind) => kind >= 0 && kind <= LastContract;

        // Existing contracts 0,1,2 are unchanged and remain eligible.
        // New requests are filtered by actual faction goodwill and debt.
        internal static int[] ContractOptions(int slot, int goodwill, int debt, bool blockade)
        {
            if (slot == Empire)
            {
                if (goodwill <= -50) return new[] { 1 };
                if (goodwill < -20) return new[] { 1, 3, 4 };
                if (goodwill >= 50) return new[] { 1, 12, 13 };
                return blockade ? new[] { 1, 3, 13 } : new[] { 1, 3, 4 };
            }
            if (slot == Alliance)
                return goodwill <= -50 ? new[] { 0 } : new[] { 0, 5, 6, 11, 13 };
            if (slot == Syndicate)
            {
                if (debt > 0) return new[] { 2, 8, 8 };
                return goodwill <= -50 ? new[] { 2 } : goodwill >= 20 ? new[] { 2, 7, 9, 10, TrackerContract, RobotContract, FennecContract } : new[] { 2, 7, 9, 10 };
            }
            return Array.Empty<int>();
        }

        internal sealed class Spec
        {
            public readonly int Slot, Goodwill, Refusal, Influence;
            public readonly string Title, Description;
            public readonly Dictionary<string, int> Costs, Rewards;
            internal Spec(int slot, string title, string description, int goodwill, int refusal, int influence,
                Dictionary<string, int> costs, Dictionary<string, int> rewards)
            { Slot = slot; Title = title; Description = description; Goodwill = goodwill; Refusal = refusal;
              Influence = influence; Costs = costs; Rewards = rewards; }
        }
        private static Dictionary<string, int> Items(params (string Id, int Count)[] values) =>
            values.ToDictionary(v => v.Id, v => v.Count);
        internal static Spec NewContract(int kind, int debt, int issuer)
        {
            switch (kind)
            {
                case 3: return new Spec(Empire, "Имперская дань", "Администрация требует уплаты местного сбора. Отказ или просрочка ухудшат отношения на 10.", 8, -10, 8, Items(("Silver", 300)), Items());
                case 4: return new Spec(Empire, "Имперская проверка", "Предоставьте материалы для проверки торговых документов. Отказ ухудшит отношения на 5.", 5, -5, 5, Items(("ComponentIndustrial", 2), ("Steel", 20)), Items(("Silver", 120)));
                case 5: return new Spec(Alliance, "Тайная поставка сопротивлению", "Передайте материалы подпольной ячейке. Поддержка увеличит влияние Альянса, а Империя может ухудшить отношения на 5.", 12, 0, 12, Items(("SW_Durasteel", 12), ("ComponentIndustrial", 3)), Items(("Silver", 260), ("SW_ForceCrystal", 1)));
                case 6: return new Spec(Alliance, "Эвакуация беженцев", "Обеспечьте спасательную сеть медикаментами и серебром. Это ресурсная операция, не отдельная боевая карта.", 12, 0, 10, Items(("MedicineIndustrial", 6), ("Silver", 160)), Items(("Silver", 240), ("SW_KyberCrystal", 1)));
                case 7: return new Spec(Syndicate, "Контрабандный груз", "Передайте детали посредникам синдиката. Успешная сделка усилит его влияние.", 10, 0, 8, Items(("SW_ElectronicParts", 3), ("SW_Durasteel", 8)), Items(("Silver", 380)));
                case 8: return debt > 0 ? new Spec(Syndicate, "Погашение долга", "Синдикат требует возврата аванса. Просрочка ухудшит отношения на 5, но долг не исчезнет.", 10, -5, 6, Items(("Silver", debt)), Items()) : null;
                case 9: return debt == 0 ? new Spec(Syndicate, "Аванс синдиката", "Получите 350 серебра без предоплаты. Будет записан долг в 500 серебра, второй аванс нельзя взять до его погашения.", 3, 0, 4, Items(), Items(("Silver", 350))) : null;
                case 10: return new Spec(Syndicate, "Розыск: разведданные", "Оплатите передачу разведданных о разыскиваемых целях. Это обмен информацией, без автоматического создания цели на карте.", 10, 0, 9, Items(("SW_ElectronicParts", 2), ("Silver", 140)), Items(("SW_Holocron", 1), ("Silver", 220)));
                case 11: return new Spec(Alliance, "Снабжение повстанцев", "Передайте медикаменты и детали для восстановления сети сопротивления. Империя может ухудшить отношения на 5.", 12, 0, 12, Items(("MedicineIndustrial", 4), ("ComponentIndustrial", 4)), Items(("SW_ForceCrystal", 1), ("Silver", 230)));
                case 12: return new Spec(Empire, "Торговая привилегия", "Лояльной колонии предоставлен обмен промышленными материалами с надбавкой.", 8, 0, 6, Items(("SW_Durasteel", 14)), Items(("Silver", 360), ("ComponentIndustrial", 2)));
                case 13: return issuer == Empire || issuer == Alliance ? new Spec(issuer, "Резолюция о торговом коридоре", "Поддержите открытие торгового коридора; решение снимает региональную блокаду поставок мода.", 5, 0, 6, Items(("Silver", 150)), Items()) : null;
                case TrackerContract: return new Spec(Syndicate, "Наём Босска", "При отношениях +20 и отсутствии долга охотник прибудет на штатном транспортном шаттле как поселенец.", 4, 0, 3, Items(("Silver", 2200)), Items());
                case RobotContract: return new Spec(Syndicate, "Контракт: ИГ-11", "Получите модуль ИГ-11 со встроенным импульсным карабином. Разворачивается и сворачивается через существующие приказы боевых дроидов; требуется исследование дроидов и свободное место.", 4, 0, 3, Items(("Silver", 1100)), Items(("SW_HunterRobotModule", 1)));
                case FennecContract: return new Spec(Syndicate, "Наём Феннек Шанд", "При отношениях +20 и отсутствии долга нанимается один раз. Прибудет на шаттле со своей экипировкой.", 6, 0, 5, Items(("Silver", 3200)), Items());
                default: return null;
            }
        }
    }
}
