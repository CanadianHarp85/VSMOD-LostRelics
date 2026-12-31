# Lost Relics (Vintage Story 1.23.0-rc.1)

Charcoal-black Ancient Chests replace 4% of worldgen ruin chests (15% of them are bombs). Each holds one relic,
and relics are found nowhere else:

- **Rings:** Aqueri, Riftwalker, Impact
- **Necklaces:** Fortuna, Animalism, Procurement, Skulls, Respiration, Reclamation
- **Circlets:** Enoch, Awareness, Minerology, Many Thoughts
- **Gauntlet of Fire**
- **Belts:** Lifting, Light, Bells, Anchors, Many Things
- **Cloaks:** Valkoyev, Whimsy, Dashing, Carrying, Sailing (new cloak slot)
- **Books:** Bounding, Soaring, Warding, Rigidity, Valois (Valois only with Stand Resolute), Thunderlord Ritual tome
- **Scrolls:** Everform, Avaloy, Valkoyev, Ascendance, Reconstruction
- **Effigies:** Drifter, Valkoyev, Seraph
- Ancient Tablet, Glider Frame, Magic Carpet, Hammer of Hephaestus Successor, temporal gears

With Stand Resolute installed, the Scroll of Valkoyev summons a friendly Valkoyev for 3 minutes and the Book of Warding pushes Valkoyev back like any creature; click one directly with the book to send it away.

**Thunderlord Ritual** (needs Stand Resolute, Temporal Field and Stability Spikes): build a Temporal Field Block ringed by Enlightened Glass with an Empowered Instability Spike on top, use the tome on the spike (it glows red), then slay two Valkoyev within 6 blocks. The first drops your temporal stability to 0, the second summons a Thunderlord Echo (2000 HP, tier 9 stomps, about 34 blocks tall). While it lives, drifters burn and Valkoyev kneel.

**Nightmare Shivers** drop Demented Glass, which darkens the area around it and crafts into a Warped Bottle that instantly rots food in any inventory it shares.

Jewelry is worn in the new "Relics" tab of the character dialog. All items are in the shared "AlmostMods" creative tab.

Idea and design by SniperGecko. Built with Claude (Anthropic).

## License
See [LICENSE](LICENSE): anyone may make a new version for a newer Vintage Story without asking, as long as they
credit SniperGecko for the idea and publicly state the mod was built in whole or in part by Claude and/or ChatGPT.

## Build
- `tools/gen_assets.py` and `tools/gen_json.py` generate textures, shapes and JSON into `resources/`.
- `dotnet build -c Release -p:VSDir=<path to Vintagestory install>` then zip `LostRelics.<version>.dll` + `resources/*` + `LICENSE` (as LICENSE.txt).
- Older versions are kept in `releases/`.

## 1.5.0 development build

- **Scroll of Smiting** channels three lightning strikes. It never uses the server weather system to ignite blocks or creatures.
- **Book of Spellbinding** binds a blank book and eight matching scrolls. Everform is excluded. The bound book casts without being consumed.
- **Genie's Lamps** take two flowers in either order. Light both lamps on the same channel, then use a Magic Carpet on either to fly to the other. Sneak-right-click with an empty hand to extinguish, then again to recover the flowers. Carpet routes stay within a single dimension.
- **Magic Carpet** uses W/S to move, A/D to turn, two quick presses of W to boost, and two quick presses of sneak to dismount.

Build with the .NET 10 SDK and a local Vintage Story 1.23.0-rc.1 install:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1
```

Pass `-VSDir "C:\path\to\Vintagestory"` if the game is not installed in the default AppData location.
The ZIP is written to `releases/` without copying anything into your Mods folder.
