using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    internal sealed class ColonyDialog : Window
    {
        private readonly Panel view = new Panel();
        private readonly ColonyPage page;
        private readonly GalacticGame G;
        private Pawn selected;
        private string query = "";
        private static readonly string[] Names = { "Вербовка героев", "Лояльность героев", "Экспедиции в храм", "Ездовые спутники", "Донесения разведки", "Личные дроиды", "Дипломатия галактики", "Галактические контракты" };
        public ColonyDialog(ColonyPage page, Pawn owner = null)
        {
            this.page = page;
            G = GalacticGame.Get;
            selected = owner ?? Find.Selector.SingleSelectedThing as Pawn;
            doCloseX = true;
            doCloseButton = false;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(800, UI.screenWidth - 20), Math.Min(640, UI.screenHeight - 32));
        private static string Research(string id) => GalacticGame.HasResearch(id) ? null : "Нужно исследование «" + (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id)?.label ?? id) + "».";
        private static string Busy(Progress s) => GalacticGame.Active(s?.pawn) ? null : "Поселенец должен быть на карте, в сознании и под вашим контролем.";
        private static string Left(int tick) => Powers.Time(tick - GalacticGame.Now);
        public override void DoWindowContents(Rect r)
        {
            if (G == null || G != GalacticGame.Get) { Close(); return; }
            Panel.Footer(r, () => Close());
            r = Panel.AboveFooter(r);
            float titleWidth = r.width - 42;
            float titleHeight = Math.Max(34, Panel.Measure(Names[(int)page].ToUpperInvariant(), titleWidth - 22) + 10);
            Rect titlePanel = new Rect(r.x, r.y, titleWidth, titleHeight);
            Widgets.DrawBoxSolid(titlePanel, Panel.Card);
            Color titleAccent = page == ColonyPage.Diplomacy ? Panel.Amber
                : page == ColonyPage.Reports ? Panel.Aqua
                : page == ColonyPage.Droids ? Panel.Good
                : page == ColonyPage.Loyalty ? Panel.Warning
                : page == ColonyPage.Contracts ? Panel.Amber : Panel.LightSide;
            Widgets.DrawBoxSolid(new Rect(titlePanel.x, titlePanel.y, 4, titlePanel.height), titleAccent);
            Panel.Label(new Rect(titlePanel.x + 14, titlePanel.y, titlePanel.width - 22, titlePanel.height), Names[(int)page].ToUpperInvariant(), titleAccent);
            r.yMin += titleHeight + 8;

            if (page == ColonyPage.Reports)
            {
                var old = query;
                Panel.Label(new Rect(r.x, r.y, 65, 32), "Поиск", Panel.Muted);
                query = Widgets.TextField(new Rect(r.x + 65, r.y, r.width - 160, 32), query);
                if (Widgets.ButtonText(new Rect(r.xMax - 90, r.y, 90, 32), "Сбросить")) query = "";
                if (query != old) view.Reset();
                r.yMin += 42;
            }
            if (page == ColonyPage.Companions || page == ColonyPage.Expedition)
            {
                var map = Find.CurrentMap;
                if (map == null) { Widgets.Label(r, "Откройте карту колонии."); return; }
                var people = map.mapPawns.FreeColonistsSpawned.Where(p => p.Faction == Faction.OfPlayer && !p.Dead)
                    .OrderByDescending(GalacticGame.Active).ThenBy(p => p.LabelShort).ToList();
                if (!people.Contains(selected)) selected = people.FirstOrDefault();
                if (selected == null) { Widgets.Label(r, "На текущей карте нет доступных поселенцев."); return; }
                string role = page == ColonyPage.Companions ? "Всадник" : "Руководитель";
                if (Widgets.ButtonText(new Rect(r.x, r.y, r.width, 34), role + "   ·   " + selected.LabelShort + "   ▾"))
                {
                    var opts = people.Select(p => new FloatMenuOption(p.LabelShort + (GalacticGame.Active(p) ? "" : " · недоступен"), () => { selected = p; view.Reset(); })).ToList();
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
                r.yMin += 44;
            }
            view.Draw(r, () =>
            {
                switch (page)
                {
                    case ColonyPage.Diplomacy: GalacticDiplomacy.Render(G, view); break;
                    case ColonyPage.Contracts: Contracts(); break;
                    case ColonyPage.Heroes: Recruit(); break;
                    case ColonyPage.Loyalty: Loyalty(); break;
                    case ColonyPage.Expedition: Expedition(G.For(selected)); break;
                    case ColonyPage.Companions: Animals(G.For(selected)); break;
                    case ColonyPage.Reports: Reports(); break;
                    case ColonyPage.Droids:
                        if (!GalacticGame.Active(selected) || selected.Drafted || selected.Map != Find.CurrentMap)
                        { view.Note("Выберите владельца дроидов вне режима «К бою».", true); break; }
                        view.Note("Владелец · " + selected.LabelShort);
                        Droids(G.For(selected)); break;
                }
            });
        }
        private void Contracts()
        {
            Map map = Find.CurrentMap;
            view.Head("Галактические контракты");
            if (G.activeContract == null)
            {
                view.Note("Сейчас нет активного запроса. Фракции присылают новые контракты примерно раз в месяц.");
                if (G.nextContract > GalacticGame.Now)
                    view.Note("Следующий запрос может поступить через " + Left(G.nextContract) + ".");
                return;
            }

            var faction = G.ContractFaction;
            string factionName = faction?.Name ?? G.activeContract.factionDef;
            view.Head(factionName + "   ·   " + G.ContractTitle);
            view.Note(G.ContractDescription + "\nСрок ответа: " + Left(G.activeContract.expiry) + ".");
            view.Info("Требования", G.ContractCostText, null, "Учитываются только доступные и незарезервированные предметы на складе домашней карты.", true, Panel.Amber);
            view.Info("Награда", G.ContractRewardText, null, "Точный эффект указан в награде; отношения не превышают +100.", true, Panel.Good);
            view.ActionRow("Выполнить контракт", "Передать ресурсы и получить награду. Все требования проверяются до списания предметов.",
                () => G.CompleteContract(map), G.ContractBlockReason(map),
                "Выполнить контракт с фракцией «" + factionName + "»?");
            view.ActionRow("Отклонить контракт", "Следующий запрос поступит позже. Для дани, проверки и долга последствия отказа указаны в описании.",
                () => G.DeclineContract(), null, "Отклонить текущий контракт?");
        }

        private void Reports()
        {
            view.Head("Получено · " + G.deliveredReports + "     В пути · " + G.reports.Count);
            if (G.reports.Count > 0)
            {
                int next = G.reports.Min(t => t.due);
                view.Note(next <= GalacticGame.Now ? "Ожидается доставка." : "Ближайшая доставка через " + Left(next) + ".");
            }
            view.Note("Здесь хранятся последние 20 донесений. Наблюдения обычно поступают с задержкой в 7–14 игровых дней.");
            string term = (query ?? "").Trim();
            int found = 0;
            for (int i = G.reportArchive.Count - 1; i >= 0; i--)
            {
                var item = G.reportArchive[i];
                string title = "Донесение №" + (G.deliveredReports - G.reportArchive.Count + i + 1) + "   ·   День наблюдения " + (item.observed / Rules.TicksPerDay + 1);
                if (!item.ru.Contains(term, StringComparison.OrdinalIgnoreCase) && !title.Contains(term, StringComparison.OrdinalIgnoreCase)) continue;
                view.Info(title, item.ru); found++;
            }
            if (found == 0) view.Note(term.Length == 0 ? "Пока нет доставленных донесений." : "Совпадений нет. Измените запрос или сбросьте поиск.");
        }
        private void Droids(Progress s)
        {
            view.Head("Личные дроиды · " + s.Droids + " из " + Rules.MobileDroidLimit);
            view.Note("Модуль на складе разворачивается в отдельного дроида на карте. Нажмите на самого дроида: «Переместить», «Следовать», «Удерживать». Боевые модели могут выбрать цель. Исправного дроида можно свернуть.");
            string[] names = { "Научный дроид", "Ремонтный дроид", "Боевой дроид", "Шагоход", "Разведывательный зонд" };
            string[] details = { "Следует за владельцем и помогает текущему исследованию.", "Восстанавливает 5 прочности здания или 4 ед. повреждения дружественного дроида в пределах 12 клеток.", "Стреляет по выбранному врагу или защищает мобилизованного владельца: 9 урона раз в 5 с, 10 клеток.", "Шагоход: 14 урона, дальность 12 клеток. Требуется пилот; с отдельным стрелком стреляет раз в 5 с, в одиночку — раз в 8 с. Экипаж через меню управления на карте.", "Быстрый разведчик без оружия. Видимые им враги в 9 клетках получают на 20% больше урона от мобильных боевых дроидов. Бонус не суммируется." };
            foreach (DroidRole role in Enum.GetValues(typeof(DroidRole)))
            {
                int i=(int)role,count=s.DroidCount(role);
                string id=GalacticGame.DeploymentModule(s.pawn.Map,role);
                view.Head(names[i] + "   ·   " + count);
                string reason=Busy(s) ?? Research("SW_DroidEngineering") ?? (role==DroidRole.Walker?Research("SW_WarEngineering"):null)
                    ?? (s.Droids>=Rules.MobileDroidLimit?"Все места заняты.":Panel.Stock(s.pawn.Map,id,1));
                view.ActionRow("Развернуть",(id == "SW_HunterRobotModule" ? "ИГ-11: 11 урона раз в 4 с, дальность 12 клеток. Используется особый модуль." : details[i]),()=>G.Deploy(s,role),reason);
                if(count>0)view.ActionRow("Свернуть","Возвращает только исправного дроида на его текущей клетке. Повреждённые, отсутствующие на карте и занятые экипажем не сворачиваются.",()=>G.RecoverDroid(s,role),Busy(s));
            }
            view.Info("Старые стационарные станции","Ранее построенные установки продолжают работать от сети. Новые личные дроиды — отдельные подвижные юниты.");

        }
        private void Animals(Progress s)
        {
            view.Head("Спутник · " + (s.mount?.LabelShort ?? "не выбран"));
            view.Note("Вьючный спутник даёт +0,65 к скорости передвижения. Если расстояние превысит 14 клеток, животное потеряет сознание или вы назначите другого хозяина, связь прервётся.");
            if (s.mount == null)
            {
                var mounts = G.AvailableMounts(s).ToList();
                if (mounts.Count == 0) view.Note("В пределах 7 клеток нет свободного вьючного спутника. Подведите поселенца к приручённому животному мода. Если у животного уже есть хозяин, выберите его всадником.", true);
                foreach (var animal in mounts)
                {
                    int distance = (int)Math.Ceiling(s.pawn.Position.DistanceTo(animal.Position));
                    view.ActionRow("Назначить", animal.LabelShort + "   ·   " + animal.def.label + "   ·   до " + distance + " кл.", () => G.Mount(s, animal), Busy(s), failure: "Животное отошло или уже занято.");
                }
            }
            else view.ActionRow("Отпустить спутника", "Убирает бонус скорости и освобождает животное для другого всадника. Оно остаётся в колонии.", () => G.Dismount(s));
            view.Head("Доставка животных");
            view.ActionRow("Выбрать животное", "Цена зависит от вида (от 180 до 2800 серебра). Животное появится рядом с выбранным поселенцем. Заказ доступен раз в 5 дней. Для езды подходят только вьючные виды.", () =>
            {
                var options = DefDatabase<PawnKindDef>.AllDefsListForReading.Where(k => ModContent.Kind(k) && Rules.AnimalPrice(k.defName)>0).Select(k => new FloatMenuOption(k.LabelCap + (k.race.race.packAnimal ? " · ездовой" : " · питомец") + " · " + Rules.AnimalPrice(k.defName) + " серебра", () =>
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Заказать животное «" + k.label + "» за " + Rules.AnimalPrice(k.defName) + " серебра для " + s.pawn.LabelShort + "?", () =>
                    {
                        if (!G.AcquireAnimal(s.pawn, k.defName)) Messages.Message("Не удалось доставить животное. Проверьте серебро и свободные клетки рядом.", MessageTypeDefOf.RejectInput, false);
                    }));
                })).ToList();
                if (options.Count == 0) return false;
                Find.WindowStack.Add(new FloatMenu(options)); return true;
            }, Busy(s) ?? Research("SW_Xenobiology") ?? Panel.Wait(G.nextAnimal) ?? Panel.Stock(s.pawn.Map, "Silver", 180));
        }
        private void Recruit()
        {
            var map = Find.CurrentMap;
            view.Head("Вербовка · " + G.recruited.Count + " из " + Heroes.All.Length + " героев");
            view.Note("После письма у вас есть 10 дней на ответ. Личному кораблю нужна свободная площадка 5×5 или 7×7 клеток без крыши в пределах 25 клеток от центра карты. Цена указана в серебре.");
            if (G.offers.Count == 0) view.Note("Новых предложений пока нет. Умения всех героев можно посмотреть в разделе «Галактика → Способности → Герои».");
            foreach (var offer in G.offers.ToList())
            {
                var h = Heroes.All[offer.hero]; var skill = h.Skills.First();
                string title = Heroes.Nickname(offer.hero) + " · " + h.Call;
                string gear = DefDatabase<ThingDef>.GetNamedSilentFail(h.Weapon)?.label ?? "—";
                view.Head(title);
                view.HeroOutfit(offer.hero);
                string shipId=Rules.HeroShip(offer.hero);
                var ship=DefDatabase<ThingDef>.GetNamedSilentFail(shipId);
                view.Info(ship?.label??"Личный корабль","Персональный корабль доставляет героя на карту; после высадки исчезает, не является управляемым транспортом.",
                    ContentFinder<Texture2D>.Get(Rules.ShipTexture(shipId),false));
                view.Note("Путь · " + Words.Side(h.Side) + "     " + skill.Key.LabelCap + " · " + skill.Value + "     Оружие · " + gear);
                int id = Powers.Hero + offer.hero;
                view.Info(Powers.Title(id), Powers.Details(id), Powers.Icon(id), Powers.Stats(id));
                view.ActionRow("Нанять за " + h.Price, "Личная экипировка входит в стоимость. До отлёта " + Left(offer.expiry) + ".", () => G.Recruit(offer, map), Panel.Stock(map, "Silver", h.Price), "Нанять героя «" + Heroes.Nickname(offer.hero) + "» за " + h.Price + " серебра?", "Посадка не удалась. Проверьте место для челнока и серебро.");
            }
            view.Head("Особое предложение · Дин Джарин");
            view.Note("Охотник за головами присоединится один раз после изучения традиций Мандалора и восстановления доверия к кланам. Он прибывает в бескаровой броне со шлемом и ВЕСТАР-34.");
            var mandalorianFaction = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f != null && !f.defeated && f.def?.defName == "SW_FactionMandalorians");
            string dinBlock = G.dinDjarinRecruited ? "Уже присоединился"
                : mandalorianFaction == null || mandalorianFaction.PlayerGoodwill < 0 ? "Нужны нейтральные отношения с мандалорцами"
                : Research("SW_MandalorianTraditions") ?? Panel.Stock(map, "Silver", 4200);
            view.ActionRow("Пригласить Дина Джарина · 4200 серебра", "Однократное предложение. Требуются традиции Мандалора, нейтральные отношения и площадка для шаттла.",
                () => G.RecruitDinDjarin(map), G.dinDjarinRecruited ? "Уже присоединился" : dinBlock,
                "Пригласить Дина Джарина за 4200 серебра?", "Не удалось организовать прибытие. Проверьте исследование, отношения, серебро и посадочную площадку.");

            view.Head("Вербовка штурмовиков");
            view.Note("Вольные ветераны Галактической Империи: обычные управляемые поселенцы, не требуют отдельного DLC. Одно пополнение каждые 5 дней; транспортная площадка 7×7 без крыши.");
            foreach(var role in Enum.GetValues<TrooperRole>().Where(x=>x!=TrooperRole.None))
            {
                var selectedRole=role; int price=Rules.TrooperPrice(role);
                view.Info(Rules.TrooperName(role),Rules.TrooperDescription(role),ContentFinder<Texture2D>.Get("SWGAW/Weapons/"+Rules.TrooperWeapon(role).Substring(3),false));
                view.ActionRow("Нанять за "+price,"Снаряжение и доставка включены.",()=>G.RecruitTrooper(map,selectedRole),
                    Research(Rules.TrooperResearch(role))??Panel.Wait(G.nextTrooperRecruit)??Panel.Stock(map,"Silver",price),
                    "Нанять "+Rules.TrooperName(role)+" за "+price+" серебра?","Не удалось нанять: проверьте свободное место посадки, исследование и серебро.");
            }
        }
        private void Loyalty()
        {
            view.Head("Лояльность");
            view.Note("При настроении ниже 25% герой может задуматься об уходе. После предупреждения поднимите настроение до 30% за 5 дней или укрепите лояльность за серебро.");
            var risks = G.states.Where(t => t.loyaltyDue > 0 && t.pawn != null && !t.pawn.Dead && t.pawn.Faction == Faction.OfPlayer).ToList();
            if (risks.Count == 0) view.Note("Сейчас никто не собирается уходить.");
            foreach (var t in risks) view.ActionRow("Укрепить за 200", t.pawn.LabelShort + " · до решения " + Left(t.loyaltyDue) + ". Снимает текущее предупреждение.", () => G.ReinforceLoyalty(t), Busy(t) ?? Panel.Stock(t.pawn.Map, "Silver", 200));
        }
        private void Expedition(Progress s)
        {
            view.Head("Экспедиции в храм · завершено " + G.explored);
            view.ActionRow("Отправить в храм", "На экспедицию уйдёт " + Rules.ExpeditionPrice + " серебра. Находки появятся рядом с руководителем. Награда — кристалл Силы и 1–2 голокрона. Шанс найти призму душ — 35%, ситхский голокрон — 25%. Раз в 5 дней.", () => G.Explore(s.pawn), Busy(s) ?? Research("SW_ForceStudies") ?? Panel.Wait(G.nextExploration) ?? Panel.Stock(s.pawn.Map, "Silver", Rules.ExpeditionPrice), "Потратить " + Rules.ExpeditionPrice + " серебра на экспедицию?");
        }
    }
}
