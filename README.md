# Lost Relics (Vintage Story 1.22.x)

Charcoal-black Ancient Chests replace 4% of worldgen ruin chests (15% of them are bombs). Each holds one relic,
and relics are found nowhere else:

- **Rings:** Aqueri, Riftwalker, Impact
- **Necklaces:** Fortuna, Animalism, Procurement, Skulls, Respiration, Reclamation
- **Circlets:** Enoch, Awareness, Minerology, Many Thoughts
- **Gauntlet of Fire**
- **Belts:** Lifting, Light, Bells, Anchors, Many Things
- **Cloaks:** Valkoyev, Whimsy, Dashing, Carrying, Sailing (new cloak slot)
- **Books:** Bounding, Soaring, Warding, Rigidity, Valois (Valois only with Stand Resolute)
- **Scrolls:** Everform, Avaloy, Valkoyev, Ascendance, Reconstruction
- **Effigies:** Drifter, Valkoyev, Seraph
- Ancient Tablet, Glider Frame, Magic Carpet, Hammer of Hephaestus Successor, temporal gears

With Stand Resolute installed, the Scroll of Valkoyev summons a friendly Valkoyev for 3 minutes and the Book of Warding sends Valkoyev away.

Jewelry is worn in the new "Relics" tab of the character dialog. All items are in the shared "AlmostMods" creative tab.

Idea and design by SniperGecko. Built with Claude (Anthropic).

## License
See [LICENSE](LICENSE): anyone may make a new version for a newer Vintage Story without asking, as long as they
credit SniperGecko for the idea and publicly state the mod was built in whole or in part by Claude and/or ChatGPT.

## Build
- `tools/gen_assets.py` and `tools/gen_json.py` generate textures, shapes and JSON into `resources/`.
- `dotnet build -c Release -p:VSDir=<path to Vintagestory install>` then zip `LostRelics.dll` + `resources/*` + `LICENSE` (as LICENSE.txt).
- Older versions are kept in `releases/`.
