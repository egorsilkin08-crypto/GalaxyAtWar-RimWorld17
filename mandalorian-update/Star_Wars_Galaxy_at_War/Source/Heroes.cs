using System.Collections.Generic;
using RimWorld;
using Verse;

namespace SWGalactic
{
    public sealed class Hero
    {
        public string Name, Call, Clan, Weapon, Hediff, Armor, Headgear;
        public int Price, XP;
        public PathSide Side;
        public Dictionary<SkillDef, int> Skills;
        public Hero(string n, string call, string clan, string weapon, int price, PathSide side, int xp, SkillDef sk, int level, string hed = null, string armor = null, string headgear = null)
        {
            Name = n;
            Call = call;
            Clan = clan;
            Weapon = weapon;
            Price = price;
            Side = side;
            XP = xp;
            Skills = new Dictionary<SkillDef, int>
            {
                {
                    sk,
                    level
                }
            };
            Hediff = hed;
            Armor = armor;
            Headgear = headgear;
        }
    }

    public static class Heroes
    {
        // Original archetypes: no existing film/game character models or copied artwork.
        // Fan-reference nicknames only; pawn identities, sprites, equipment and skills remain original.
        public static string Nickname(int index)
        {
            switch (index)
            {
                case 0: return Words.T("Darth Vader", "Дарт Вейдер");
                case 1: return Words.T("Luke Skywalker", "Люк Скайуокер");
                case 2: return Words.T("Darth Sidious", "Дарт Сидиус");
                case 3: return Words.T("Obi-Wan Kenobi", "Оби-Ван Кеноби");
                case 4: return Words.T("Yoda", "Йода");
                case 5: return Words.T("Darth Maul", "Дарт Мол");
                case 6: return Words.T("Ahsoka Tano", "Асока Тано");
                case 7: return Words.T("Han Solo", "Хан Соло");
                case 8: return "Черчиль";
                default: return "";
            }
        }

        public static string SpecialName(int index)
        {
            string[] en =
            {
                "Iron command",
                "Dawn's blessing",
                "Ash storm",
                "Mentor's lesson",
                "Sage's restoration",
                "Twin-edge strike",
                "Wanderer's guard",
                "Pilot's precision",
                "Council speech"
            };
            string[] ru =
            {
                "Железный приказ",
                "Благословение рассвета",
                "Буря пепла",
                "Урок наставника",
                "Исцеление мудреца",
                "Удар двух клинков",
                "Защита странницы",
                "Точность пилота",
                "Речь сената"
            };
            return index >= 0 && index < en.Length ? Words.T(en[index], ru[index]) : "";
        }

        public static readonly Hero[] All =
        {
            new Hero("Варек", "Железный регент", "Сол", "SW_LightsaberRed", 2600, PathSide.Dark, 350, SkillDefOf.Melee, 15, "SW_Ironkin", armor: "SW_HeroVarekArmor", headgear: "SW_HeroVarekHeadgear"),
            new Hero("Лиор", "Странник рассвета", "Венн", "SW_LightsaberBlue", 2100, PathSide.Light, 180, SkillDefOf.Melee, 13, "SW_Sandkin", armor: "SW_HeroLiorArmor", headgear: "SW_HeroLiorHeadgear"),
            new Hero("Серев", "Старейшина пепла", "Тал", "SW_ResonanceGlaive", 2950, PathSide.Dark, 600, SkillDefOf.Intellectual, 16, "SW_Ironkin", armor: "SW_HeroSerevArmor", headgear: "SW_HeroSerevHeadgear"),
            new Hero("Арен", "Тихий наставник", "Ро", "SW_LightsaberGreen", 2400, PathSide.Light, 350, SkillDefOf.Social, 15, "SW_Frostkin", armor: "SW_HeroArenArmor", headgear: "SW_HeroArenHeadgear"),
            new Hero("Айрен", "Мудрец рощи", "Ваал", "SW_TrainingStaff", 2200, PathSide.Light, 600, SkillDefOf.Intellectual, 17, "SW_Frostkin", armor: "SW_HeroIyrenArmor", headgear: "SW_HeroIyrenHeadgear"),
            new Hero("Марек", "Двойной клинок", "Драал", "SW_DoubleBlade", 3000, PathSide.Dark, 350, SkillDefOf.Melee, 16, "SW_Sandkin", armor: "SW_HeroMarekArmor", headgear: "SW_HeroMarekHeadgear"),
            new Hero("Асира", "Странница", "Нокс", "SW_CurvedBlade", 2500, PathSide.Light, 180, SkillDefOf.Melee, 14, "SW_Starborn", armor: "SW_HeroAsiraArmor", headgear: "SW_HeroAsiraHeadgear"),
            new Hero("Келлан", "Вольный пилот", "Дрифт", "SW_PulseCarbine", 2150, PathSide.None, 0, SkillDefOf.Shooting, 16, "SW_Starborn", armor: "SW_HeroKellanArmor", headgear: "SW_HeroKellanHeadgear"),
            new Hero("Черчиль", "Великая сигара", "Советник", "SW_GreatCigar", 950, PathSide.None, 0, SkillDefOf.Social, 18, armor: "SW_HeroChurchillArmor", headgear: "SW_HeroChurchillHeadgear")
        };
    }
}
