# Task: Art V2 — dark heroic fantasy restyle (for Antigravity)

> **ЗМІНА ОБСЯГУ (18:25, 11.12):** усю графіку ЮНІТІВ (archer, imp/Кістяки, drake/Фенікс, knight, golem, phoenix_egg — і базові спрайти, і всі кадри walk/attack у `Assets/Art/Units` та `Assets/Art/Units/Anim`) тепер малює головний розробник. **Antigravity НЕ створює, не змінює і не видаляє жодного файлу в `Assets/Art/Units/**`.** Вечірня сесія робить лише: карти **заклять і будівель** — card_meteor, card_heal, card_freeze, card_siege, card_watchtower (карти юнітів card_archer, card_drake, card_imps, card_knight, card_golem теж малює головний розробник — НЕ чіпати), FX (meteor, explosion, smoke, fx_boulder), 8 UI-іконок, кущі арени, menu_bg, building_rubble, спрайти й кадри siege_*/watchtower_* у `Assets/Art/Buildings`. Пункти нижче про юнітів — скасовано.

> **ЗАКРИТО (20:30, 11.12):** усе, що Antigravity не встиг через ліміт генерації (card_heal, card_freeze, fx_meteor, fx_explosion, fx_smoke, 8 UI-іконок, кущі на arena_bg, menu_bg), домалював головний розробник — коміт 792508a. **Завдання Art V2 повністю виконане, нічого з цього списку НЕ перемальовувати.**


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

## Phase B fix — review findings (do this now)

Review of Phase B: knight, golem, towers, fortresses, arena river/paths and the knight/golem cards are good. The rest is **not** in the approved style — it is flat vector shapes with a thin outline, not painterly. Redo with the same painterly image quality as `knight_blue.png` / `golem_red.png` (generated paintings, not shapes drawn in code):

1. **Units** — archer, drake, imp: base sprites (blue, red) and **all** their walk/attack frames. Designs: archer = hooded rune marksman with a heavy longbow, leather and plate, glowing rune arrows; drake = chunky fire drake with big wings, horns, ember belly glow; imps = small mischievous crystal-horned imps with curved daggers (3 of them are spawned, so one imp sprite).
2. **Cards** — card_archer, card_drake, card_imps, card_meteor, card_heal, card_freeze: painted illustrations with a painted scene background, same quality as card_knight / card_golem.
3. **Animation frames for all 5 units** — the knight's walk frames are almost the same pose shifted. Walk must show legs clearly alternating (stride left / pass / stride right / pass); attack must show wind-up → strike → follow-through. If 8 fully distinct walk frames are too hard, make 4 distinct key poses and repeat them (0,1,2,3,0,1,2,3). Same size, anchor and proportions across frames.
4. **Arena edge bushes** in `arena_bg.png` are flat star shapes — repaint them as painterly dark-fantasy shrubs/rocks matching the rest of the arena. Do not move paths, platforms, river or bridges.
5. **menu_bg.png** — flat vector mountains; repaint as a painterly dark-fantasy backdrop (dusk sky, cliffs, distant ruins), leaving the middle free for the logo, the two towers and the button.

Then repeat all 5 verification steps and write `Docs/_ART_V2_FIX_DONE.txt` (what was redone + verification results).

## Phase C — owner's new requests (do after / together with the Phase B fix)

The owner wants **one consistent dark-fantasy theme for every card**. Replace two unit concepts and redo the meteor. Keep internal ids and file names (`drake_*`, `imp_*`, `card_drake`, `card_imps`) so the builder links everything; only the art, display names and mechanics change.

### C1. Чарострілець (archer) — new look
Painterly hooded rune marksman, heavy longbow, leather + plate, glowing rune arrows. Base sprites, all walk/attack frames, card art. Stats unchanged.

### C2. Вогнекрил → **Фенікс** (id stays `drake`)
- Art: majestic chunky fire phoenix, flaming wings and tail, ember core; base sprites, walk (= flying loop) and attack frames, card art `card_drake.png`.
- New sprites: `Assets/Art/Units/phoenix_egg_blue.png`, `phoenix_egg_red.png` (512×512, glowing egg in a nest of embers, team-coloured cracks/runes) — add them to `BuilderArt` with a placeholder fallback like other sprites.
- Card: name **«Фенікс»**, cost 4, description «Відроджується з яйця, якщо яйце не знищити».
- Unit stats: 280 HP, 80 damage, attack interval 1.2 s, range 1.8, flying, targets ground and air, speed 1.3, fire projectile (as now).
- **Rebirth mechanic:**
  1. When a Phoenix that was not reborn dies: fire burst, 50 damage to enemies within radius 1.0 (buildings ×0.5), then an **Egg** appears at that spot (on the ground).
  2. Egg: 180 HP, does not move, does not attack, can be hit by ground and air attackers and by spells; it is a valid target for enemies like any ground unit; it does not count for "unit kills" twice.
  3. If the Egg survives **4 s** it hatches into a new Phoenix at full HP with a short hatch effect (reuse the deploy/spawn circle + crystal flash). The reborn Phoenix **does not** lay another egg when it dies (no infinite loop).
  4. Freeze pauses the hatch timer while the egg is frozen.
  - **No countdown number or timer UI above the egg.** Only its normal HP bar; hatching is shown by the egg itself (glow pulsing faster and a small wobble in the last second).
  5. Works for both teams; the AI must be able to play the card as before; the balance simulator must run it.
