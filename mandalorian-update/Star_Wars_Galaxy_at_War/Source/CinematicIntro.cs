using System;
using System.Diagnostics;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SWGalactic
{
    [StaticConstructorOnStartup]
    internal static class CinematicIntro
    {
        private static readonly Stopwatch Clock = new Stopwatch();
        private static bool finished;
        private static Sustainer audio;
        private static Texture2D frame;
        private static int previous = -1;
        static CinematicIntro()
        {
            try
            {
                var target = AccessTools.Method(typeof(MainMenuDrawer), "MainMenuOnGUI");
                if (target == null) throw new MissingMethodException("MainMenuOnGUI");
                new Harmony("OpenAI.StarWarsGalaxyAtWar.Intro").Patch(target,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(CinematicIntro), nameof(Draw))));
            }
            catch (Exception e) { finished = true; Log.Warning("[Galaxy at War] Intro: " + e.Message); }
        }
        private static void Finish()
        {
            finished = true;
            Clock.Stop();
            try { audio?.End(); } catch (Exception e) { Log.Warning("[Galaxy at War] Intro audio: " + e.Message); }
            audio = null;
            frame = null;
        }
        private static bool Draw()
        {
            if (finished) return true;
            try
            {
                if (!Clock.IsRunning)
                {
                    frame = ContentFinder<Texture2D>.Get(Rules.IntroFramePath(0), false);
                    if (frame == null) { Finish(); return true; }
                    Clock.Start();
                    var sound = DefDatabase<SoundDef>.GetNamedSilentFail("SW_CinematicIntro");
                    if (sound != null) audio = sound.TrySpawnSustainer(SoundInfo.OnCamera(MaintenanceType.PerFrame));
                }
                var currentEvent = Event.current;
                if (currentEvent != null && currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
                {
                    currentEvent.Use(); // Do not pass the skip key to the main menu.
                    Finish();
                    return false;
                }
                double elapsed = Clock.Elapsed.TotalSeconds;
                if (elapsed >= Rules.IntroDuration) { Finish(); return true; }
                audio?.Maintain();
                int index = Rules.IntroFrameAt(elapsed);
                if (index != previous)
                {
                    frame = ContentFinder<Texture2D>.Get(Rules.IntroFramePath(index), false) ?? frame;
                    previous = index;
                }
                var rect = new Rect(0, 0, UI.screenWidth, UI.screenHeight);
                GUI.DrawTexture(rect, BaseContent.BlackTex);
                GUI.DrawTexture(rect, frame, ScaleMode.ScaleToFit);
                if (Widgets.ButtonText(new Rect(rect.width - 170, rect.height - 55, 150, 40), "Пропустить")) Finish();
                return false;
            }
            catch (Exception e) { Finish(); Log.Warning("[Galaxy at War] Intro: " + e.Message); return true; }
        }
    }
}
