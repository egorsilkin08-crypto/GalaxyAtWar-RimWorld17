using RimWorld;
using Verse;

namespace SWGalactic
{
    internal static class SoulMasteryUi
    {
        internal static void Render(Panel view, GalacticGame g, Progress s)
        {
            int level = Rules.Level(s.soulPractice);
            view.Head("Шадоу Финд · мастерство душ");
            view.Bar("Уровень " + level + " / 5 · опыт " + s.soulPractice + " / " + Rules.MaxXP
                + (level < 5 ? " · до следующего уровня " + (Powers.Levels[level + 1] - s.soulPractice) : " · максимум"),
                s.soulPractice / (float)Rules.MaxXP, Panel.Soul);
            view.Note("Опыт: +10 за успешное умение душ, +2 за каждую собранную душу (даже после достижения 100 душ), +30 за испытание эха. Старые ранги и облики сохраняются.");
            view.SoulMasteryTree(s.soulPractice);
            string blocked = !GalacticGame.Active(s.pawn) ? "Поселенец недоступен."
                : !s.autoSoulMantle && !Powers.Open(s, (int)AbilityId.Mantle) ? "Нужно 50 душ." : null;
            view.ActionRow(s.autoSoulMantle ? "Авто-мантия: вкл." : "Авто-мантия: выкл.",
                "Опциональная автоматическая защита в бою: только при видимом враге в радиусе 7 клеток; не снимает уже действующую мантию, оставляет 30 энергии.", 
                () => g.ToggleSoulDefense(s), blocked);
        }

        internal static void Holocrons(Panel view, GalacticGame g, Progress s)
        {
            if (s.side == PathSide.None) return;
            view.Head("Изучение голокронов");
            view.ActionRow("Изучить голокрон", "+35 опыта Силы; нужен обычный голокрон на складе. Артефакт сохраняется. 20 энергии и общий срок ожидания 3 дня.",
                () => g.StudyHolocron(s, false), g.HolocronStudyBlock(s, false));
            if (s.side == PathSide.Dark)
                view.ActionRow("Изучить ситхский голокрон", "+60 опыта Силы и +30 опыта душ при договоре. Редкая находка храмовой экспедиции, не расходуется. 20 энергии, тот же срок ожидания.",
                    () => g.StudyHolocron(s, true), g.HolocronStudyBlock(s, true));
        }
    }
}
