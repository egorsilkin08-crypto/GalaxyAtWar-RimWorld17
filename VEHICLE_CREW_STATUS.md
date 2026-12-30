# Vehicle crew work — Galaxy at War 1.9.3

Branch: `feature/vehicle-crew-1.9.3`

## Current overlay files
- `Star_Wars_Galaxy_at_War/Source/CompVehicleCrew.cs`: crew holder, role assignment, inspect/gizmo UI, boarding validation, ejection and destruction recovery.
- `Star_Wars_Galaxy_at_War/Source/JobDriver_BoardVehicle.cs`: reserved approach job; boarding only after reaching the vehicle.
- `Star_Wars_Galaxy_at_War/Defs/VehicleCrewJobs.xml`: `SW_BoardVehicle` JobDef.
- `Star_Wars_Galaxy_at_War/Defs/GalacticVehicles.xml`: distinct tank and piloted walker defs/kinds.
- `Star_Wars_Galaxy_at_War/Languages/Russian/DefInjected/ThingDef/GalacticVehicles.xml` and `PawnKindDef/GalacticVehicles.xml`: Russian labels.
- `GAW_Repulsor/About/About.xml` and `Patches/Repulsor.xml`: optional graphic add-on targets only the dedicated tank kind.
- `patches/MobileDroid-crew-integration.patch`: source hunk to add role mapping, operator gating and disable fold-up for crew vehicles.

## Verified source facts
The supplied 1.9.3 archive defines `SW_MobileCombat` and `SW_MobileWalker` as autonomous `SWGalactic.MobileDroid` pawns. The existing Repulsor patch originally changed the generic combat pawn kind's texture. This overlay adds separate DefNames and leaves the original droid Defs untouched.

## Not yet build-ready
The GitHub `main` branch does not contain the unpacked 1.9.3 source tree or its project references; it contains only older archives and workflow files. The overlay therefore cannot be compiled as a standalone checkout. The integration patch has not been applied to the full `MobileDroid.cs` in GitHub, and no DLL has been built or tested in RimWorld.

## Required before release
1. Import the exact 1.9.3 source tree and project assets into the branch.
2. Apply and review `MobileDroid-crew-integration.patch` against that exact `MobileDroid.cs`.
3. Compile against RimWorld 1.7 references with warnings treated as errors.
4. Fix any compiler or Def-loader errors.
5. Add production, recruitment, faction and spawn integration for the new PawnKindDefs.
6. Test boarding, ejection, death/destruction recovery, map transfer, save/load, combat gating and autonomous-droid regression in RimWorld 1.7.

Do not merge to `main` or distribute a release DLL until these checks pass.
