using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public sealed class CompProperties_VehicleCrew : CompProperties
    {
        public CompProperties_VehicleCrew() { compClass = typeof(CompVehicleCrew); }
    }

    // A real map-owned container: occupants retain their Pawn identity, apparel,
    // health, skills and references. Both chassis always carry this comp so that
    // disabling the optional repulsor skin does not discard saved occupants.
    public sealed class CompVehicleCrew : ThingComp, IThingHolder
    {
        private ThingOwner<Thing> occupants;
        public CompVehicleCrew() { occupants = new ThingOwner<Thing>(this, false, LookMode.Deep); }
        IThingHolder IThingHolder.ParentHolder => parent as IThingHolder ?? parent.ParentHolder;
        public ThingOwner GetDirectlyHeldThings() => occupants;
        public void GetChildHolders(List<IThingHolder> outChildren) =>
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, occupants);
        private MobileDroid Vehicle => parent as MobileDroid;
        internal bool Supported => VehicleCrewRules.IsVehicle(Vehicle?.kindDef?.defName, ModsConfig.IsActive("gaw.repulsor"));
        internal bool Required => VehicleCrewRules.RequiresCrew(Supported, Vehicle?.Faction == Faction.OfPlayer);
        internal int Count => occupants?.Count ?? 0;
        private static bool Ready(Pawn p) => p != null && !p.Destroyed && !p.Dead && !p.Downed
            && p.Faction == Faction.OfPlayer && !p.InMentalState;
        internal int ReadyCount => occupants?.OfType<Pawn>().Count(Ready) ?? 0;
        internal bool HasPilot => ReadyCount > 0;
        private Pawn Pilot => occupants?.OfType<Pawn>().FirstOrDefault(Ready);
        private static bool CanShoot(Pawn p) => Ready(p) && !p.WorkTagIsDisabled(WorkTags.Violent);
        private Pawn DedicatedGunner => occupants?.OfType<Pawn>().FirstOrDefault(p => p != Pilot && CanShoot(p));
        private Pawn Gunner => DedicatedGunner ?? (CanShoot(Pilot) ? Pilot : null);
        internal bool CanOperate => VehicleCrewRules.CanOperate(Required, ReadyCount);
        internal bool CanFire => !Required || Gunner != null;
        internal int Interval(int normal) => VehicleCrewRules.ShotInterval(normal, Required, DedicatedGunner != null ? 2 : HasPilot ? 1 : 0);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref occupants, "swVehicleCrew", this);
            if (occupants == null && Scribe.mode == LoadSaveMode.PostLoadInit)
                occupants = new ThingOwner<Thing>(this, false, LookMode.Deep);
        }

        internal string BoardingBlock(Pawn pawn)
        {
            if (!Required || Vehicle == null || !Vehicle.Operational) return "Техника недоступна.";
            if (!VehicleCrewRules.CanBoard(Required, Count, true)) return "Все места экипажа заняты.";
            if (!GalacticGame.Active(pawn) || pawn.Map != parent.Map || !pawn.RaceProps.Humanlike)
                return "Нужен свободный дееспособный поселенец на этой карте.";
            if (pawn.carryTracker?.CarriedThing != null) return "Сначала освободите руки.";
            return null;
        }

        internal bool OrderBoard(Pawn pawn)
        {
            if (BoardingBlock(pawn) != null || !pawn.CanReach(parent, PathEndMode.Touch, Danger.Some)) return false;
            JobDef def = DefDatabase<JobDef>.GetNamedSilentFail("SW_BoardVehicle");
            if (!ModContent.Own(def)) return false;
            var job = JobMaker.MakeJob(def, parent);
            job.playerForced = true;
            return pawn.jobs.TryTakeOrderedJob(job);
        }

        internal bool Board(Pawn pawn)
        {
            if (BoardingBlock(pawn) != null) return false;
            Map map = parent.Map;
            if (!GenAdj.OccupiedRect(parent.Position, parent.Rotation, parent.def.size).ExpandedBy(1).Contains(pawn.Position))
                return false;
            IntVec3 original = pawn.Position;
            Rot4 rot = pawn.Rotation;
            pawn.DeSpawn();
            try
            {
                if (!occupants.TryAdd(pawn, false))
                {
                    GenSpawn.Spawn(pawn, original, map, rot);
                    return false;
                }
            }
            catch (Exception e)
            {
                // No new Pawn is generated; roll back only if ownership never transferred.
                if (!occupants.Contains(pawn) && !pawn.Spawned && !pawn.Destroyed)
                    GenSpawn.Spawn(pawn, original, map, rot);
                Log.Warning("[Galaxy at War] Boarding failed: " + e);
                if (!occupants.Contains(pawn)) return false;
            }
            // Riding an animal and operating a vehicle are mutually exclusive.
            var game = GalacticGame.Get;
            if (game != null) game.Dismount(game.For(pawn));
            Vehicle.CrewChanged();
            return true;
        }

        private bool Exit(Thing occupant, Map map, IntVec3 origin, bool emergency)
        {
            if (occupant == null || !occupants.Contains(occupant) || map == null || !origin.InBounds(map)) return false;
            // Place occupants in accessible cells adjacent to the vehicle first.
            bool dropped = occupants.TryDrop(occupant, origin, map, ThingPlaceMode.Near, out Thing _,
                nearPlaceValidator: c => c.InBounds(map) && c.DistanceToSquared(origin) <= 25 && c.Standable(map) && c.GetFirstPawn(map) == null);
            if (!dropped && emergency)
                dropped = occupants.TryDrop(occupant, origin, map, ThingPlaceMode.Near, out Thing _);
            // A wreck must not erase its occupants even if surrounded by other pawns.
            if (!dropped && emergency)
                dropped = occupants.TryDrop(occupant, origin, map, ThingPlaceMode.Direct, out Thing _);
            if (dropped) Vehicle?.CrewChanged();
            return dropped;
        }

        internal void Evacuate(Map map, IntVec3 origin)
        {
            foreach (var thing in occupants.ToList())
                if (!Exit(thing, map, origin, true))
                    Log.Warning("[Galaxy at War] Crew could not be placed; retained in vehicle container: " + thing.LabelShort);
        }

        internal void TickCrew()
        {
            if (Count == 0) return;
            foreach (var thing in occupants.ToList())
                if (!thing.Destroyed) thing.DoTick();
            if (parent.Spawned && (!Required || Vehicle.Downed || Vehicle.Dead || Vehicle.Destroyed || !HasPilot))
                Evacuate(parent.Map, parent.Position);
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            if (previousMap != null && Count > 0) Evacuate(previousMap, parent.Position);
            base.PostDestroy(mode, previousMap);
        }

        internal string Summary()
        {
            if (Count == 0) return "Экипаж: 0 / 2. " + (Required ? "Требуется пилот." : "");
            var lines = occupants.Select(t => (t == Pilot ? "Пилот: " :
                t == DedicatedGunner ? "Стрелок: " : "Пассажир: ") + t.LabelShort);
            return "Экипаж: " + Count + " / 2\n" + string.Join("\n", lines)
                + (Required && !HasPilot ? "\nНет дееспособного пилота." : Required && !CanFire ? "\nНет члена экипажа, способного вести огонь." : "");
        }

        internal void AddOptions(List<FloatMenuOption> options)
        {
            if (!Supported && Count == 0) return;
            if (Required && Count < VehicleCrewRules.Capacity)
            {
                options.Add(new FloatMenuOption("Посадить члена экипажа (" + Count + "/2)", () =>
                {
                    if (parent.Map == null) return;
                    var candidates = parent.Map.mapPawns.FreeColonists
                        .Where(p => BoardingBlock(p) == null && p.CanReach(parent, PathEndMode.Touch, Danger.Some))
                        .OrderBy(p => p.Position.DistanceToSquared(parent.Position))
                        .Select(p => new FloatMenuOption(p.LabelShort, () =>
                        {
                            if (!OrderBoard(p)) Notify("Посадка недоступна.");
                        })).ToList();
                    if (candidates.Count == 0) Notify("Нет подходящих поселенцев с доступом к технике.");
                    else Find.WindowStack.Add(new FloatMenu(candidates));
                }));
            }
            foreach (var occupant in occupants.ToList())
            {
                var selected = occupant;
                options.Add(new FloatMenuOption("Высадить: " + selected.LabelShort, () =>
                {
                    if (!Exit(selected, parent.Map, parent.Position, false)) Notify("Нет безопасного места для высадки.");
                }));
            }
            if (Count > 1)
                options.Add(new FloatMenuOption("Высадить весь экипаж", () =>
                {
                    foreach (var t in occupants.ToList())
                        if (!Exit(t, parent.Map, parent.Position, false)) Notify("Нет безопасного места для высадки.");
                }));
        }

        private void Notify(string message) =>
            Messages.Message(message, new LookTargets(parent), MessageTypeDefOf.RejectInput, false);
    }

    public sealed class JobDriver_BoardVehicle : JobDriver
    {
        private MobileDroid Vehicle => job.targetA.Thing as MobileDroid;
        private CompVehicleCrew Crew => Vehicle?.TryGetComp<CompVehicleCrew>();
        // Multiple colonists may walk toward different seats. Revalidate capacity
        // at completion, so interrupted jobs and simultaneous arrivals cannot overfill.
        public override bool TryMakePreToilReservations(bool errorOnFailed) => Crew?.BoardingBlock(pawn) == null && Crew != null;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => Crew == null || Crew.BoardingBlock(pawn) != null);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Do(() =>
            {
                if (Crew == null || !Crew.Board(pawn)) EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
