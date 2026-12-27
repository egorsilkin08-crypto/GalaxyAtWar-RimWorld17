using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SWGalactic
{
    // Render-only, short-lived traces for the existing direct-damage droid weapons.
    // No extra hits, projectiles, save data or target selection.
    public sealed class LaserTraces : MapComponent
    {
        private sealed class Trace
        {
            public Vector3 start, end;
            public bool green;
            public float expires;
        }
        private readonly List<Trace> active = new List<Trace>();
        public LaserTraces(Map map) : base(map) {}
        internal static void Fire(Thing source, Thing target, bool green = false)
        {
            if (source?.Map == null || target?.Map != source.Map || Find.CurrentMap != source.Map) return;
            var component = source.Map.GetComponent<LaserTraces>();
            if (component == null) return;
            if (component.active.Count >= 96) component.active.RemoveAt(0);
            Vector3 start = source.DrawPos, end = target.DrawPos;
            start.y = end.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            component.active.Add(new Trace { start = start, end = end, green = green, expires = Time.realtimeSinceStartup + .13f });
        }
        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            active.RemoveAll(t => Time.realtimeSinceStartup >= t.expires);
            if (Find.CurrentMap != map) return;
            foreach (var trace in active)
            {
                var d = trace.end - trace.start;
                float length = d.magnitude;
                if (length < .05f) continue;
                var center = (trace.start + trace.end) * .5f;
                var rot = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
                var outer = SolidColorMaterials.SimpleSolidColorMaterial(trace.green ? new Color(.12f, .95f, .5f) : new Color(1f, .12f, .08f));
                var core = SolidColorMaterials.SimpleSolidColorMaterial(new Color(1f, .92f, .8f));
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(.13f, 1f, length)), outer, 0);
                center.y += .005f;
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(.045f, 1f, length)), core, 0);
            }
        }
    }
}
