# Vehicle crew work — Galaxy at War 1.9.3

Branch: `feature/vehicle-crew-1.9.3`

## Added overlay files
- `Source/CompVehicleCrew.cs`: holder, role assignments, selected-vehicle gizmo, inspection text, boarding validation, ejection and destruction recovery.
- `Source/JobDriver_BoardVehicle.cs`: reserved approach job; a pawn only enters after reaching the vehicle.
- `Defs/VehicleCrewJobs.xml`: `SW_BoardVehicle` JobDef.
- `Defs/GalacticVehicles.xml`: new independent `SW_RepulsorTank` and `SW_PilotedWalker` ThingDefs/PawnKindDefs.
- Russian ThingDef and PawnKindDef translations.
- Repulsor add-on metadata and texture patch now target only `SW_RepulsorTankKind`.
- `patches/MobileDroid-crew-integration.patch`: role mapping, operator movement gate, gunner fire gate, removal of unsafe fold-up for vehicles, and inclusion of component gizmos.

## Source-based checks completed
- The exact 1.9.3 `MobileDroid.cs` was extracted from the user-provided archive.
- The integration patch was regenerated from that exact file and passed `patch --dry-run -p1`.
- The new vehicle XML files and language XML files were parsed successfully in the local validation pass.
- Existing `SW_MobileCombat` and `SW_MobileWalker` DefNames remain unchanged; vehicles have separate DefNames.
- Core tank Def uses a core texture path; the optional Repulsor add-on changes only the dedicated tank kind.

## Release blockers
- The GitHub `main` branch does not contain the unpacked 1.9.3 source tree, so this branch is still an overlay, not a complete checkout.
- The integration patch has not been applied to the full `MobileDroid.cs` in GitHub.
- The new PawnKindDefs do not yet have a player-facing module/production/deployment path.
- No .NET SDK, RimWorld reference assemblies, or game runtime is available in this execution environment. No DLL compile or in-game simulation has been performed.
- Runtime checks remain necessary for boarding interruption, save/load, map transfer, death/destruction recovery, combat gating, and ordinary autonomous droid regression.

Do not merge to `main` or distribute a release DLL until the source tree is imported, the patch is applied, the build passes, and in-game tests pass.
