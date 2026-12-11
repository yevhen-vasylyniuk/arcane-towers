# Task: Art V2 — dark heroic fantasy restyle (for Antigravity)

The current game looks dull and unfinished: three different styles mixed (painted cards, flat vector units, vector towers with thick outlines), a muddy dark-green arena, tiny units, no glow. The owner chose a new direction: **dark heroic fantasy in the spirit of classic stylized RTS fantasy** — chunky hand-painted characters, heavy exaggerated armour, big pauldrons and weapons, weathered metal, glowing runes, epic but moody.

This task has **two phases. Do Phase A only, then STOP** and wait for a message that says Phase B is approved.

## Hard rules (both phases)

- **Original designs only.** Do not copy or imitate any existing game's characters, races, factions, emblems, logos, UI frames or maps (no Warcraft/Blizzard, no Clash Royale/Supercell). "Spirit of the genre" only: proportions, painterly technique, mood.
- **Dark but readable.** The mood is dark; the picture must not be. Rules:
  - environment in mid values (dusk stone, cold moss, old flagstones) — never near-black;
  - characters lit by a strong warm key light from top-left plus a coloured rim light;
  - team colours and magic are the brightest, most saturated things on screen: player = cold cyan/blue `#2FA8FF` / glow `#7FF6FF`; enemy = blood red/ember `#E0302E` / glow `#FF8A3D`;
  - glowing parts (runes, crystals, eyes, magic) are painted near-white in the core with a coloured halo, so bloom can pick them up.
- **Chunky proportions:** large heads/hands/weapons, short legs, wide shoulders; silhouettes readable at 120 px tall.
- Same camera as now: 3/4 top-down (~50°). Transparent PNG with true alpha, ~4% padding, no baked ground shadows, no text.
- One consistent painterly technique across units, buildings, arena, cards and UI. Dark painted outline (not black vector line), 3–4 value shading, visible brush texture on large surfaces.
- Keep every existing file name, size and anchor convention from `Docs/ART_BRIEF.md` (feet/base at the bottom edge, ~512×512 units, etc.) so the builder links the art without code changes.
- Write `Assets/Art/STYLE.md` anew for this style (palette hex codes, light, outline, shading rules) — it replaces the old one.

## Phase A — style test (do not touch game assets)

Put everything in `Docs/StyleTest/` (not in `Assets/`, so the game does not change yet):

1. `knight_blue.png` — Рунний лицар, player side: heavily armoured rune knight, huge pauldrons, greatsword or sword + tower shield, glowing cyan runes. Same framing as `Assets/Art/Units/knight_blue.png`.
2. `knight_red.png` — the same knight, enemy colours.
3. `golem_red.png` — Кристальний голем, enemy: massive stone-and-crystal brute, ember-red crystal core.
4. `tower_blue.png` — player lane tower: dark stone and iron, glowing crystal on top (the crystal is the muzzle — keep it at the top centre).
5. `fortress_red.png` — enemy fortress: bigger, menacing, crimson crystal.
6. `arena_piece.png` — 1080×1080 crop of the arena: a lane path, a piece of river with a bridge and grass/stone edges in the new style.
7. `card_knight.png` — 512×512 card illustration of the knight.
8. `style_mock.png` — 1080×1920 mock-up of a full match screen: the arena in the new style with the tower, fortress, two knights and the golem placed on it at real game size (units ~140 px tall, towers ~300 px wide), plus the card row at the bottom. This is the picture the owner will judge.
9. `STYLE_DRAFT.md` — the draft style guide (palette, light, outline, shading).

Do **not** run Unity for Phase A, do not change any code or files under `Assets/`.

Marker when done: `Docs/_STYLE_TEST_DONE.txt` listing the files.

## Phase B — full restyle (only after approval)

**Approved.** Owner feedback on Phase A: the style is good — keep `Docs/StyleTest/STYLE_DRAFT.md` as the base and the knight/golem/tower/fortress designs from the test. Changes for Phase B:
- make characters chunkier: bigger heads, hands, pauldrons and weapons, shorter legs (stylized RTS proportions, not realistic);
- every card illustration is new in this style (in the mock-up Meteor and Heal were still the old art);
- clean the joint where tower/fortress bases meet the stone path.

Repaint in the approved style, replacing files in place (same names):

- **Units** `Assets/Art/Units/`: all base sprites (knight, archer, golem, drake, wisp — blue and red) and all animation frames in `Assets/Art/Units/Anim/` (walk 0..7, attack 0..5 for every unit and team). Frames of one animation must keep the same size, anchor and body proportions.
- **Buildings** `Assets/Art/Buildings/`: tower, fortress (blue, red), ruins.
- **Arena & menus** `Assets/Art/Arena/`: arena_bg, menu_bg, logo (Arcane Towers, own lettering); `Assets/Art/UI/loading_bg.png`.
- **Cards** `Assets/Art/Cards/`: all 8 card illustrations.
- **UI** `Assets/Art/UI/`: card frame, buttons, panels, tab bar, progress bar, avatar frame, gear — dark iron/stone with brass and rune accents, still high contrast for text.
- **FX** `Assets/Art/FX/`: meteor, explosion, freeze, heal, energy drop/splash, crystal flash, projectiles — bright cores, coloured halos.

Code side in Phase B (edit only what is listed):

- `Assets/Scripts/Editor/BuilderData.cs`: increase unit `visualHeight` by about 30% so units read better (keep ratios between units; golem stays the biggest). Run `ArcaneTowersBuilder.ResetBalance` afterwards.
- `Assets/Scripts/Editor/BuilderArenaScene.cs` (and Menu/Loading builders if they own a camera): add a global URP post-processing Volume and enable post-processing on the camera: Bloom (threshold ~0.9, intensity ~0.8, scatter ~0.6), Color Adjustments (contrast +15, saturation +10), Vignette (~0.25, dark). Create the Volume Profile asset under `Assets/Settings/` from code in the builder, like other generated assets.
- Nothing else in gameplay code.

Verification for Phase B (all required, report results in the marker):

1. `ArcaneTowersBuilder.BuildAllBatch` → log contains `ARCANE BUILD OK`.
2. `ArcaneTowersBuilder.ResetBalance`.
3. `BalanceSimulator.SimulateBatch -simMatches 20` → `Docs/BALANCE_SIM.md`, 0 errors.
4. `ArcaneTowersBuilder.CaptureScreenshotsBatch` → `Docs/Screenshots/*.png` refreshed, log shows `Loading -> MainMenu OK` and `MainMenu -> Arena OK`.
5. Look at `Docs/Screenshots/arena.png` and `menu.png` yourself: no placeholder art left, units clearly visible, nothing near-black.

Marker when done: `Docs/_ART_V2_DONE.txt` — list of replaced files, any file you could not make, and the verification results.
