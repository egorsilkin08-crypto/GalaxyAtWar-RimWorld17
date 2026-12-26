using System;
using UnityEngine;
using Verse;
using RimWorld;

namespace SWGalactic
{
    internal sealed class Panel
    {
        public static readonly Color Aqua = new Color(.40f, .87f, .95f);
        public static readonly Color Amber = new Color(1f, .77f, .41f);
        public static readonly Color Muted = new Color(.76f, .83f, .88f);
        public static readonly Color Slate = new Color(.075f, .105f, .145f, .98f);
        public static readonly Color Card = new Color(.055f, .082f, .12f, .96f);
        public static readonly Color CardRaised = new Color(.105f, .15f, .20f, .98f);
        public static readonly Color Border = new Color(.24f, .34f, .40f, .72f);
        public static readonly Color LightSide = new Color(.38f, .82f, 1f);
        public static readonly Color DarkSide = new Color(1f, .36f, .32f);
        public static readonly Color Soul = new Color(.72f, .55f, 1f);
        public static readonly Color Good = new Color(.47f, .88f, .65f);
        public static readonly Color Warning = new Color(1f, .68f, .34f);

        private Vector2 scroll;
        private float height = 900, y, w;
        private GameFont font;
        private TextAnchor anchor;
        private Color tint;

        public void Reset() { scroll = Vector2.zero; height = 0; }

        public void Draw(Rect rect, Action render)
        {
            font = Text.Font;
            anchor = Text.Anchor;
            tint = GUI.color;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (rect.height < 12 || rect.width < 80) { Text.Font = font; Text.Anchor = anchor; GUI.color = tint; return; }
            w = Math.Max(1, rect.width - 22);
            y = 0;
            scroll.x = 0;
            scroll.y = Math.Clamp(scroll.y, 0f, Math.Max(0f, height - rect.height));
            Widgets.BeginScrollView(rect, ref scroll, new Rect(0, 0, w, Math.Max(rect.height, height)));
            try
            {
                render();
                height = y + 10;
            }
            finally
            {
                Widgets.EndScrollView();
                Text.Font = font;
                Text.Anchor = anchor;
                GUI.color = tint;
            }
        }

        public static void Label(Rect rect, string text, Color color, TextAnchor pos = TextAnchor.MiddleLeft)
        {
            var a = Text.Anchor;
            var f = Text.Font;
            var c = GUI.color;
            Text.Font = GameFont.Small;
            Text.Anchor = pos;
            GUI.color = color;
            Widgets.Label(rect, text);
            Text.Anchor = a;
            Text.Font = f;
            GUI.color = c;
        }

        internal static float Measure(string text, float width)
        {
            var f = Text.Font;
            Text.Font = GameFont.Small;
            try { return Math.Max(23, Text.CalcHeight(text ?? "", Math.Max(1, width)) + 4); }
            finally { Text.Font = f; }
        }
        private float H(string text, float width) => Measure(text, width);

        // Reserve a footer outside the scroll viewport; never use the native overlay button.
        internal const float FooterHeight = 46f;
        internal static Rect AboveFooter(Rect rect) => new Rect(rect.x, rect.y, rect.width, Math.Max(0f, rect.height - FooterHeight));
        internal static void Footer(Rect rect, Action close)
        {
            Rect foot = new Rect(rect.x, rect.yMax - FooterHeight + 4, rect.width, FooterHeight - 4);
            Widgets.DrawBoxSolid(foot, Slate);
            Widgets.DrawBoxSolid(new Rect(foot.x, foot.y, foot.width, 1), Border);
            float bw = Math.Min(156f, foot.width - 16f);
            Rect btn = new Rect(foot.center.x - bw / 2f, foot.y + 5, bw, 32);
            if (Widgets.ButtonText(btn, "Закрыть")) close();
        }
        internal static void Meter(Rect rect, string title, float fraction, Color color)
        {
            Label(new Rect(rect.x, rect.y, rect.width, rect.height - 9), title, color);
            Rect track = new Rect(rect.x, rect.yMax - 6, rect.width, 6);
            Widgets.DrawBoxSolid(track, Slate);
            float value = Math.Clamp(fraction, 0f, 1f);
            if (value > 0) Widgets.DrawBoxSolid(new Rect(track.x, track.y, track.width * value, track.height), color);
        }

