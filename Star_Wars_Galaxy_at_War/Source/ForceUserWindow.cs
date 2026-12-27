using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // Personal Force-user panel opened directly from the selected pawn's gizmos.
    // Separate class entry points share a single rendering implementation.
    internal sealed class ForceUserWindow : Window
    {
        private static readonly string[] ForceTabs = { "Развитие", "Способности", "Тренировка", "Испытания" };
        private static readonly string[] SoulTabs = { "Развитие", "Способности", "Испытания" };
        private static readonly string[] HeroTabs = { "Развитие", "Способности" };
        private readonly AdeptClass profile;
        private int selectedSoulNode = (int)AbilityId.SoulStrike;
        private int selectedJediNode = (int)AbilityId.Mend;
        private int selectedSithNode = (int)AbilityId.DarkBolt;
        private bool SoulProfile => profile == AdeptClass.ShadowFiend;
        private string[] Tabs => SoulProfile ? SoulTabs : profile == AdeptClass.Hero ? HeroTabs : ForceTabs;
        private Color Accent => profile == AdeptClass.Jedi ? Panel.LightSide : profile == AdeptClass.Sith ? Panel.DarkSide : SoulProfile ? Panel.Soul : Panel.Aqua;
        private readonly Pawn owner;
        private readonly Panel view = new Panel();
        private int page;
        private GalacticGame G => GalacticGame.Get;

        public ForceUserWindow(Pawn pawn, AdeptClass kind)
        {
            owner = pawn;
            profile = kind;
            doCloseX = true;
            doCloseButton = false;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Math.Min(820, UI.screenWidth - 20), Math.Min(650, UI.screenHeight - 32));

        private void SelectPage(int next)
        {
            page = next;
            view.Reset();
        }

        private static string Research(string id) => GalacticGame.HasResearch(id)
            ? null
            : "Нужно исследование «" + (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id)?.label ?? id) + "».";

        private static string Busy(Progress s) => GalacticGame.Active(s?.pawn)
            ? null
            : "Персонаж должен быть на карте, в сознании и под вашим контролем.";

        private void Card(Progress s, int id)
        {
            bool open = Powers.Open(s, id);
            string title = Powers.Title(id);
            if (id >= Powers.Hero && id < Powers.Dance)
                title += "   ·   " + Heroes.Nickname(id - Powers.Hero);
            view.Info(title, Powers.Details(id, s), Powers.Icon(id),
                Powers.Stats(id, s) + "\n" + Powers.Status(s, id),
                open && s.energy >= Powers.Cost(id, s) && Powers.Next(s, id) <= GalacticGame.Now,
                Accent, AbilityGuide(s, id));
            TargetAction(s,id);
        }

        private void TargetAction(Progress s,int id)
        {
            if(!Powers.Open(s,id))return;
            string blocked=Busy(s) ?? (!s.pawn.Drafted?"Сначала включите «К бою».":null)
                ?? (Powers.Next(s,id)>GalacticGame.Now || s.energy<Powers.Cost(id,s)?Powers.Status(s,id):null);
            view.ActionRow("Выбрать цель",Powers.TargetGuide(id),()=>
            {
                Close();
                CombatAbilityGizmos.Use(G,s,id);
                return true;
            },blocked);
        }

        private static string AbilityGuide(Progress s, int id) => Powers.Title(id) + "\n" + Powers.Details(id, s)
            + "\n" + Powers.Stats(id, s) + "\n" + Powers.Status(s, id)
            + (id < Powers.Hero ? "\nОткрывается: " + (Rules.IsSoul((AbilityId)id)
                ? Powers.Ranks[Rules.NeedRank((AbilityId)id)] + " душ" : Powers.Levels[Rules.NeedRank((AbilityId)id)] + " опыта") : "")
            + "\nПрименение: выберите персонажа, включите «К бою» и нажмите значок способности. " + Powers.TargetGuide(id);

        public override void DoWindowContents(Rect rect)
        {
            if (G == null || G != GalacticGame.Get || owner == null || owner.Destroyed || owner.Dead)
            {
                Close();
                return;
            }

            Progress s = G.For(owner);
            if (!Rules.HasProfile(profile, s.side, s.pact, s.heroIndex))
            {
                Close();
                return;
            }
            Color accent = Accent;
            Rect content = Panel.AboveFooter(rect);
            Panel.Footer(rect, () => Close());
            float headerW = Math.Max(1f, content.width - 44);
            float innerW = Math.Max(1f, headerW - 28);
            string title = CombatAbilityGizmos.ProfileName(profile).ToUpperInvariant() + "  /  " + owner.LabelShort;
            float titleH = Panel.Measure(title, innerW);
            var metrics = new List<(string title, float value, Color color)>();
            if (SoulProfile)
            {
                metrics.Add(("Души " + s.souls + "/100 · ранг " + Rules.SoulLevel(s.souls) + "/4", s.souls / 100f, Panel.Soul));
                metrics.Add(("Мастерство " + s.soulPractice + "/600 · ур. " + Rules.Level(s.soulPractice), s.soulPractice / 600f, accent));
            }
            else if (profile != AdeptClass.Hero)
                metrics.Add(("Опыт " + s.xp + "/600 · уровень " + Rules.Level(s.xp) + "/5", s.xp / 600f, accent));
            metrics.Add(("Энергия " + s.energy + "/100", s.energy / 100f, Panel.Good));
            int cols = innerW >= (SoulProfile ? 600 : 390) ? metrics.Count : 1;
            float mw = (innerW - (cols - 1) * 12) / cols;
            float mh = 0;
            foreach (var m in metrics) mh = Math.Max(mh, Panel.Measure(m.title, mw) + 10);
            int rows = (metrics.Count + cols - 1) / cols;
            float headerH = 10 + titleH + 5 + rows * (mh + 6) + 4;
            Rect header = new Rect(content.x, content.y, headerW, headerH);
            Widgets.DrawBoxSolid(header, Panel.Card);
            Widgets.DrawBoxSolid(new Rect(header.x, header.y, 4, header.height), accent);
            Panel.Label(new Rect(header.x + 14, header.y + 5, innerW, titleH), title, Color.white);
            for (int i = 0; i < metrics.Count; i++)
            {
                var m = metrics[i];
                Rect mr = new Rect(header.x + 14 + (i % cols) * (mw + 12), header.y + 10 + titleH + (i / cols) * (mh + 6), mw, mh);
                Panel.Meter(mr, m.title, m.value, m.color);
                TooltipHandler.TipRegion(mr, m.title);
            }

            float tabY = header.yMax + 6;
            int tabCols = Math.Min(Tabs.Length, Math.Max(1, (int)((content.width + 5) / 135)));
            float tabWidth = (content.width - (tabCols - 1) * 5) / tabCols;
            float tabH = 32;
            foreach (string t in Tabs) tabH = Math.Max(tabH, Panel.Measure(t, tabWidth - 8) + 7);
            for (int i = 0; i < Tabs.Length; i++)
            {
                Rect tab = new Rect(content.x + (i % tabCols) * (tabWidth + 5), tabY + (i / tabCols) * (tabH + 4), tabWidth, tabH);
                if (page == i)
                {
                    Widgets.DrawBoxSolid(tab, Panel.CardRaised);
                    Widgets.DrawBoxSolid(new Rect(tab.x, tab.yMax - 3, tab.width, 3), accent);
                }
                Widgets.DrawHighlightIfMouseover(tab);
                TooltipHandler.TipRegion(tab, Tabs[i] switch
                {
                    "Развитие" => "Прогресс, требования и улучшения класса.",
                    "Способности" => "Умения класса: разбор эффекта, дальности, энергии и перезарядки.",
                    "Тренировка" => "Начать медитацию и выбрать наставника.",
                    _ => "Текущее испытание класса и награда."
                });
                if (Widgets.ButtonInvisible(tab)) SelectPage(i);
                Panel.Label(tab.ContractedBy(4), Tabs[i], page == i ? accent : Panel.Muted, TextAnchor.MiddleCenter);
            }
            float bodyY = tabY + ((Tabs.Length + tabCols - 1) / tabCols) * (tabH + 4) + 3;
            view.Draw(new Rect(content.x, bodyY, content.width, Math.Max(0, content.yMax - bodyY)), () =>
            {
                if (profile == AdeptClass.Hero) { if (page == 0) HeroDevelopment(s); else Abilities(s); return; }
                if (SoulProfile)
                {
                    if (page == 0) Souls(s);
                    else if (page == 1) Abilities(s);
                    else Trials(s);
                }
                else
                {
                    if (page == 0) Development(s);
                    else if (page == 1) Abilities(s);
                    else if (page == 2) Training(s);
                    else Trials(s);
                }
            });
        }

        private void Souls(Progress s)
        {
            int rank = Rules.SoulLevel(s.souls);
            view.SoulTree(s, selectedSoulNode, id => selectedSoulNode = id);
            int selected = selectedSoulNode;
            view.Info("Выбранный узел · " + Powers.Title(selected),
                Powers.Details(selected, s),
                Powers.Icon(selected),
                Powers.Stats(selected, s) + "\n" + Powers.Status(s, selected),
                Powers.Open(s, selected),
                Panel.Soul,
                AbilityGuide(s, selected));
            TargetAction(s,selected);
            view.Head("Резонанс душ · прогресс рангов");
            int next = rank < 4 ? Powers.Ranks[rank + 1] : Rules.MaxSouls;
            view.Bar("Ранг " + rank + " из 4   ·   Души " + s.souls + " / 100" +
                (rank < 4 ? "   ·   До следующего ранга " + (next - s.souls) : "   ·   Максимум"),
                s.souls / 100f, new Color(.72f, .55f, 1f));
            SoulMasteryUi.Render(view, G, s);
            view.Info("Как собирать души", "Убийство животного даёт 1 душу, убийство человекоподобного противника — 2. Души сохраняются и не расходуются при применении способностей.");
            view.Info("Уровни резонанса", "Ранг 1: 0 душ. Ранг 2: 20 душ. Ранг 3: 50 душ. Ранг 4: 100 душ. С ростом ранга усиливаются некоторые способности и бонусы персонажа.");
            if (!s.baseMantleAwarded || !s.baseCrownAwarded)
                view.ActionRow("Получить облик Пустоты", "Мантия и корона появятся рядом с персонажем. Наденьте их вручную. Награда выдаётся один раз.",
                    () => G.ClaimSoulLook(s, false), Busy(s));
            if (!s.ascMantleAwarded || !s.ascCrownAwarded)
                view.ActionRow("Получить вознесённый облик", "Второй комплект мантии и короны за достижение 100 душ. Собранные души сохраняются.",
                    () => G.ClaimSoulLook(s, true), Busy(s) ?? (s.souls < Rules.MaxSouls ? "Необходимо 100 душ." : null));
            view.Note("Договор доступен и Джедаям, и Ситхам. Он не меняет выбранную сторону Силы.");
        }

        private void HeroDevelopment(Progress s)
        {
            if(s.heroIndex<0 || s.heroIndex>=Heroes.All.Length)return;
            int id=Powers.Hero+s.heroIndex;
            view.HeroTree(s,id,_=>{});
            view.HeroOutfit(s.heroIndex);
            view.Info("Выбранный узел · "+Powers.Title(id),Powers.Details(id,s),Powers.Icon(id),
                Powers.Stats(id,s)+"\n"+Powers.Status(s,id),Powers.Open(s,id),Accent,AbilityGuide(s,id));
            TargetAction(s,id);
            view.Note("У героя нет отдельного дерева опыта. При выборе пути Силы или договора душ появится профиль соответствующего класса.");
        }

        private void Abilities(Progress s)
        {
            view.Note("Боевой ритм: " + s.forceCombo + " / " + Rules.ForceComboThreshold
                + ". Три успешных применения способностей в течение 30 секунд возвращают "
                + Rules.ForceComboEnergyRefund + " энергии. Наведите курсор на значок, чтобы увидеть радиус действия.");
            var ids = new List<int>();
            if (profile != AdeptClass.Hero)
                ids.AddRange(Enumerable.Range(0, Rules.AbilityCount).Where(id => Rules.ProfileAbility(profile, (AbilityId)id)));
            if (SoulProfile) ids.Add(Powers.Dance);
            // A hero's unique ability belongs to their Force profile (or standalone dossier).
            if (s.heroIndex >= 0 && s.heroIndex < Heroes.All.Length && (!SoulProfile || s.side == PathSide.None))
                ids.Add(Powers.Hero + s.heroIndex);
            foreach (int id in ids.OrderBy(id => id < Powers.Hero ? Rules.NeedRank((AbilityId)id) : 99).ThenBy(id => id)) Card(s, id);

        }

        private void Trials(Progress s)
        {
            view.Head(SoulProfile ? "Испытание эха" : "Испытание пути Силы");
            view.Note("Испытания дают дополнительную цель для развития адепта. Одновременно можно выполнять только одно испытание. Принятое испытание действует 8 дней, повторное доступно через 14 дней.");

            ForceTrialType next = Rules.ProfileTrial(profile);
            if (s.trialType != ForceTrialType.None)
            {
                if (s.trialType != next)
                {
                    view.Info("Уже принято другое испытание", Rules.TrialName(s.trialType) + ". Откройте профиль соответствующего класса. Одновременно доступно одно испытание.");
                    return;
                }
                Color accent = s.trialType == ForceTrialType.Serenity ? Panel.LightSide
                    : s.trialType == ForceTrialType.Dominance ? Panel.DarkSide : Panel.Soul;
                int target = Rules.TrialTarget(s.trialType);
                view.Info(Rules.TrialName(s.trialType), Rules.TrialDescription(s.trialType),
                    null, s.trialRewardReady ? "Испытание завершено · награда готова" : "Осталось " + Powers.Time(s.trialDeadline - GalacticGame.Now),
                    s.trialRewardReady, accent);
                view.Bar("Прогресс · " + s.trialProgress + " / " + target,
                    s.trialProgress / (float)target, accent);
                if (s.trialRewardReady)
                {
                    string reward = s.trialType == ForceTrialType.Echo
                        ? "+8 душ, +30 опыта душ и +25 энергии Силы."
                        : "+45 опыта мастерства и +25 энергии Силы.";
                    view.ActionRow("Получить награду", reward, () => G.ClaimForceTrial(s), Busy(s),
                        "Завершить испытание и получить награду?");
                }
                else
                    view.ActionRow("Отказаться от испытания", "Отменяет текущее испытание. Срок повторного принятия не сбрасывается.",
                        () => G.AbandonForceTrial(s), Busy(s),
                        "Отказаться от текущего испытания?");
                return;
            }

            if (next == ForceTrialType.None)
            {
                view.Info("Испытание недоступно", "Сначала выберите путь Света или Тьмы либо заключите договор душ.");
                return;
            }

            if (GalacticGame.Now < s.trialCooldown)
            {
                view.Info("Следующее испытание", Rules.TrialName(next),
                    null, "Доступно через " + Powers.Time(s.trialCooldown - GalacticGame.Now), false,
                    s.side == PathSide.Dark ? Panel.DarkSide : s.pact ? Panel.Soul : Panel.LightSide);
                return;
            }

            view.Info(Rules.TrialName(next), Rules.TrialDescription(next), null,
                next == ForceTrialType.Serenity ? "Награда: +45 опыта и +25 энергии."
                : next == ForceTrialType.Dominance ? "Награда: +45 опыта и +25 энергии."
                : "Награда: +8 душ, +30 опыта душ и +25 энергии.",
                true, next == ForceTrialType.Serenity ? Panel.LightSide
                    : next == ForceTrialType.Dominance ? Panel.DarkSide : Panel.Soul);
            view.ActionRow("Принять испытание", "Начинает восьмидневное испытание. Прогресс засчитывается автоматически.",
                () => G.StartForceTrial(s, next),
                Busy(s) ?? (s.pawn.Drafted ? "Снимите режим «К бою» перед началом." : null),
                "Принять испытание «" + Rules.TrialName(next) + "»?");
        }

        private void Development(Progress s)
        {
            int level = Rules.Level(s.xp);
            bool jedi = profile == AdeptClass.Jedi;
            if (jedi) view.JediTree(s, selectedJediNode, id => selectedJediNode = id);
            else view.SithTree(s, selectedSithNode, id => selectedSithNode = id);
            int selected = jedi ? selectedJediNode : selectedSithNode;
            view.Info("Выбранный узел · " + Powers.Title(selected),
                Powers.Details(selected, s), Powers.Icon(selected), Powers.Stats(selected, s) + "\n" + Powers.Status(s, selected),
                Powers.Open(s, selected), Accent, AbilityGuide(s, selected));
            TargetAction(s,selected);
            view.Note("Умения открываются автоматически, опыт не расходуется. За успешное умение Силы +8 опыта; медитация и испытания ускоряют обучение. На 180 опыта выберите специализацию.");
            SoulMasteryUi.Holocrons(view, G, s);
            view.Head("Боевой стиль · специализация");
            if (s.discipline != ForceDiscipline.None)
            {
                view.Info(Rules.DisciplineName(s.discipline), Rules.DisciplineDescription(s.discipline),
                    DisciplineIcon(s.discipline), "Выбор закреплён за персонажем.", true,
                    s.side == PathSide.Dark ? Panel.DarkSide : Panel.LightSide);
            }
            else if (level < 3)
            {
                view.Note("На 3-м уровне мастерства (180 опыта) откроется выбор одной постоянной специализации.", true);
            }
            else if (s.side == PathSide.Light)
            {
                view.ActionRow("Страж Света", "Защитная тактика: Эгида перезаряжается на 20% быстрее, Ударная волна поражает до 8 целей и оглушает дольше.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Guardian), Busy(s) ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Выбрать специализацию «Страж Света»? Изменить её можно будет только после отказа от пути.");
                view.ActionRow("Консул Света", "Поддержка союзников: Исцеление восстанавливает на 40% больше ран, а Исцеление и Эгида стоят на 5 единиц энергии меньше.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Consular), Busy(s) ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Выбрать специализацию «Консул Света»? Изменить её можно будет только после отказа от пути.");
            }
            else if (s.side == PathSide.Dark)
            {
                view.ActionRow("Мародёр Тьмы", "Наступательная тактика: Дуговой разряд, Поглощение, Разлом теней и Затмение наносят на 20% больше урона.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Marauder), Busy(s) ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Выбрать специализацию «Мародёр Тьмы»? Изменить её можно будет только после отказа от пути.");
                view.ActionRow("Инквизитор Тьмы", "Контроль противника: Захват оглушает дольше, а Печать эха наносит больше урона и дополнительно оглушает цель.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Inquisitor), Busy(s) ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Выбрать специализацию «Инквизитор Тьмы»? Изменить её можно будет только после отказа от пути.");
            }
        }

        private void Training(Progress s)
        {
            view.Head("Медитация и тренировка");
            bool meditating = MeditationTrainingUtility.HasMeditationJob(s.pawn);
            view.Note("Один игровой час фактической медитации даёт +35 опыта, не чаще раза в сутки. С наставником того же пути — до +65. Прогресс сохраняется при прерывании.");
            view.Bar("Медитация · " + (meditating ? "идёт" : "не идёт") + " · " + (s.meditationTrainingTicks * 100 / Rules.MeditationTrainingTicks) + "%",
                s.meditationTrainingTicks / (float)Rules.MeditationTrainingTicks, Accent);
            string trainingBlock = G.TrainingBlock(s);
            view.ActionRow(meditating ? "Медитация уже идёт" : "Начать медитацию",
                "Запускает обычную медитацию или тренировку на месте, если обычное место недоступно. Ручной приказ расходует 15 энергии один раз за цикл.",
                () => StartTraining(s, false), trainingBlock ?? (meditating ? "Медитация уже идёт." : null));
            var mentor = G.MeditationMentor(s);
            view.ActionRow("Медитировать с наставником",
                mentor == null ? "Наставник должен быть того же пути, уровень 3+, в пределах 8 клеток." : "Наставник — " + mentor.pawn.LabelShort + ". Если он останется рядом, за час получите +65 опыта.",
                () => StartTraining(s, true),
                trainingBlock ?? (mentor == null ? "Нужен подходящий наставник." : null));
            view.Info("Быстрый приказ", "Кнопка «Тренировка» находится в стандартной нижней панели выбранного персонажа. В режиме «К бою» она заблокирована; медитация прерывается.");
            view.Info("Расписание", "Медитация также засчитывается при обычной работе расписания. После награды следующая доступна через сутки.");
            view.Head("Способности в бою");
            view.Info("Как применить", "Выберите персонажа на карте, включите режим «К бою» и нажмите значок способности рядом с оружием. В углу значка отображается время до повторного применения.");
            view.Info("Радиус действия", "Наведите курсор на активную способность. На карте появится круг дальности именно этой способности. Для направленных умений выберите видимую цель или точку в пределах радиуса; личные умения действуют сразу.");

        }

        private bool StartTraining(Progress s, bool mentor)
        {
            if (!G.StartMeditationTraining(s, mentor)) return false;
            Close(); // Return to the map so the paused profile does not stop the training.
            return true;
        }

        private static Texture2D DisciplineIcon(ForceDiscipline discipline)
        {
            string name = discipline switch
            {
                ForceDiscipline.Guardian => "Guardian",
                ForceDiscipline.Consular => "Consular",
                ForceDiscipline.Marauder => "Marauder",
                ForceDiscipline.Inquisitor => "Inquisitor",
                _ => "Guardian"
            };
            return ContentFinder<Texture2D>.Get("SWGAW/UI/Disciplines/" + name, false) ?? TexCommand.Attack;
        }
    }
}
