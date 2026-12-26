using System;
using System.Linq;
using RimWorld;
using Verse;

namespace SWGalactic
{
    // Open from the Factions footer. Do not skip vanilla drawing or wrap other mods in a GUI group.
    internal static class GalacticDiplomacy
    {
        internal static void Render(GalacticGame g, Panel p)
        {
            var m = Find.CurrentMap;
            string home = m != null && m.IsPlayerHome ? null : "Откройте карту своей колонии.";
            p.Head("Галактические фракции");
            p.Note("Политическая ориентация: " + Words.Side(g.politicalAlignment) + ".");
            p.Note(home ?? ("Серебро на складе · " + GalacticGame.Count(m, "Silver") + "   /   " + (Panel.Wait(g.nextDiplomacy) ?? "Можно вести переговоры")), home != null);
            p.Note("У подарков и конфликтов общий срок ожидания — 5 игровых суток. Ответ на ультиматум доступен отдельно.");
            var factions = Find.FactionManager.AllFactionsVisible.Where(f => ModContent.OurFaction(f) && !f.IsPlayer && !f.defeated).ToList();
            var dominion = factions.FirstOrDefault(f => f.def.defName == "SW_FactionDominion");
            if (g.EnvoyAvailable && dominion != null)
            {
                int fee = dominion.PlayerGoodwill >= 75 ? 0 : 450;
                p.Head("Ультиматум Империи · " + Heroes.Nickname(0));
                p.Note("Осталось " + Powers.Time(g.envoyUntil - GalacticGame.Now) + ". Выбрать ответ можно один раз.", true);
                p.ActionRow("Заключить союз", "Поднять отношения до +75 или сохранить более высокое значение. Цена — " + fee + " серебра.", () => g.ResolveEnvoy(m, true), home ?? Panel.Stock(m, "Silver", fee), "Принять условия Империи? Расход серебра — " + fee + ".");
                p.ActionRow("Объявить войну", "Отношения упадут до −100. Возможны нападения Галактической Империи.", () => g.ResolveEnvoy(m, false), home, "Объявить войну Галактической Империи?");
            }
            if (factions.Count == 0) p.Note("В этом мире нет доступных галактических фракций. Их можно добавить при создании мира. Закройте это окно, чтобы вернуться к общему списку.");
            foreach (var f in factions)
            {
                string relation = f.PlayerRelationKind == FactionRelationKind.Hostile ? "вражда" : f.PlayerRelationKind == FactionRelationKind.Ally ? "союз" : "нейтралитет";
                string name = f.Name;
                if (name == "Galactic Empire" || name == "Rebel Alliance" || name == "Hutt Cartel") name = f.def.label;
                p.Head(name + "   ·   " + relation + "   ·   " + f.PlayerGoodwill.ToString("+0;-0;0"));
                p.Note(f.def.description ?? f.def.label);
                string wait = home ?? Panel.Wait(g.nextDiplomacy);
                string plus = wait ?? (f.PlayerGoodwill >= 100 ? "Отношения уже на максимуме." : !f.CanChangeGoodwillFor(Faction.OfPlayer, 25) ? "Эта фракция не принимает подарки." : Panel.Stock(m, "Silver", 350));
                string minus = wait ?? (f.PlayerGoodwill <= -100 ? "Отношения уже на минимуме." : !f.CanChangeGoodwillFor(Faction.OfPlayer, -50) ? "Отношения сейчас нельзя ухудшить." : null);
                p.ActionRow("Отправить подарок", "350 серебра. Отношения улучшатся на 25, максимум до +100.", () => g.Diplomacy(m, f, true), plus, "Отправить 350 серебра фракции «" + name + "»?");
                p.ActionRow("Объявить конфликт", "Отношения ухудшатся на 50, минимум до −100. Возможна война.", () => g.Diplomacy(m, f, false), minus, "Обострить отношения с фракцией «" + name + "»?");
                if (f.def.defName == "SW_FactionSyndicate")
                {
                    p.Note("Найм и заказы открыты при отношениях выше −50; торговые технологии смотрите в исследованиях.");
                    IntegratedFactionPages.RenderDebt(g, p, m);
                    string hunt = CartelBountyHunts.Status(g);
                    if (hunt != null) p.Note(hunt, true);
                }
                if (f.def.defName == CisFactionSystems.FactionId)
                    p.Note("Технологии КНС: от +20; промышленные заказы: выше −50; при −50 и ниже возможны налёты.");
            }
        }
    }
}
