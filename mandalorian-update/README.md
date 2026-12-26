# Galaxy at War — Mandalorian combat / clan update

This source-only development snapshot is based on the latest supplied
Mandalorian DIN CRAFTING UPDATE archive. It does not redistribute textures,
sounds, previous assembly binaries, build caches, or backup imagery.

GitHub Actions compiles the pinned .NET 10 project and publishes a compiled
overlay ZIP. Extract that ZIP over the existing complete mod folder from the
DIN CRAFTING UPDATE, replacing matching files. Do not install this source-only
folder as a separate mod; the existing assets are required.

The project preserves all prior Def IDs and persisted hero/ability indices.
See Star_Wars_Galaxy_at_War/BUILD_STATUS_CURRENT.txt for local static verification.
Runtime validation in RimWorld is still needed.
