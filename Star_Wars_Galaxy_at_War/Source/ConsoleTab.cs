using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;
using UnityEngine;

namespace SWGalactic
{
    public sealed class ConsoleTab : MainTabWindow
    {
        private static readonly string[] Titles = { "Сила", "Души", "Способности", "Сенат", "Справка" };
        private static readonly string[] Tips = { "Путь, опыт и медитация", "Договор Пустоты, ранги и награды", "Эффекты, цели и условия открытия", "Резолюции, голоса и последствия", "Где найти команды и как проверить установку" };
        private int page, filter;
        private Pawn selected;
        private readonly Panel view = new Panel();
        private GalacticGame G => GalacticGame.Get;
        public override Vector2 RequestedTabSize => new Vector2(Math.Min(986, UI.screenWidth - 20), Math.Min(704, UI.screenHeight - 65));
        private static string Research(string id) => GalacticGame.HasResearch(id) ? null : "Нужно исследование «" + (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id)?.label ?? id) + "».";
        private static string Busy(Progress s) => GalacticGame.Active(s?.pawn) ? null : "Поселенец должен быть на карте, в сознании и под вашим контролем.";
        private static string Left(int tick) => Powers.Time(tick - GalacticGame.Now);
        private void Select(Pawn pawn) { selected = pawn; view.Reset(); }
        private void Page(int i) { page = i; view.Reset(); }
        public override void PostOpen()
        {
            base.PostOpen();
            if (Find.Selector.SingleSelectedThing is Pawn p && p.Spawned && p.IsFreeColonist && p.Faction == Faction.OfPlayer) Select(p);
            view.Reset();
        }
        private void Pick()
        {
            var opts = G.Colonists().Where(p => p.Spawned).OrderByDescending(p => p.Map == Find.CurrentMap).ThenBy(p => p.LabelShort)
                .Select(p => new FloatMenuOption(p.LabelShort + "   ·   " + (p.Map == Find.CurrentMap ? "здесь" : "другая карта"), () => Select(p))).ToList();
            if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
        }
        public override void DoWindowContents(Rect rect)
        {
            if (G == null) { Widgets.Label(rect, "Нет активной колонии."); return; }
            if (selected == null || selected.Dead || !selected.Spawned || selected.Faction != Faction.OfPlayer || !selected.IsFreeColonist)
                selected = G.Colonists().Where(p => p.Spawned).OrderByDescending(p => p.Map == Find.CurrentMap).FirstOrDefault();
            var s = selected == null ? null : G.For(selected);
            float nav = Math.Min(177, rect.width * .26f), x = rect.x + nav + 12, w = rect.width - nav - 12;
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, nav, rect.height), Panel.Slate);
            Panel.Label(new Rect(rect.x + 13, rect.y, nav - 16, 43), "ГАЛАКТИКА", Panel.Aqua);
            float step = Math.Min(48, (rect.height - 50) / Titles.Length);
            for (int i = 0; i < Titles.Length; i++)
            {
                var r = new Rect(rect.x + 4, rect.y + 45 + i * step, nav - 8, step - 3);
                if (page == i) { Widgets.DrawHighlight(r); Widgets.DrawBoxSolid(new Rect(r.x, r.y, 3, r.height), Panel.Aqua); }
                Widgets.DrawHighlightIfMouseover(r);
                Panel.Label(new Rect(r.x + 10, r.y, r.width - 12, r.height), Titles[i], i == page ? Panel.Aqua : Color.white);
                TooltipHandler.TipRegion(r, Tips[i]);
                if (Widgets.ButtonInvisible(r)) Page(i);
            }
            if (rect.height > 485) Panel.Label(new Rect(rect.x + 14, rect.yMax - 45, nav - 20, 38), "Автор · Черчиль", Panel.Muted);
            bool personal = page <= 2;
            float top = rect.y;
            if (personal)
            {
                Color accent = s?.side == PathSide.Light ? Panel.LightSide
                    : s?.side == PathSide.Dark ? Panel.DarkSide
                    : s?.pact == true ? Panel.Soul : Panel.Aqua;
                Rect statusPanel = new Rect(x, top, w, 72);
                Widgets.DrawBoxSolid(statusPanel, Panel.Card);
                Widgets.DrawBoxSolid(new Rect(statusPanel.x, statusPanel.y, 3, statusPanel.height), accent);
                var who = new Rect(x + 10, top + 6, w * .40f, 34);
                string name = selected?.LabelShort ?? "Нет поселенцев";
                if (Widgets.ButtonText(who, name.Truncate(who.width - 46) + "  ▾")) Pick();
                TooltipHandler.TipRegion(who, "Сменить поселенца. При открытии вкладки выбранный на карте персонаж имеет приоритет.");
                if (s != null)
                {
                    float bx = who.xMax + 14, bw = Math.Max(30, w - (who.xMax - x) - 24);
                    var energy = new Rect(bx, top + 5, bw, 24);
                    Panel.Label(energy, "ЭНЕРГИЯ СИЛЫ   " + s.energy + " / 100", accent);
                    Widgets.DrawBoxSolid(new Rect(bx, top + 31, bw, 6), Panel.Slate);
                    Widgets.DrawBoxSolid(new Rect(bx, top + 31, bw * s.energy / 100f, 6), accent);
                    TooltipHandler.TipRegion(energy, "Восстанавливается 1 ед. за 250 тактов.");
                    if (s.pact)
                    {
                        Widgets.DrawBoxSolid(new Rect(bx, top + 41, bw, 4), Panel.Slate);
                        Widgets.DrawBoxSolid(new Rect(bx, top + 41, bw * s.souls / 100f, 4), Panel.Soul);
                    }
                    string discipline = s.discipline == ForceDiscipline.None ? "" : "   ·   " + Rules.DisciplineName(s.discipline);
                    Panel.Label(new Rect(x + 12, top + 45, w - 24, 23),
                        Words.Side(s.side) + discipline + "   ·   Души " + (s.pact ? s.souls.ToString() : "—") + "   ·   " + (s.pawn.Drafted ? "К БОЮ" : s.pawn.Map == Find.CurrentMap ? "НА КАРТЕ" : "ДРУГАЯ КАРТА"), Panel.Muted);
                }
                top += 80;
            }
            if (page == 2)
            {
                string[] filters = { "Открытые", "Свет", "Тьма", "Души", "Герои" };
                for (int i = 0; i < filters.Length; i++)
                {
                    var r = new Rect(x + i * w / filters.Length, top, w / filters.Length - 4, 33);
                    if (Widgets.ButtonText(r, filters[i])) { filter = i; view.Reset(); }
                    if (filter == i) Widgets.DrawBoxSolid(new Rect(r.x, r.yMax, r.width, 3), Panel.Aqua);
                }
                top += 44;
            }
            view.Draw(new Rect(x, top, w, rect.yMax - top), () =>
            {
                if (s == null && personal) { view.Note("На карте нет доступных поселенцев."); return; }
                switch (page)
                {
                    case 0: Force(s); break;
                    case 1: Souls(s); break;
                    case 2: Guide(s); break;
                    case 3: Senate(); break;
                    case 4: Help(); break;
                }
            });
        }
        private void Card(Progress s, int id)
        {
            bool open = Powers.Open(s, id);
            string state = Powers.Status(s, id);
            string title = Powers.Title(id) + (id >= 12 && id < 21 ? "   ·   " + Heroes.Nickname(id - 12) : "");
            view.Info(title, Powers.Details(id, s), Powers.Icon(id), Powers.Stats(id, s) + "\n" + state, open && s.energy >= Powers.Cost(id, s) && Powers.Next(s, id) <= GalacticGame.Now,
                id >= 6 && id <= 11 ? Panel.Soul : id >= 3 && id <= 5 ? Panel.DarkSide : Panel.LightSide);
        }
        private void Guide(Progress s)
        {
            view.Note("Выберите персонажа на карте и включите «К бою». Нажмите значок рядом с оружием. Для закрытых умений показаны эффекты на уровне открытия. Если подходящей цели нет, энергия сохранится.");
            int count = 0;
            for (int i = 0; i <= Powers.Dance; i++)
            {
                bool match = filter switch { 0 => Powers.Open(s, i), 1 => i < 3, 2 => i >= 3 && i < 6, 3 => i >= 6 && i < 12 || i == 21, _ => i >= 12 && i < 21 };
                if (match) { if(i>=Powers.Hero && i<Powers.Dance && filter==4)view.HeroOutfit(i-Powers.Hero); Card(s, i); count++; }
            }
            if (count == 0) view.Note("Пока нет открытых способностей. Выберите путь Силы или заключите договор душ. Остальные разделы показывают будущие умения.", true);
        }
        private void Force(Progress s)
        {
            var m = s.pawn.Map;
            var busy = Busy(s);
            if (s.heroIndex >= 0 && s.heroIndex < Heroes.All.Length)
            {
                view.Head("Особая способность героя");
                Card(s, Powers.Hero + s.heroIndex);
                if (s.pawn.LabelShort != Heroes.Nickname(s.heroIndex))
                    view.ActionRow("Вернуть позывной", "Позывной изменится на «" + Heroes.Nickname(s.heroIndex) + "». Имя и фамилия сохранятся.", () => G.ApplyHeroNickname(s), busy);
            }
            if (s.side == PathSide.None)
            {
                bool free = G.StartingChoiceAvailable;
                view.Head(free ? "Дар основателя · один бесплатный выбор" : "Выбор пути Силы");
                view.Note(free ? "Дар действует на одного поселенца в домашней колонии. Осталось " + (G.startDeadline > 0 ? Left(G.startDeadline) : "3 дня") + "." : "Завершите исследование «Изучение Силы» и положите голокрон на склад. Каждый выбор расходует один голокрон.");
                string reason = busy ?? Panel.Wait(s.nextSwitch) ?? (!m.IsPlayerHome ? "Нужна домашняя карта." : free ? null : Research("SW_ForceStudies") ?? Panel.Stock(m, "SW_Holocron", 1));
                foreach (var side in new[] { PathSide.Light, PathSide.Dark })
                {
                    var label = Words.Side(side);
                    view.ActionRow("Выбрать " + label, side == PathSide.Light ? "Лечение, защита и оглушение группы противников." : "Огненный разряд, высасывание сил и захват цели.", () => free ? G.StartPath(s, side) : G.Choose(s, side), reason, "Выбрать путь «" + label + "» для " + s.pawn.LabelShort + "? " + (free ? "Общий дар основателя будет использован." : "Будет потрачен один голокрон."));
                }
                if (free) view.ActionRow("Отказаться от дара", "Закрывает бесплатный выбор для всей колонии. Обычный путь через исследование останется.", () => G.SkipStart(), null, "Отказаться от дара для всей колонии?");
                view.Note("Свет и Тьма исключают друг друга. Договор душ доступен на любом пути. В разделе «Способности» можно сравнить обе ветки.");
                return;
            }
            int level = Rules.Level(s.xp);
            view.Head("Мастерство · уровень " + level + " из 5");
            view.Bar("Опыт " + s.xp + " / 600" + (level < 5 ? "    До уровня " + (level + 1) + " осталось " + (Powers.Levels[level + 1] - s.xp) : "   Максимум"), s.xp / 600f,
                s.side == PathSide.Dark ? Panel.DarkSide : Panel.LightSide);
            SoulMasteryUi.Holocrons(view, G, s);
            view.Head("Специализация");
            if (s.discipline != ForceDiscipline.None)
                view.Info(Rules.DisciplineName(s.discipline), Rules.DisciplineDescription(s.discipline), null,
                    "Постоянная специализация персонажа.", true, s.side == PathSide.Dark ? Panel.DarkSide : Panel.LightSide);
            else if (level < 3)
                view.Note("На 3-м уровне мастерства (180 опыта) откроется выбор специализации.", true);
            else if (s.side == PathSide.Light)
            {
                view.ActionRow("Страж Света", "Эгида перезаряжается быстрее; Ударная волна поражает больше целей и дольше оглушает.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Guardian), busy ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Закрепить специализацию «Страж Света»?");
                view.ActionRow("Консул Света", "Исцеление сильнее на 40%; Исцеление и Эгида требуют на 5 энергии меньше.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Consular), busy ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Закрепить специализацию «Консул Света»?");
            }
            else if (s.side == PathSide.Dark)
            {
                view.ActionRow("Мародёр Тьмы", "Атакующие способности наносят на 20% больше урона.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Marauder), busy ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Закрепить специализацию «Мародёр Тьмы»?");
                view.ActionRow("Инквизитор Тьмы", "Захват и Печать эха получают усиленный контроль противника.",
                    () => G.ChooseDiscipline(s, ForceDiscipline.Inquisitor), busy ?? (s.pawn.Drafted ? "Выберите специализацию вне режима «К бою»." : null),
                    "Закрепить специализацию «Инквизитор Тьмы»?");
            }
            bool meditating = MeditationTrainingUtility.HasMeditationJob(s.pawn);
            view.Note("Применение умений Силы даёт 8 опыта. Один час настоящей медитации даёт +35 опыта, не чаще раза в сутки. Суммарный прогресс сохраняется между сеансами.");
            view.Bar("Медитация · " + (meditating ? "идёт" : "не идёт") + " · " + s.meditationTrainingTicks + " / " + Rules.MeditationTrainingTicks + " тактов",
                s.meditationTrainingTicks / (float)Rules.MeditationTrainingTicks, Panel.Aqua);
            string train = G.TrainingBlock(s);
            view.ActionRow(
                meditating ? "Медитация уже идёт" : "Медитировать самостоятельно",
                "Запускает медитацию RimWorld или тренировку на месте. За полный игровой час начисляется +35 опыта. При ручном приказе расходуется 15 энергии один раз за цикл.",
                () => G.StartMeditationTraining(s, false),
                train,
                null,
                "Не удалось начать медитацию. Проверьте, что у персонажа есть доступный объект или место для медитации и он может прервать текущую работу.");

            var mentor = G.MeditationMentor(s);
            string mentorBlocked = train ?? (mentor == null ? "Нужен наставник того же пути: уровень 3+, не дальше 8 клеток." : null);
            view.ActionRow(
                "Медитировать с наставником",
                mentor == null ? "Наставник не найден рядом." : "Наставник — " + mentor.pawn.LabelShort + ". За час медитации начисляется +65 опыта.",
                () => G.StartMeditationTraining(s, true),
                mentorBlocked,
                null,
                "Не удалось начать медитацию с наставником. Проверьте условия и доступность медитации.");
            view.Head("Умения пути · применение на панели «К бою»");
            for (int i = 0; i < 6; i++) if (Rules.RequiredSide((AbilityId)i) == s.side) Card(s, i);
            view.ActionRow("Отречься от пути", "Опыт обнулится. Новый путь можно выбрать через три дня. Договор душ сохранится.", () => G.Renounce(s), busy ?? Panel.Wait(s.nextSwitch), "Сбросить весь опыт Силы у " + s.pawn.LabelShort + "?");
        }
        private void Souls(Progress s)
        {
            var busy = Busy(s);
            view.Head("Договор Пустоты");
            view.Note("После заключения договора убийство животного даёт 1 душу, человекоподобного противника — 2. Умения расходуют энергию. Души сохраняются. Путь Силы сохраняется.");
            if (!s.pact)
            {
                if (G.GiftAvailable)
                {
                    view.ActionRow("Принять дар", "Бесплатный договор и временная призрачная мантия. Осталось " + Left(G.giftUntil) + ".", () => G.AcceptGift(s), busy ?? (!s.pawn.Map.IsPlayerHome ? "Нужна домашняя карта." : null), "Передать дар демонов персонажу " + s.pawn.LabelShort + "?");
                    view.ActionRow("Отклонить дар", "Убирает это предложение для всей колонии.", () => G.RefuseGift(), null, "Отклонить текущий дар демонов?");
                }
                view.ActionRow("Заключить договор", "Потребуется одна призма душ со склада. Открывает укол души и призрачный танец.", () => G.Pact(s), busy ?? Research("SW_SoulStudies") ?? Panel.Stock(s.pawn.Map, "SW_SoulPrism", 1), "Потратить призму душ и заключить договор с " + s.pawn.LabelShort + "?");
            }
            else
            {
                int r = Rules.SoulLevel(s.souls);
                view.Bar("Ранг " + r + " из 4   ·   Души " + s.souls + " / 100" + (r < 4 ? "   ·   До следующего ранга " + (Powers.Ranks[r + 1] - s.souls) : ""), s.souls / 100f, new Color(.72f, .55f, 1f));
                SoulMasteryUi.Render(view, G, s);
                if (!s.baseMantleAwarded || !s.baseCrownAwarded) view.ActionRow("Облик Пустоты", "Мантия и корона появятся рядом. Наденьте их вручную. Награда выдаётся один раз.", () => G.ClaimSoulLook(s, false), busy);
                if (!s.ascMantleAwarded || !s.ascCrownAwarded) view.ActionRow("Вознесённый облик", "Второй комплект мантии и короны за достижение 100 душ. Души сохраняются.", () => G.ClaimSoulLook(s, true), busy ?? (s.souls < 100 ? "Необходимо 100 душ." : null));
            }
            view.Info("Резонанс душ", "Ранги открываются при 0, 20, 50 и 100 душах. Со второго ранга растут точность стрельбы и уклонение. С третьего увеличивается и скорость передвижения.");
            view.Head("Умения душ · применение на панели «К бою»");
            foreach (int i in new[] { 6, 21, 7, 10, 8, 11, 9 }) Card(s, i);
        }
        private void Senate()
        {
            view.Head("Галактический сенат");
            view.Note("Каждая присутствующая фракция и ваша колония имеют по одному голосу. Враждебные делегаты воздерживаются. Результат действует на домашние карты, при ничьей решение не принимается.");
            view.Info("Состояние заседания", G.SenateSummary());
            if (Rules.BallotOpen(G.vote, GalacticGame.Now, G.lastCouncil))
            {
                view.Note("До закрытия голосования " + Left(G.lastCouncil + 10 * Rules.TicksPerDay) + ".");
                view.ActionRow("Торговый коридор", "Снять блокаду поставок мода на 10 дней, ускорить очередную поставку.", () => G.Vote(0));
                view.ActionRow("Амнистия и деэскалация", "Снизить розыск на 20, улучшить отношения с Империей до +5.", () => G.Vote(1));
            }
            else view.Note("Голосование недоступно или ваш голос уже принят. Итог сохраняется после закрытия.");
        }
        private void Help()
        {
            view.ActionRow("Проверить установку", "Проверяет определения, текстуры и семь подключений Harmony, включая визуальный радиус способностей. Список модов, меняющих те же методы, попадёт в Player.log.", () =>
            {
                Find.WindowStack.Add(new Dialog_MessageBox(Diagnostics.Run(true), "Закрыть", title: "Проверка Галактики")); return true;
            });
            view.Head("Где найти команды");
            view.Info("Задания", "Внизу окна доступны вербовка героев, их лояльность и экспедиции в храм. Числа рядом с кнопками показывают количество предложений и предупреждений.");
            view.Info("Животные → Ездовые спутники", "Выберите поселенца и назначьте ему одно из ближайших свободных животных. Здесь же можно заказать питомца.");
            view.Info("История → Донесения", "В архиве можно искать по тексту последних двадцати доставленных донесений. Там же указан срок следующей доставки.");
            view.Info("Поселенец → Дроиды", "После исследования дроидотехники выберите одного поселенца вне режима «К бою». Кнопка «Дроиды» рядом с приказами управляет его модулями. Станции строятся в разделе «Архитектор → Производство».");
            view.Head("Первые шаги");
            view.Info("Личное окно адепта", "Выберите Джедая или Ситха на карте и нажмите «Сила» в панели команд. В «Развитии» смотрите прогресс, в «Способностях» выберите умение и наведите курсор на карточку. Набор вкладок зависит от персонажа.");
            view.Info("Как открыть умения", "Выберите поселенца, затем путь в разделе «Сила». В первые три дня новой колонии один выбор бесплатный. Позже изучите Силу и изготовьте голокрон. Независимую ветку открывает договор в разделе «Души».");
            view.Info("Как применить способность", "Выберите одного поселенца на карте и нажмите «К бою». Рядом с приказами появятся значки открытых умений. Наведите мышь для описания и визуального круга дальности. Число в углу показывает время до повторного применения. Секунды указаны для обычной скорости, часы и дни — по времени колонии.");
            view.Info("Как выбирается цель", "Нужна прямая видимость. Направленные умения требуют ручного выбора противника, союзника или точки. Личные умения действуют сразу. Если применение не удалось, энергия не списывается.");
            view.Info("Где дипломатия", "Внизу вкладки «Фракции» нажмите «Дипломатия галактики». Там можно отправить подарок, обострить отношения или ответить на ультиматум Галактической Империи.");
            view.Info("Галактика → Сенат", "Первое заседание через 18 дней, затем каждые 30 дней. Голосование длится 10 дней, игрок голосует не более одного раза. При −50 и ниже делегат воздерживается; Альянс и Синдикат голосуют за торговлю, Империя и Мандалорцы — за амнистию. Коридор защищает поставки мода 10 дней или амнистия снижает розыск на 20 и улучшает отношения до +5. При равенстве голосов изменений нет.");
            view.Info("Фракции → Контракты", "При +20 с синдикатом и отсутствии долга предложения охотников чередуются. Феннек — 3200, Босск — 2200, ИГ-11 — 1100 серебра за модуль. Следующее специальное предложение не раньше 45 дней. Феннек нанимается один раз, Босск прибудет с карабином «Клык». Поставьте модуль на склад и используйте прежнюю команду развёртывания боевого дроида после исследования дроидотехники.");
            view.Info("Война и влияние региона", "Имперские карательные рейды при отношениях −50 и ниже и выполнении условий колонии. Розыск сокращает интервал между рейдами. NPC-поселения могут менять владельца в кампаниях, если безопасны для передачи. Это симуляция на глобальной карте.");
            view.Info("Вооружение", "Герои и именные охотники имеют личные комплекты. ИГ-11 стреляет из встроенного карабина раз в 4 секунды с базовым уроном 11, дальность 12 клеток; модуль сохраняется при сворачивании. Переносной вариант и карабин «Клык» можно изготовить после резонансной инженерии. Бластерные импульсы летят как обычные снаряды, дроиды и шагоходы оставляют видимый энергетический трассер при прямом попадании.");
            view.Info("Экипаж танка и шагохода", "Разверните шагоход как прежде. Репульсорный танк доступен с дополнением GAW_Repulsor вместо обычного боевого дроида. Выделите технику → «Управление дроидом» → «Посадить члена экипажа». Поселенец сам подойдёт к машине. В кабине два места: первый дееспособный — пилот, второй может быть стрелком. Пацифист может водить, но не стреляет. Без пилота ваша техника не движется и не стреляет. Один пилот стреляет медленнее (раз в 8 с), с отдельным стрелком — раз в 5 с. Если владелец внутри, используйте перемещение, удержание или атаку вместо следования за ним. Высаживайте через то же меню. Сворачивание с экипажем запрещено; при уничтожении или обездвиживании экипаж покидает машину. Вражеская техника остаётся автономной.");
            view.Head("Подбор снаряжения");
            view.Info("С чего начать производство", "Изучите «Галактические материалы», затем «Бластерную инженерию». На механическом или высокоточном станке добавьте задание на DL-44 либо винтовку. Если задание недоступно, проверьте исследование и запас дюрастали и улучшенных электронных деталей.");
            view.Info("Бой в помещениях", "DL-44 удобен для первого бойца. Переносной карабин ИГ выпускает по три импульса и особенно точен вблизи, но достаёт лишь на 16 клеток. Прикрывайте стрелка с фланга. Встроенное оружие ИГ-11 работает отдельно.");
            view.Info("Удержание линии", "Обычная винтовка достаёт на 34 клетки. Для средней дистанции подойдёт EE-3 Бобы Фетта. «Клык» Босска медленнее готовит очередь, зато пробивает броню лучше. Тяжёлая винтовка DLT-19 даёт пять выстрелов подряд, поэтому прикрывайте его во время перезарядки.");
            view.Info("Дальний огонь", "Винтовка Феннек достаёт на 41 клетку и долго готовит одиночный выстрел. Разместите её за укрытием с открытой линией огня. Разведчик с карабином стреляет чаще на дистанции до 38 клеток. Против прорвавшихся врагов держите рядом бойца с пистолетом.");
            view.Info("Мечи и броня", "Цвет базового меча не меняет характеристики. Парные клинки удобны против лёгких целей, тяжёлый клинок лучше пробивает броню. У тяжёлого штурмовика выше защита от острых атак, у бескарского доспеха — от жара. Проверяйте покрытие частей тела и качество конкретной вещи.");
            view.Info("Кузня Мандалора", "Для продвижения исследований нужны действующие кланы и отношения с ними не ниже +20. Для WESTAR изучите «Оружейное искусство Мандалора», для цветных комплектов — «Арсенал кланов». Выберите задание в мандалорской кузне. Все десять расцветок кланового доспеха равноценны. Для улучшенного доспеха требуется «Обработка бескара».");
            view.Info("Цена изготовления", "Перед заказом партии сравните расход материалов и время работы в подробностях рецепта. Базовая стоимость предмета не гарантирует выручку у торговца. На цену влияют качество, состояние и условия сделки.");
            view.Info("Оплата и материалы", "Используются незапрещённые предметы на складе домашней карты, которые никто не зарезервировал. Для личных действий важна карта персонажа, для найма и дипломатии — открытая карта.");
        }
    }
}