        public void Head(string title, Color? accent = null)
        {
            float h = H(title, w - 30);
            Rect r = new Rect(0, y + 4, w, h + 8);
            Widgets.DrawBoxSolid(r, Slate);
            Color edge = accent ?? Aqua;
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, 3, r.height), edge);
            Label(new Rect(13, r.y, w - 24, r.height), title, edge);
            y += r.height + 8;
        }

        public void Note(string line, bool alert = false)
        {
            float h = H(line, w - 34);
            Rect r = new Rect(0, y, w, h + 12);
            Widgets.DrawBoxSolid(r, new Color(.075f, .105f, .145f, .78f));
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, 2, r.height), alert ? Amber : Border);
            Label(new Rect(12, r.y + 4, w - 24, h), line, alert ? Amber : Muted);
            y += r.height + 6;
        }

        public void Bar(string title, float fraction, Color c)
        {
            float h = H(title, w - 16);
            Label(new Rect(8, y, w - 16, h), title, Color.white);
            y += h + 4;
            Rect track = new Rect(8, y, w - 16, 8);
            Widgets.DrawBoxSolid(track, new Color(.025f, .04f, .055f, 1f));
            float value = Math.Clamp(fraction, 0f, 1f);
            if (value > 0f)
                Widgets.DrawBoxSolid(new Rect(track.x, track.y, track.width * value, track.height), c);
            y += 20;
        }

        public void Info(string title, string body, Texture2D icon = null, string status = null, bool available = true, Color? accent = null, string tooltip = null)
        {
            float x = icon == null ? 16 : 70;
            float width = w - x - 14;
            float a = H(title, width);
            float b = H(body, width);
            float d = status == null ? 0 : H(status, width) + 3;
            float h = Math.Max(icon == null ? 0 : 62, a + b + d + 22);
            Rect r = new Rect(0, y, w, h);
            Color edge = accent ?? (available ? Aqua : Muted);

            Widgets.DrawBoxSolid(r, Card);
            Widgets.DrawHighlightIfMouseover(r);
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, 3, r.height), edge);

            if (icon != null)
            {
                Rect iconRect = new Rect(10, y + (h - 48) / 2, 48, 48);
                Widgets.DrawBoxSolid(iconRect, CardRaised);
                GUI.DrawTexture(iconRect.ContractedBy(4), icon, ScaleMode.ScaleToFit);
            }

            TooltipHandler.TipRegion(r, tooltip ?? (title + "\n" + body + (status == null ? "" : "\n" + status)));
            Label(new Rect(x, y + 7, width, a), title, Color.white);
            Label(new Rect(x, y + a + 9, width, b), body, Muted);
            if (status != null)
                Label(new Rect(x, y + a + b + 12, width, d), status, available ? edge : Amber);

            y += h + 7;
        }

        public void HeroOutfit(int index)
        {
            if(index<0 || index>=Heroes.All.Length)return;
            var hero=Heroes.All[index];
            float size=Math.Min(108f,(w-32)/2);
            float x=(w-2*size-12)/2;
            if(size<20)return;
            Head(Heroes.Nickname(index)+" · "+hero.Name+" · личный комплект");
            Widgets.DrawBoxSolid(new Rect(0,y,w,size+12),Card);
            var torso=ContentFinder<Texture2D>.Get("SWGAW/Apparel/"+hero.Armor.Substring(3)+"_Male_south",false);
            var head=ContentFinder<Texture2D>.Get("SWGAW/Apparel/"+hero.Headgear.Substring(3)+"_south",false);
            if(torso!=null)GUI.DrawTexture(new Rect(x,y+6,size,size),torso,ScaleMode.ScaleToFit);
            if(head!=null)GUI.DrawTexture(new Rect(x+size+12,y+6,size,size),head,ScaleMode.ScaleToFit);
            y+=size+18;
        }

        public void ActionRow(string caption, string explanation, Func<bool> action, string blocked = null, string confirm = null, string failure = null)
        {
            bool stacked = w < 475f;
            float bw = stacked ? w - 24 : Math.Min(223, w * .38f);
            float tw = stacked ? w - 24 : w - bw - 34;
            string description = blocked == null ? explanation : explanation + "\n" + blocked;
            float bh = Math.Max(36, H(caption, bw - 16) + 10);
            float dh = H(description, tw);
            float h = stacked ? bh + dh + 26 : Math.Max(bh, dh) + 16;
            Rect row = new Rect(0, y, w, h);
            Rect button = new Rect(stacked ? 12 : 9, stacked ? y + 8 : y + (h - bh) / 2, bw, bh);
            Rect desc = stacked ? new Rect(12, button.yMax + 6, tw, dh) : new Rect(bw + 22, y + 8, tw, dh);
            Color edge = blocked == null ? Aqua : Amber;

            TooltipHandler.TipRegion(row, caption + "\n" + description);
            Widgets.DrawBoxSolid(row, Card);
            Widgets.DrawHighlightIfMouseover(row);
            Widgets.DrawBoxSolid(new Rect(row.x, row.y, 3, row.height), edge);
            Label(desc, description, blocked == null ? Muted : Amber, TextAnchor.UpperLeft);

            if (blocked != null)
            {
                Widgets.DrawBoxSolid(button, new Color(.11f, .14f, .17f, .95f));
                Label(button.ContractedBy(3), caption, Muted, TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(button, blocked);
            }
            else
            {
                Widgets.DrawBoxSolid(button, new Color(.10f, .22f, .27f, .98f));
                Widgets.DrawHighlightIfMouseover(button);
                if (Widgets.ButtonInvisible(button))
                {
                    void Run()
                    {
                        if (!action())
                            Messages.Message(failure ?? "Условия изменились. Проверьте персонажа и свободные ресурсы на складе.", MessageTypeDefOf.RejectInput, false);
                    }
                    if (confirm == null) Run();
                    else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(confirm, Run));
                }
                Label(button.ContractedBy(3), caption, Aqua, TextAnchor.MiddleCenter);
            }
            y += h + 6;
        }



        // Holographic progression tree: the spine is mastery, lateral nodes are actual unlocks.
        // A branch is informational, never an extra gameplay prerequisite.
        private sealed class TreeNode
        {
            public int id = -1;
            public string title, subtitle, tooltip;
            public Color color;
            public bool open;
            public Texture2D icon;
        }
        private sealed class TreeStage
        {
            public string title, threshold;
            public bool open, current;
            public TreeNode left, right;
        }
        private static string Unlock(int id)
        {
            if (id == Powers.Dance) return "Договор душ · ранг 1";
            if (id >= Powers.Hero) return "Личное умение героя";
            int rank = Rules.NeedRank((AbilityId)id);
            return Rules.IsSoul((AbilityId)id) ? Powers.Ranks[rank] + " душ · ранг " + rank
                : Powers.Levels[rank] + " опыта · ур. " + rank;
        }
        private static TreeNode AbilityNode(Progress s, int id, Color color)
        {
            bool open = Powers.Open(s, id);
            string requirement = Unlock(id);
            return new TreeNode { id = id, title = Powers.Title(id), subtitle = (open ? "Открыто · " : "Закрыто · ") + requirement,
                icon = Powers.Icon(id), color = color, open = open,
                tooltip = Powers.Title(id) + "\n" + requirement + "\n" + Powers.Details(id, s) + "\n" + Powers.Status(s, id) };
        }
        private static TreeNode Milestone(string title, string subtitle, bool open, Color color, string tooltip = null)
            => new TreeNode { title = title, subtitle = subtitle, color = color, open = open, tooltip = tooltip ?? title + "\n" + subtitle };
        private static TreeStage Stage(string title, string threshold, bool open, bool current, TreeNode left = null, TreeNode right = null)
            => new TreeStage { title = title, threshold = threshold, open = open, current = current, left = left, right = right };

        public void JediTree(Progress s, int selected, Action<int> onSelect) => ForceTree(s, true, selected, onSelect);
        public void SithTree(Progress s, int selected, Action<int> onSelect) => ForceTree(s, false, selected, onSelect);
        private void ForceTree(Progress s, bool jedi, int selected, Action<int> onSelect)
        {
            Color accent = jedi ? LightSide : DarkSide;
            int level = Rules.Level(s.xp), first = jedi ? 0 : 3;
            Color early = jedi ? Good : DarkSide, second = jedi ? LightSide : Amber, third = jedi ? new Color(.55f,.72f,1f) : Soul;
            TreeNode personal = s.heroIndex >= 0 && s.heroIndex < Heroes.All.Length ? AbilityNode(s, Powers.Hero + s.heroIndex, Amber) : null;
            TreeNode specialization = Milestone("Боевой стиль",
                s.discipline != ForceDiscipline.None ? Rules.DisciplineName(s.discipline) : level >= 3 ? "Выбери стиль ниже" : "Выбор на 180 опыта",
                level >= 3, accent, jedi ? "Страж Света или Консул Света. Выбор доступен в разделе ниже." : "Мародёр Тьмы или Инквизитор Тьмы. Выбор доступен в разделе ниже.");
            var stages = new[] {
                Stage("Уровень 1", "0 опыта", true, level==1, AbilityNode(s,first,early), personal),
                Stage("Уровень 2", "80 опыта", level>=2, level==2, null, AbilityNode(s,first+1,second)),
                Stage("Уровень 3", "180 опыта", level>=3, level==3, AbilityNode(s,first+2,third), specialization),
                Stage("Уровень 4", "350 опыта", level>=4, level==4, null,
                    Milestone("Рост силы", level>=4?"Усиление действует":"Рост умений на ур. 4",level>=4,accent,"Умения, зависящие от уровня, становятся сильнее. Новое активное умение не открывается.")),
                Stage("Уровень 5", "600 опыта", level>=5, level==5,
                    Milestone("Мастер Силы", level>=5?"Максимум достигнут":"Предел мастерства",level>=5,accent,"Максимальный уровень опыта. Улучшаются зависящие от уровня способности."))
            };
            DrawTree(jedi ? "Древо Света" : "Древо Тьмы", jedi ? "Путь Света" : "Путь Тьмы", stages, accent, selected, onSelect);
        }

        public void SoulTree(Progress s, int selected, Action<int> onSelect)
        {
            int rank = Rules.SoulLevel(s.souls);
            var stages = new System.Collections.Generic.List<TreeStage>();
            if (s.side == PathSide.None && s.heroIndex >= 0 && s.heroIndex < Heroes.All.Length)
                stages.Add(Stage("Герой", "Личный дар", true, false, null, AbilityNode(s,Powers.Hero+s.heroIndex,Amber)));
            stages.Add(Stage("Ранг 1","0 душ",true,rank==1,AbilityNode(s,6,Good),AbilityNode(s,Powers.Dance,Good)));
            stages.Add(Stage("Ранг 2","20 душ",rank>=2,rank==2,AbilityNode(s,7,DarkSide),AbilityNode(s,10,Soul)));
            stages.Add(Stage("Ранг 3","50 душ",rank>=3,rank==3,AbilityNode(s,8,Soul),AbilityNode(s,11,Good)));
            stages.Add(Stage("Ранг 4","100 душ",rank>=4,rank==4,AbilityNode(s,9,DarkSide),
                Milestone("Вознесение",rank>=4?"Облик доступен":"Облик при 100 душ",rank>=4,Soul,"При 100 душах можно получить второй комплект мантии и короны.")));
            DrawTree("Древо Пустоты", "Договор душ", stages.ToArray(), Soul, selected, onSelect);
        }
        public void SoulMasteryTree(int xp)
        {
            int level = Rules.Level(xp);
            string[] names = { "Знание душ", "Экономия энергии", "Быстрая перезарядка", "Сокрушение", "Самоисцеление" };
            string[] effects = { "Базовый доступ", "−3 энергии", "−10% перезарядки", "+15% урона", "+6 лечения от Укола" };
            var stages = new TreeStage[5];
            for (int i=1;i<=5;i++)
            {
                var node = Milestone(names[i-1], effects[i-1], level>=i, Soul,
                    (level>=i?"Улучшение действует":"Осталось "+(Powers.Levels[i]-xp)+" опыта")+"\n"+effects[i-1]);
                stages[i-1] = Stage("Уровень "+i,Powers.Levels[i]+" опыта",level>=i,level==i,i%2==1?node:null,i%2==0?node:null);
            }
            DrawTree("Древо мастерства душ", "Мастерство", stages, Soul, -1, null);
        }
        public void HeroTree(Progress s, int selected, Action<int> onSelect)
        {
            if (s.heroIndex < 0 || s.heroIndex >= Heroes.All.Length) return;
            DrawTree("Древо героя", Heroes.Nickname(s.heroIndex),
                new[] { Stage("Герой", "Личный навык", true, true, AbilityNode(s,Powers.Hero+s.heroIndex,Amber),
                    Milestone("Особый дар", "Уже доступен",true,Aqua,"У героя одна личная способность; отдельного развития опытом у этой ветви нет.")) },
                Aqua,selected,onSelect);
        }

        private float TreeNodeHeight(TreeNode node, float width)
        {
            if (node == null) return 0;
            float textWidth = width - (node.icon != null ? 48 : 12) - 10;
            return Math.Max(node.icon != null ? 36 : 0, H(node.title,textWidth)+H(node.subtitle,textWidth)) + 10;
        }
        private void PaintTreeNode(Rect r, TreeNode node, int selected, Action<int> onSelect)
        {
            bool chosen = node.id >= 0 && selected == node.id;
            Color edge = node.open ? node.color : Border;
            Widgets.DrawBoxSolid(r, chosen ? CardRaised : Card);
            Widgets.DrawBoxSolid(new Rect(r.x,r.y,r.width,2),edge);
            Widgets.DrawBoxSolid(new Rect(r.x,r.y,3,r.height),edge);
            if (chosen) Widgets.DrawBoxSolid(new Rect(r.x,r.yMax-3,r.width,3),node.color);
            float tx = r.x + (node.icon!=null?48:12);
            float tw = r.xMax-tx-10;
            float h1=H(node.title,tw), h2=H(node.subtitle,tw);
            if (node.icon!=null)
            {
                Rect icon=new Rect(r.x+7,r.y+(r.height-36)/2,36,36);
                Widgets.DrawBoxSolid(icon,Slate);
                Color old=GUI.color;
                GUI.color=node.open?Color.white:new Color(.55f,.58f,.64f,.9f);
                GUI.DrawTexture(icon.ContractedBy(2),node.icon,ScaleMode.ScaleToFit);
                GUI.color=old;
            }
            Label(new Rect(tx,r.y+4,tw,h1),node.title,node.open?Color.white:Muted,TextAnchor.UpperLeft);
            Label(new Rect(tx,r.y+4+h1,tw,h2),node.subtitle,node.open?node.color:Warning,TextAnchor.UpperLeft);
            TooltipHandler.TipRegion(r,node.tooltip);
            if (node.id>=0)
            {
                Widgets.DrawHighlightIfMouseover(r);
                if (Widgets.ButtonInvisible(r)) onSelect?.Invoke(node.id);
            }
        }

        // Draw the root at the bottom, ascending thresholds above it, and angled branches.
        // Narrow screens keep the same tree but move its spine to the left.
        private void DrawTree(string title,string root,TreeStage[] stages,Color accent,int selected,Action<int> onSelect)
        {
            Head(title,accent);
            const float edge=6, gap=7;
            bool wide=w>=560;
            float spineWidth=wide?106f:Math.Min(92f,w*.31f);
            float spineX=wide?(w-spineWidth)/2:edge;
            float cx=spineX+spineWidth/2;
            float cardW=wide?(w-spineWidth-2*edge-2*30)/2:w-spineWidth-2*edge-24;
            float leftX=edge, rightX=wide?w-edge-cardW:spineX+spineWidth+24;
            var rows=new float[stages.Length];
            var tops=new float[stages.Length];
            float top=y+5;
            float cur=top;
            for(int i=stages.Length-1;i>=0;i--)
            {
                var st=stages[i];
                float l=TreeNodeHeight(st.left,cardW), r=TreeNodeHeight(st.right,cardW);
                float sh=H(st.title,spineWidth-12)+H(st.threshold,spineWidth-12)+10;
                rows[i]=Math.Max(sh,wide?Math.Max(l,r)+12:l+r+(l>0&&r>0?gap:0));
                tops[i]=cur;cur+=rows[i]+gap;
            }
            float rootH=H(root,spineWidth-8)+12;
            Rect rr=new Rect(spineX,cur+4,spineWidth,rootH);
            // Subdued future path, bright attained trunk. Thin chamfered branches echo a hologram.
            Widgets.DrawBoxSolid(new Rect(0,top-3,w,rr.yMax-top+8),new Color(.035f,.055f,.08f,.45f));
            float startY=tops[stages.Length-1]+rows[stages.Length-1]/2;
            Widgets.DrawLine(new Vector2(cx,startY),new Vector2(cx,rr.y),Border,5f);
            int highest=0;
            for(int i=0;i<stages.Length;i++) if(stages[i].open) highest=i;
            Widgets.DrawLine(new Vector2(cx,tops[highest]+rows[highest]/2),new Vector2(cx,rr.y),accent,3f);
            for(int i=0;i<stages.Length;i++)
            {
                var st=stages[i];float sy=tops[i]+rows[i]/2;
                float lh=TreeNodeHeight(st.left,cardW),rh=TreeNodeHeight(st.right,cardW);
                float narrowTop=tops[i]+(rows[i]-(lh+rh+(lh>0&&rh>0?gap:0)))/2;
                float stagger=i%2==0?6:-6;
                Rect lr=new Rect(wide?leftX:rightX,wide?sy-lh/2+stagger:narrowTop,cardW,lh);
                Rect ar=new Rect(rightX,wide?sy-rh/2-stagger:narrowTop+lh+(lh>0&&rh>0?gap:0),cardW,rh);
                void Branch(TreeNode node,Rect card,bool toLeft)
                {
                    if(node==null)return;
                    Color c=node.open?node.color:Border;
                    float endX=toLeft?card.xMax:card.x;
                    float ey=card.y+card.height/2;
                    float bend=toLeft?endX+13:endX-13;
                    float stem=toLeft?spineX:spineX+spineWidth;
                    Widgets.DrawLine(new Vector2(cx,sy),new Vector2(stem,sy),c,3f);
                    Widgets.DrawLine(new Vector2(stem,sy),new Vector2(bend,ey),c,3f);
                    Widgets.DrawLine(new Vector2(bend,ey),new Vector2(endX,ey),c,3f);
                    PaintTreeNode(card,node,selected,onSelect);
                }
                Branch(st.left,lr,wide);
                Branch(st.right,ar,false);
                float a=H(st.title,spineWidth-12), b=H(st.threshold,spineWidth-12);
                Rect chip=new Rect(spineX,sy-(a+b+10)/2,spineWidth,a+b+10);
                Color cc=st.open?accent:Border;
                Widgets.DrawBoxSolid(chip,st.current?CardRaised:Card);
                Widgets.DrawBoxSolid(new Rect(chip.x,chip.y,chip.width,2),cc);
                Widgets.DrawBoxSolid(new Rect(chip.x,chip.yMax-2,chip.width,2),cc);
                if(st.current) Widgets.DrawBoxSolid(new Rect(chip.x,chip.y,3,chip.height),accent);
                Label(new Rect(chip.x+6,chip.y+4,chip.width-12,a),st.title,st.open?accent:Muted,TextAnchor.MiddleCenter);
                Label(new Rect(chip.x+6,chip.y+4+a,chip.width-12,b),st.threshold,st.open?Color.white:Muted,TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(chip,st.current?"Текущая ступень":st.open?"Ступень пройдена":"Ступень ещё закрыта");
            }
            Widgets.DrawBoxSolid(rr,CardRaised);
            Widgets.DrawBoxSolid(new Rect(rr.x,rr.y,rr.width,3),accent);
            Label(rr.ContractedBy(4),root,accent,TextAnchor.MiddleCenter);
            y=rr.yMax+12;
        }

        public static string Wait(int tick) => tick > GalacticGame.Now ? "Доступно через " + Powers.Time(tick - GalacticGame.Now) : null;

        public static string Stock(Map m, string id, int required)
        {
            if (m == null || !m.IsPlayerHome) return "Откройте карту своей колонии.";
            int count = GalacticGame.Count(m, id);
            return count >= required ? null : "На складе доступно " + count + " из " + required + ".";
        }
    }
}
