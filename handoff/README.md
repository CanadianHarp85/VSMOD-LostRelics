# LostRelics handoff — 2026-12-06

The v1.5.0 development branch already contains the source and ZIP. The handoff preserves the isolated server probe, including persistence checks. Interactive client playtesting was not completed.

Source snapshots are stored verbatim as `.cs.txt` so they do not enter the production project's source glob. The probe project files retain their original local references and may need path adjustments before reuse. Test worlds, logs, caches, client settings, and SDK outputs are not part of this handoff.

## Prior work

- `ec32b5c` Package Lost Relics 1.5.0 for Vintage Story 1.22.7
- `afb07be` Add Lost Relics 1.5.0 spells, Genie’s Lamps and carpet flight
- `4c9858c` Prototype seven-second double-tap forward carpet escape boost
- `6463317` Correct Thunderlord Ritual altar instructions
- `52827be` Use confirmed Unstable Beacon altar and isolate ritual kills by dimension
- `7694296` v1.4.0: Thunderlord Ritual, Thunderlord Echo, Demented Glass, Warped Bottle
