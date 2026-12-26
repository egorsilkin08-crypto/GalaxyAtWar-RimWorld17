// Deterministic UI trace/geometry tests. This uses simulated Unity/RimWorld text metrics, not the game renderer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SWGalactic;
using UnityEngine;
using Verse;

internal static class LayoutProbe
{
    internal static bool Enabled;
    private static Rect canvas, viewport, document;
    private static float scroll;
    private static bool inScroll;
    private static float? scrollRequest;
    private static int assertions;
    private static List<Op> ops = new();
    public record Op(string Kind,float X,float Y,float W,float H,float R,float G,float B,float A,string Text,string Anchor,bool Scrolled);
    private static void Check(bool ok,string message) { assertions++; if (!ok) throw new Exception(message); }

    // Conservative 14px Cyrillic text measurement; wrap at spaces, including long words.
    internal static float Height(string s, float w)
    {
        w=Math.Max(1,w);
        int lines=0;
        foreach(var paragraph in (s??"").Split('\n'))
        {
            lines++;
            float x=0;
            foreach(var word in paragraph.Split(' '))
            {
                float wordWidth=word.Sum(c=>c==' ' ? 4f : "ilI.,:;!|".Contains(c)?4.5f:"ШЩЖМЮЫ".Contains(c)?11f:8f);
                if(x>0 && x+4+wordWidth>w){lines++;x=0;}
                if(wordWidth>w){int count=(int)Math.Ceiling(wordWidth/w);lines+=count-1;x=wordWidth-(count-1)*w;}
                else x+=(x>0?4:0)+wordWidth;
            }
        }
        return lines*18f;
    }
    internal static void Begin(Rect r,ref Vector2 v,Rect a)
    {
        if(!Enabled)return;
        Check(!inScroll,"nested scroll");
        Check(r.width>0&&r.height>0&&r.x>=canvas.x&&r.y>=canvas.y&&r.xMax<=canvas.xMax+.01f&&r.yMax<=canvas.yMax-Panel.FooterHeight+.01f,"scroll viewport overlaps footer/outside");
        Check(a.width>0&&a.height>=r.height,"invalid scroll content");
        viewport=r;document=a;inScroll=true;
        if(scrollRequest.HasValue)v.y=Math.Clamp(scrollRequest.Value,0,Math.Max(0,a.height-r.height));
        scroll=v.y;
        ops.Add(new("scroll",r.x,r.y,r.width,r.height,0,0,0,0,document.height.ToString(System.Globalization.CultureInfo.InvariantCulture),scroll.ToString(System.Globalization.CultureInfo.InvariantCulture),false));
    }
    internal static void End(){if(Enabled)inScroll=false;}
    internal static void Add(string kind,Rect rect,Color color,string text=null,string anchor=null)
    {
        if(!Enabled)return;
        if(kind!="image"&&kind!="text"&&kind!="box"&&kind!="button"&&kind!="hit")return;
        Check(float.IsFinite(rect.x)&&float.IsFinite(rect.y)&&rect.width>=0&&rect.height>=0,$"invalid {kind} rectangle {text}: {rect.width}x{rect.height}");
        if(inScroll)
            Check(rect.x>=-.01f && rect.xMax<=document.width+.01f,$"horizontal overflow: {kind} {text} {rect.xMax}>{document.width}");
        else
            Check(rect.x>=canvas.x-.01f&&rect.xMax<=canvas.xMax+.01f&&rect.y>=canvas.y-.01f&&rect.yMax<=canvas.yMax+.01f,$"window overflow: {kind} {text}");
        if(kind=="text" && !string.IsNullOrEmpty(text))
            Check(Height(text,rect.width)<=rect.height+.01f,$"text clipped: '{text}' {rect.width}x{rect.height}, needs {Height(text,rect.width)}");
        if(kind!="hit")
            ops.Add(new(kind,rect.x+(inScroll?viewport.x:0),rect.y+(inScroll?viewport.y-scroll:0),rect.width,rect.height,color.r,color.g,color.b,color.a,text,anchor,inScroll));
    }
    internal static void Line(Vector2 a,Vector2 b,Color c,float width)
    {
        if(!Enabled)return;
        Check(inScroll && a.x>=0 && a.x<=document.width && b.x>=0 && b.x<=document.width
            && a.y>=0 && b.y>=0 && float.IsFinite(width)&&width>0,"invalid tree line");
        ops.Add(new("line",a.x+viewport.x,a.y+viewport.y-scroll,b.x-a.x,b.y-a.y,c.r,c.g,c.b,c.a,width.ToString(System.Globalization.CultureInfo.InvariantCulture),null,true));
    }
    private static void Frame(Window window,Rect r,float? request=null)
    {
        canvas=r;ops.Clear();inScroll=false;scrollRequest=request;
        window.DoWindowContents(r);
        Check(!inScroll&&Widgets.groups==0,"unbalanced scroll");
        Check(ops.Count(x=>x.Kind=="button"&&x.Text=="Закрыть")==1,"one explicit close button");
        Check(!window.doCloseButton,"native close overlay disabled");
    }
    private static void Export(string dir,string name,Rect r)
    {
        if(dir==null)return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,name+".json"),JsonSerializer.Serialize(new{Width=r.width,Height=r.height,Ops=ops}));
    }
    internal static void Run(string dir)
    {
        // Use the real ForceUserWindow, Panel, Powers and Rules, with only host graphics stubbed.
        Enabled=true;
        var g=GalacticGame.Get;
        var p=new Pawn{LabelShort="Лидер — длинное имя персонажа"};
        var s=new Progress{pawn=p,energy=73,pact=true,heroIndex=-1,side=PathSide.Light};
        g.states.Add(s);
        foreach(var kind in new[]{AdeptClass.Jedi,AdeptClass.Sith,AdeptClass.ShadowFiend,AdeptClass.Hero})
        foreach(var size in new[]{new Rect(0,0,784,614),new Rect(0,0,700,520),new Rect(0,0,460,520),new Rect(0,0,340,500)})
        foreach(int progress in new[]{0,79,80,179,180,350,454,600})
        {
            s.side=kind==AdeptClass.Sith?PathSide.Dark:kind==AdeptClass.Jedi?PathSide.Light:PathSide.None;
            s.pact=kind==AdeptClass.ShadowFiend;
            s.heroIndex=kind==AdeptClass.Hero?7:-1;
            s.xp=progress;s.soulPractice=progress;s.souls=Math.Min(100,progress/5);
            var win=new ForceUserWindow(p,kind);
            int pages=kind==AdeptClass.Hero?2:kind==AdeptClass.ShadowFiend?3:4;
            for(int page=0;page<pages;page++)
            {
                Widgets.invisibleClick=page+1;Frame(win,size);
                Frame(win,size); // first stable frame after content height is measured
                int sample = kind==AdeptClass.Sith?79:kind==AdeptClass.ShadowFiend?180:454;
                if(progress==sample && size.width==784)
                {
                    p.LabelShort="Лидер";
                    Frame(win,size);
                    Export(dir,kind+"-"+page+"-top",size);
                    Frame(win,size,float.MaxValue);Export(dir,kind+"-"+page+"-bottom",size);
                    p.LabelShort="Лидер — длинное имя персонажа";
                }
                Frame(win,size,float.MaxValue);
            }
            Widgets.click="Закрыть";Frame(win,size);Check(win.Closed,"footer close works");
        }
        // A node must actually change its details without spending XP or souls.
        var normal=new Rect(0,0,784,614);
        s.xp=454;s.soulPractice=180;s.souls=36;s.energy=100;s.pact=true;s.side=PathSide.Light;s.heroIndex=-1;
        var jedi=new ForceUserWindow(p,AdeptClass.Jedi);
        Widgets.invisibleClick=6;Frame(jedi,normal);
        Check(ops.Any(x=>x.Text=="Выбранный узел · "+Powers.Title(1)),"click Jedi node");
        Frame(jedi,normal);
        var xpLabel=ops.Single(x=>x.Kind=="text"&&x.Text.StartsWith("Опыт 454/600"));
        var xpTrack=ops.First(x=>x.Kind=="box"&&x.X==xpLabel.X&&x.Y>=xpLabel.Y+xpLabel.H&&x.H==6);
        var xpFill=ops.First(x=>x.Kind=="box"&&x.X==xpTrack.X&&x.Y==xpTrack.Y&&x.W<xpTrack.W);
        Check(Math.Abs(xpFill.W/xpTrack.W-454f/600)<.001f,"experience bar represents XP rather than energy");
        Frame(jedi,normal,float.MaxValue);Widgets.invisibleClick=2;Frame(jedi,normal);
        Check(scroll==0,"switching tabs resets scroll");
        s.side=PathSide.Dark;
        var sith=new ForceUserWindow(p,AdeptClass.Sith);
        Widgets.invisibleClick=6;Frame(sith,normal);
        Check(ops.Any(x=>x.Text=="Выбранный узел · "+Powers.Title(4)),"click Sith node");
        var shadow=new ForceUserWindow(p,AdeptClass.ShadowFiend);
        Widgets.invisibleClick=5;Frame(shadow,normal);
        Check(ops.Any(x=>x.Text=="Выбранный узел · "+Powers.Title(Powers.Dance)),"click pact dance node");
        Check(ops.Any(x=>x.Text!=null&&x.Text.Contains("Договор душ · ранг 1")),"dance unlock is pact, not rank four");
        Check(s.xp==454&&s.souls==36&&s.energy==100,"viewing nodes does not spend progress or energy");
        // A drafted class dialog can now close and hand off to the real native Targeter path.
        s.side=PathSide.Light;s.heroIndex=-1;p.Drafted=true;
        var direct=new ForceUserWindow(p,AdeptClass.Jedi);
        Widgets.invisibleClick=2;Frame(direct,normal);Frame(direct,normal);
        Export(dir,"Jedi-drafted-target",normal);
        Check(ops.Any(x=>x.Text=="Выбрать цель"),"target command shown in class dialog");
        g.used=-1;Widgets.invisibleClick=5;Frame(direct,normal);
        Check(direct.Closed && Find.Targeter.Active && g.used==-1,"dialog action closes window and enters targeting without cast");
        Check(Find.Targeter.Select(new LocalTargetInfo(p)) && g.used==(int)AbilityId.Mend,"dialog invokes selected ability through native targeter");
        p.Drafted=false;
        Find.CurrentMap.FreeColonistsSpawned.Add(p);
        Find.Selector.SingleSelectedThing=p;
        s.side=PathSide.Light;s.heroIndex=-1;s.pact=true;s.souls=50;
        foreach(var size in new[]{new Rect(0,0,784,614),new Rect(0,0,460,520),new Rect(0,0,340,500)})
        foreach(var page in Enum.GetValues<ColonyPage>())
        {
            var dialog=new ColonyDialog(page,p);
            Frame(dialog,size);Frame(dialog,size);Frame(dialog,size,float.MaxValue);
            Widgets.click="Закрыть";Frame(dialog,size);Check(dialog.Closed,"colony footer close works");
        }
        Enabled=false;
        Console.WriteLine($"PASS: {assertions} visual geometry assertions (simulated text and scroll metrics).");
    }
}
