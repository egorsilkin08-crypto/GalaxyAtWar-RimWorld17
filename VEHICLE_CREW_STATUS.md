# Vehicle crew work — 1.9.3 branch status

Branch: feature/vehicle-crew-1.9.3

## Committed files
- Star_Wars_Galaxy_at_War/Source/CompVehicleCrew.cs
- Star_Wars_Galaxy_at_War/Defs/GalacticVehicles.xml
- GAW_Repulsor/Patches/Repulsor.xml
- patches/MobileDroid-crew-integration.patch

## Important repository limitation
The GitHub repository's main branch currently contains only legacy ZIP archives and build workflows, not the unpacked 1.9.3 source tree. Therefore this feature branch is an overlay, not a complete buildable mod checkout. The supplied 1.9.3 ZIP is the source of truth for the existing MobileDroid.cs and project files. The integration patch has not yet been applied to that file in this repository, and no DLL has been built.

## Known remaining work before release
1. Import the complete 1.9.3 source tree into this branch (or attach the 1.9.3 source archive to a GitHub release and update the build workflow to fetch that exact asset).
2. Apply patches/MobileDroid-crew-integration.patch to Source/MobileDroid.cs.
3. Review RimWorld 1.7 API signatures against Krafs.Rimworld.Ref 1.7.5041; compile with warnings as errors.
4. Fix any XML Def inheritance / race requirements surfaced by the game's Def loader.
5. Add actual production/recruitment/spawn integration for the new PawnKindDefs.
6. Run in-game tests for boarding, ejection, death, map transfer, save/load, and ordinary autonomous droid regression.

## Safety
Do not merge into main or distribute a release DLL until all six items are completed. The new vehicle defs are intentionally separate from SW_MobileCombat and SW_MobileWalker so old saves and ordinary droids retain their existing identities.
