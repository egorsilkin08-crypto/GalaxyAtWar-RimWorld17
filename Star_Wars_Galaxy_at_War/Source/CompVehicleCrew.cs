using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace SWGalactic
{
    public enum VehicleCrewRole { Driver, Pilot, Gunner, Commander, SystemsOperator }

    public sealed class CompProperties_VehicleCrew : CompProperties
    {
        public string vehicleType = "Tank";
        public int capacity = 3;
        public CompProperties_VehicleCrew() { compClass = typeof(CompVehicleCrew); }
    }

    public sealed class CompVehicleCrew : ThingComp, IThingHolder
    {
        private ThingOwner<Pawn> innerContainer;
        private Pawn driver, pilot, gunner, commander, systemsOperator;
        public CompProperties_VehicleCrew Props => (CompProperties_VehicleCrew)props;
        public int Count => innerContainer?.Count ?? 0;
        public bool HasRequiredOperator => Props.vehicleType == "Walker" ? IsActive(pilot) : IsActive(driver);
        public bool HasGunner => IsActive(gunner);

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);
            innerContainer ??= new ThingOwner<Pawn>(this, LookMode.Deep);
        }


        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // Hostile faction vehicles receive an internal crew at first spawn.
            // Player vehicles remain empty and are crewed through the boarding gizmo.
            if (respawningAfterLoad || parent.Faction == null || parent.Faction == Faction.OfPlayer
                || !parent.Faction.HostileTo(Faction.OfPlayer) || Count > 0)
                return;

            if (Props.vehicleType == "Walker")
            {
                AddGeneratedCrew(VehicleCrewRole.Pilot);
                AddGeneratedCrew(VehicleCrewRole.Gunner);
                if (Props.capacity > 2) AddGeneratedCrew(VehicleCrewRole.SystemsOperator);
            }
            else
            {
                AddGeneratedCrew(VehicleCrewRole.Driver);
                AddGeneratedCrew(VehicleCrewRole.Gunner);
                if (Props.capacity > 2) AddGeneratedCrew(VehicleCrewRole.Commander);
            }
        }

        private void AddGeneratedCrew(VehicleCrewRole role)
        {
            Pawn crewPawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, parent.Faction);
            if (crewPawn == null) return;
            if (!innerContainer.TryAdd(crewPawn))
            {
                crewPawn.Destroy(DestroyMode.Vanish);
                return;
            }
            switch (role)
            {
                case VehicleCrewRole.Driver: driver = crewPawn; break;
                case VehicleCrewRole.Pilot: pilot = crewPawn; break;
                case VehicleCrewRole.Gunner: gunner = crewPawn; break;
                case VehicleCrewRole.Commander: commander = crewPawn; break;
                case VehicleCrewRole.SystemsOperator: systemsOperator = crewPawn; break;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref innerContainer, "swVehicleCrew", this);
            Scribe_References.Look(ref driver, "swVehicleDriver");
            Scribe_References.Look(ref pilot, "swVehiclePilot");
            Scribe_References.Look(ref gunner, "swVehicleGunner");
            Scribe_References.Look(ref commander, "swVehicleCommander");
            Scribe_References.Look(ref systemsOperator, "swVehicleSystemsOperator");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                innerContainer ??= new ThingOwner<Pawn>(this, LookMode.Deep);
                Reconcile(ref driver); Reconcile(ref pilot); Reconcile(ref gunner);
                Reconcile(ref commander); Reconcile(ref systemsOperator);
            }
        }

        private bool IsAssigned(Pawn p) => p != null && innerContainer != null && innerContainer.Contains(p);
        private bool IsActive(Pawn p) => IsAssigned(p)
            && !p.Dead && !p.Destroyed && !p.Downed
            && p.health?.capacities?.CapableOf(PawnCapacityDefOf.Manipulation) == true;
        private void Reconcile(ref Pawn p)
        {
            if (p != null && (innerContainer == null || !innerContainer.Contains(p) || p.Dead || p.Destroyed)) p = null;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            yield return new Command_Action {
                defaultLabel = "Экипаж",
                defaultDesc = "Посадка, назначение должностей и высадка экипажа.",
                icon = TexCommand.Attack,
                action = OpenMenu
            };
        }

        private void OpenMenu()
        {
            var options = new List<FloatMenuOption>();
            if (innerContainer != null)
                foreach (Pawn p in innerContainer.ToList()) {
                    Pawn captured = p;
                    options.Add(new FloatMenuOption("Высадить: " + p.LabelShort, () => Eject(captured)));
                }

            if (Count < Props.capacity)
            {
                var candidates = parent.Map.mapPawns.FreeColonistsSpawned
                    .Where(p => p != null && p.Spawned && p.Map == parent.Map && !p.Dead && !p.Downed
                        && p.Faction == parent.Faction && !p.InMentalState && p.Position.DistanceTo(parent.Position) <= 3f && !IsHeld(p));
                foreach (Pawn p in candidates)
                {
                    Pawn captured = p;
                    foreach (VehicleCrewRole role in AvailableRoles())
                    {
                        VehicleCrewRole chosen = role;
                        options.Add(new FloatMenuOption("Посадить " + p.LabelShort + " — " + RoleName(role),
                            () => StartBoardingJob(captured, chosen)));
                    }
                }
            }
            if (options.Count == 0) options.Add(new FloatMenuOption("Нет доступных действий", null));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private IEnumerable<VehicleCrewRole> AvailableRoles()
        {
            if (Props.vehicleType == "Walker")
            {
                if (!IsAssigned(pilot)) yield return VehicleCrewRole.Pilot;
                if (!IsAssigned(gunner)) yield return VehicleCrewRole.Gunner;
                if (!IsAssigned(systemsOperator) && Props.capacity > 2) yield return VehicleCrewRole.SystemsOperator;
            }
            else
            {
                if (!IsAssigned(driver)) yield return VehicleCrewRole.Driver;
                if (!IsAssigned(gunner)) yield return VehicleCrewRole.Gunner;
                if (!IsAssigned(commander) && Props.capacity > 2) yield return VehicleCrewRole.Commander;
            }
        }

        private static string RoleName(VehicleCrewRole role) => role switch {
            VehicleCrewRole.Driver => "водитель", VehicleCrewRole.Pilot => "пилот",
            VehicleCrewRole.Gunner => "наводчик", VehicleCrewRole.Commander => "командир",
            _ => "оператор систем"
        };
        private bool IsHeld(Pawn p) => innerContainer != null && innerContainer.Contains(p);

        private void StartBoardingJob(Pawn pawn, VehicleCrewRole role)
        {
            if (!CanBoard(pawn, role))
            { Reject("Посадка невозможна: место занято или пешка недоступна."); return; }
            JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail("SW_BoardVehicle");
            if (jobDef == null) { Reject("Не найдено задание посадки в технику."); return; }
            Job job = JobMaker.MakeJob(jobDef, parent);
            job.count = (int)role;
            pawn.jobs.TryTakeOrderedJob(job);
        }

        public bool CanBoard(Pawn pawn, VehicleCrewRole role)
        {
            return pawn != null && parent.Spawned && pawn.Spawned && pawn.Map == parent.Map
                && pawn.Faction == parent.Faction && !pawn.Dead && !pawn.Downed
                && !pawn.InMentalState && Count < Props.capacity && !IsHeld(pawn)
                && AvailableRoles().Contains(role);
        }

        public bool TryBoard(Pawn pawn, VehicleCrewRole role)
        {
            if (!CanBoard(pawn, role) || pawn.Position.DistanceTo(parent.Position) > 1.5f)
                return false;
            Map map = pawn.Map;
            IntVec3 oldCell = pawn.Position;
            pawn.DeSpawn();
            if (!innerContainer.TryAdd(pawn))
            {
                IntVec3 restore = IntVec3.Invalid;
                if (oldCell.IsValid && oldCell.InBounds(map) && oldCell.Standable(map))
                    restore = oldCell;
                else if (!CellFinder.TryFindRandomCellNear(parent.Position, map, 5,
                    c => c.InBounds(map) && c.Standable(map), out restore))
                    CellFinder.TryFindRandomCell(map, c => c.InBounds(map) && c.Standable(map), out restore);
                if (restore.IsValid && restore.InBounds(map) && restore.Standable(map))
                    GenSpawn.Spawn(pawn, restore, map);
                Reject("Не удалось поместить пешку в отсек экипажа.");
                return false;
            }
            switch (role) {
                case VehicleCrewRole.Driver: driver = pawn; break;
                case VehicleCrewRole.Pilot: pilot = pawn; break;
                case VehicleCrewRole.Gunner: gunner = pawn; break;
                case VehicleCrewRole.Commander: commander = pawn; break;
                case VehicleCrewRole.SystemsOperator: systemsOperator = pawn; break;
            }
            Messages.Message(pawn.LabelShort + " занял место: " + RoleName(role) + ".",
                new LookTargets(parent), MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private void Eject(Pawn pawn)
        {
            if (pawn == null || !IsHeld(pawn) || parent.Map == null) return;
            if (!CellFinder.TryFindRandomCellNear(parent.Position, parent.Map, 5,
                c => c.InBounds(parent.Map) && c.Standable(parent.Map) && c.GetEdifice(parent.Map) == null,
                out IntVec3 cell))
            { Reject("Нет свободной клетки для высадки; экипаж остаётся внутри."); return; }
            if (innerContainer.Remove(pawn))
            {
                ClearRole(pawn);
                GenSpawn.Spawn(pawn, cell, parent.Map);
            }
        }

        private void ClearRole(Pawn p)
        {
            if (driver == p) driver = null; if (pilot == p) pilot = null;
            if (gunner == p) gunner = null; if (commander == p) commander = null;
            if (systemsOperator == p) systemsOperator = null;
        }
        private void Reject(string msg) => Messages.Message(msg, new LookTargets(parent), MessageTypeDefOf.RejectInput, false);

        public override string CompInspectStringExtra()
        {
            Pawn operatorPawn = Props.vehicleType == "Walker" ? pilot : driver;
            return "Экипаж: " + Count + "/" + Props.capacity + "\n"
                + (Props.vehicleType == "Walker" ? "Пилот: " : "Водитель: ")
                + (operatorPawn?.LabelShort ?? "нет") + "\nНаводчик: " + (gunner?.LabelShort ?? "нет");
        }

        public ThingOwner GetDirectlyHeldThings() => innerContainer;
        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            if (innerContainer == null) return;
            foreach (Pawn p in innerContainer) if (p is IThingHolder h) outChildren.Add(h);
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            if (innerContainer == null || previousMap == null)
            {
                base.PostDestroy(mode, previousMap);
                return;
            }
            foreach (Pawn p in innerContainer.ToList())
            {
                bool found = CellFinder.TryFindRandomCellNear(parent.Position, previousMap, 8,
                    c => c.InBounds(previousMap) && c.Standable(previousMap), out IntVec3 cell);
                if (!found) found = CellFinder.TryFindRandomCell(previousMap, c => c.Standable(previousMap), out cell);
                if (!found)
                    found = CellFinder.TryFindRandomCell(previousMap,
                        c => c.InBounds(previousMap) && c.Standable(previousMap), out cell);
                if (found && innerContainer.Remove(p))
                {
                    ClearRole(p);
                    GenSpawn.Spawn(p, cell, previousMap);
                }
                else if (!found)
                {
                    // Never destroy or discard an occupant if the map has no safe cell.
                    Log.Error("[Galaxy at War] Could not find an ejection cell for vehicle crew pawn " + p);
                }
            }
            base.PostDestroy(mode, previousMap);
        }
    }
}