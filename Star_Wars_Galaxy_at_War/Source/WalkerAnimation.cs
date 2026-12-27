using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // Eight-pose directional gait for the 2x2 mobile walker.
    // The animation is driven by RimWorld game ticks and rendered through Verse Graphic_Multi.
    // It does not use Unity Animator, Mecanim, bones, or a separate animation runtime.

    public sealed class Graphic_Multi_AnimatedWalker : Graphic_Multi
    {
        private static readonly Dictionary<string, Material> FrameMaterials = new Dictionary<string, Material>();
        private static readonly HashSet<string> MissingFrames = new HashSet<string>();

        public override Material MatAt(Rot4 rot, Thing thing = null)
        {
            int frame = 0;
            if (thing is Pawn pawn && pawn.Spawned && pawn.pather != null && pawn.pather.Moving)
            {
                // Eight-pose mechanical gait with a ping-pong return to avoid a snap:
                // 0 -> 1 -> 2 -> 3 -> 4 -> 5 -> 6 -> 7 -> 6 -> ... -> 1.
                long ticks = Find.TickManager != null ? Find.TickManager.TicksGame : 0L;
                const int frameInterval = 4; // 15 frames per second at 60 game ticks/sec.
                const int poseCount = 8;
                const int cycleLength = 14; // 0,1,2,3,4,5,6,7,6,5,4,3,2,1.
                long cycleTicks = (long)frameInterval * cycleLength;

                // Normalize both operands before addition to avoid overflow in very long saves.
                long tickInCycle = ticks % cycleTicks;
                if (tickInCycle < 0L) tickInCycle += cycleTicks;
                long phase = pawn.thingIDNumber % cycleTicks;
                if (phase < 0L) phase += cycleTicks;

                int gaitStep = (int)(((tickInCycle + phase) / frameInterval) % cycleLength);
                // Eight authored poses forward, then six poses backward. The endpoints
                // are not duplicated, so the loop has no artificial pause at the seam.
                frame = gaitStep < poseCount ? gaitStep : cycleLength - gaitStep;
            }

            string direction = rot == Rot4.North ? "north"
                : rot == Rot4.East ? "east"
                : rot == Rot4.West ? "west" : "south";
            string path = "SWGAW/Droids/Walker_" + direction + "_" + frame;

            if (FrameMaterials.TryGetValue(path, out Material material))
                return material;

            Texture2D texture = ContentFinder<Texture2D>.Get(path, false);
            if (texture == null)
            {
                // Do not repeat an asset lookup and warning on every render tick
                // if a mod installation is missing one directional gait frame.
                if (MissingFrames.Add(path))
                    Log.Warning("[Galaxy at War] Missing walker animation frame: " + path + ". Falling back to the base directional texture.");
                return base.MatAt(rot, thing);
            }

            // Build a frame-specific material from the directional base material.
            // The previous implementation cached the out-variable from TryGetValue,
            // which is null on a cache miss; that made the animated graphic return null.
            Material baseMaterial = base.MatAt(rot, thing);
            if (baseMaterial == null)
                return null;

            Material frameMaterial = new Material(baseMaterial);
            frameMaterial.mainTexture = texture;
            FrameMaterials[path] = frameMaterial;
            return frameMaterial;
        }
    }
}