- Implement in gameplay code with the least invasive change (e.g. a small `PhoenixRebirth` component or a `rebirthEggData` field on `UnitData`), keep Ukrainian comments, English identifiers, `[SerializeField] private` + builder wiring as the rest of the project. Update `Docs/GAME_DESIGN.md` and `Docs/CODE_CONTRACT.md` for the new card.

### C3. Іскорки → **Кістяки** (id stays `imps`)
- Art: three small undead skeleton warriors — rusty helmets, notched swords and round shields, faint team-coloured soul fire in the eye sockets and ribcage. One sprite set (`imp_*`), base + all frames, card art `card_imps.png` showing three of them.
- Card: name **«Кістяки»**, cost 2, spawn 3, description «Трійка швидких кістяних воїнів». Stats unchanged.

### C4. Meteor
The current meteor sprite looks bad. Repaint `fx_meteor.png` (a burning rock with a long flame tail pointing **up**, the rock at the bottom of the image — the code rotates it along its flight), `fx_explosion.png`, `fx_smoke.png` and `card_meteor.png` in the painterly style. The meteor now flies in an arc from the caster's tower crystal to the target (already implemented in `VfxInstance`, don't change that logic).

### C5. Match HUD layout (`Assets/Scripts/Editor/BuilderArenaScene.cs`)
- Move the **timer** pill from top-centre to the **top-left** corner (same margins as the gear button on the top-right).
- **Enemy towers and enemy fortress**: put their HP bar/label **above** the building instead of below it (player buildings keep the label below). Make sure the enemy fortress label does not overlap the top HUD and that labels stay readable over the art.

### Verification
All 5 Phase B verification steps, plus:
- simulator: 40 matches, 0 errors; report the Phoenix card's win-rate line from `Docs/BALANCE_SIM.md`;
- a screenshot (add a capture to `BuilderScreenshots` if needed, e.g. `arena_phoenix.png`) that shows a Phoenix egg on the field;
- check `Docs/Screenshots/arena.png` for the new timer position and enemy HP labels above buildings.

Marker: `Docs/_ART_V2_C_DONE.txt` with the list of changes and verification results (you may write `_ART_V2_FIX_DONE.txt` too if you finished the fix first).

## Phase D — art for two new building cards (ART ONLY, no code)

Claude writes all code for these cards (grid placement, building cards, aggro). You only paint, in the same painterly dark heroic fantasy style, in your image session. Do **not** edit any `.cs` file for Phase D; just put the files at these paths (the code will pick them up by name).

1. **Облогова катапульта** (siege engine, shoots at enemy buildings from near the bridge)
   - `Assets/Art/Buildings/siege_blue.png`, `siege_red.png` — 512×512, transparent, 3/4 top-down, base at the bottom. Heavy dark-wood and iron catapult/trebuchet with rune-carved arm, a glowing rune boulder in the sling, team-coloured banners and glow.
   - Attack frames `Assets/Art/Buildings/Anim/siege_{blue,red}_attack_0..5.png` — 0 rest, 1–2 arm pulled back (wind-up), 3 release (arm up), 4–5 settle back. Same size and anchor as the base sprite.
   - Projectile `Assets/Art/FX/fx_boulder.png` — 256×256, burning rune boulder, round, no tail.
   - Card `Assets/Art/Cards/card_siege.png` — 512×512 painted illustration.
2. **Сторожова вежа** (wooden-and-stone watchtower with **two archers** on top, defensive)
   - `Assets/Art/Buildings/watchtower_blue.png`, `watchtower_red.png` — 512×512, transparent, 3/4 view, base at the bottom; the two archers clearly visible on the platform, team colours on cloaks and banner.
   - Attack frames `Assets/Art/Buildings/Anim/watchtower_{blue,red}_attack_0..3.png` — 0 idle, 1 both draw bows, 2 release, 3 recover. Same size/anchor.
   - Card `Assets/Art/Cards/card_watchtower.png` — 512×512.
3. `Assets/Art/Buildings/building_rubble.png` — 512×512 small pile of broken wood, stone and iron (left when a building card is destroyed or expires).

Write `Docs/_ART_D_DONE.txt` listing the files (can be in the same evening session as Phase B fix / C; write `_ART_V2_C_DONE.txt` as well when that part is done).

## Owner feedback after playing the current build (applies to the evening session)

1. **Walk animations look like left-right sliding** — the frames are the same pose shifted. Every walk frame must be a **new pose of the same character**: make each frame by **editing the base sprite with image-to-image** (feed the base PNG as the reference image, ask for the same character, same camera, same size, only the pose changes). Walk cycle poses: 0 contact (left foot forward), 1 down, 2 passing, 3 up, 4 contact (right foot forward), 5 down, 6 passing, 7 up — legs and arms must visibly swing. Golem: heavy stomp, body sways and fists swing. Phoenix: wing-flap cycle (wings up → mid → down → mid). Attack: wind-up → strike → follow-through with a clearly different weapon position in each frame. Redo the walk frames of **knight and golem too**.
2. **Phoenix currently looks like a bat** (that is still the old drake art). The new Phoenix must read instantly as a **fire bird**: feathered flaming wings (no bat membrane), long trailing tail feathers of fire, bird head with a beak and crest, glowing ember chest; team colour in the flame tips (blue-cyan fire for the player, red-orange for the enemy).
3. **Archer and skeletons were only slightly changed** — they must be fully new designs in the dark heroic fantasy style as described in C1 and C3, generated paintings, not edits of the old flat sprites.
4. Before writing the marker, make a contact sheet `Docs/StyleTest/anim_check.png` (all 8 walk frames of each unit in a row) and check yourself that legs/wings really change between frames.
