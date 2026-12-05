# Lost Relics (Vintage Story 1.22.x)

Charcoal-black Ancient Chests replace 4% of worldgen ruin chests (15% of them are bombs). Each holds one relic:
rings (Aqueri, Riftwalker, Impact), necklaces (Fortuna, Animalism, Procurement, Skulls), Gauntlet of Fire,
Belts of Lifting and Light, scrolls (Everform, Avaloy, Valkoyev, Ascendance, Reconstruction), Drifter/Valkoyev/Seraph
effigies, Ancient Tablet, Glider Frame and Magic Carpet. Jewelry is worn in the new "Relics" tab of the character dialog.
All items are in the shared "AlmostMods" creative tab.

## Build
- `tools/gen_assets.py` and `tools/gen_json.py` generate textures, shapes and JSON into `resources/`.
- `dotnet build -c Release -p:VSDir=<path to Vintagestory install>` then zip `LostRelics.dll` + `resources/*`.
