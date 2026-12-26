using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed partial class GalacticGame
    {
        private static void AddSoulPractice(Progress s, int amount)
        {
            if (!s.pact || amount <= 0) return;
            int old = Rules.Level(s.soulPractice);
            s.soulPractice = Rules.SoulPracticeGain(s.soulPractice, amount);
            if (Rules.Level(s.soulPractice) > old)
                Notice("Мастерство душ повышено до " + Rules.Level(s.soulPractice) + ".", s.pawn);
        }

        public bool ToggleSoulDefense(Progress s)
        {
            if (s == null || !Active(s.pawn) || !s.pact) return false;
            if (!s.autoSoulMantle && !Rules.Qualified(AbilityId.Mantle, s.side, s.xp, s.pact, s.souls)) return false;
            s.autoSoulMantle = !s.autoSoulMantle;
            return true;
        }

        private void AutoSoulMantleTick(Progress s, int now)
        {
            if (!s.autoSoulMantle || !s.pact || !Active(s.pawn) || !s.pawn.Drafted
                || !Powers.Open(s, (int)AbilityId.Mantle)) return;
            int cost = Powers.Cost((int)AbilityId.Mantle, s);
            int next = Powers.Next(s, (int)AbilityId.Mantle);
            if (s.energy < cost + Rules.AutoMantleReserve || now < next) return;
            var def = DefDatabase<HediffDef>.GetNamedSilentFail("SW_PhantomMantle");
            if (!ModContent.Own(def)) return;
            bool hasMantle = s.pawn.health.hediffSet.GetFirstHediffOfDef(def) != null;
            if (hasMantle) return;
            bool threat = Enemies(s.pawn, 7f).Count > 0;
            if (Rules.CanAutoMantle(true, true, true, true, hasMantle, threat, s.energy, cost, now, next))
                Cast(s, AbilityId.Mantle);
        }

        public string HolocronStudyBlock(Progress s, bool sith)
        {
            if (s == null || !Active(s.pawn)) return "Поселенец недоступен.";
            if (s.pawn.Drafted) return "Снимите режим «К бою».";
            if (!Rules.CanStudyHolocron(s.side, sith, s.pact, s.xp, s.soulPractice))
                return sith && s.side != PathSide.Dark ? "Доступен только адепту Тьмы." : "Нужен выбранный путь и доступная прокачка.";
            if (!HasResearch("SW_ForceStudies")) return "Нужно изучение Силы.";
            if (Now < s.nextHolocronStudy) return "Доступно через " + Powers.Time(s.nextHolocronStudy - Now);
            if (s.energy < 20) return "Нужно 20 энергии.";
            string id = sith ? "SW_SithHolocron" : "SW_Holocron";
            if (!s.pawn.Map.IsPlayerHome || !ModContent.Own(DefDatabase<ThingDef>.GetNamedSilentFail(id)) || Count(s.pawn.Map, id) < 1)
                return "Нужен свободный голокрон на домашнем складе.";
            return null;
        }

        public bool StudyHolocron(Progress s, bool sith)
        {
            if (HolocronStudyBlock(s, sith) != null) return false;
            // The physical artifact remains intact. Time/energy gate is shared for both types.
            s.energy -= 20;
            s.xp = Rules.SoulPracticeGain(s.xp, sith ? 60 : 35);
            if (sith && s.pact) AddSoulPractice(s, 30);
            s.nextHolocronStudy = Now + Rules.HolocronStudyCooldown;
            Notice("Изучены знания голокрона. Артефакт остался на складе.", s.pawn);
            return true;
        }
    }
}
