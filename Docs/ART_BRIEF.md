# Arcane Towers — Art Brief (for Antigravity)

You are the **art director and artist** for a university Unity project, a 2D real-time lane-battle game called **Arcane Towers**
(two arcane mage factions, each with a fortress and two defense towers, send troops down two roads and cast spells).
Game code, balance and Unity scene are made by another agent (Claude). **Your job is graphics only.**

## Rules
- Write files **only** inside `Assets/Art/` of this workspace. Do not touch scripts, scenes, ProjectSettings, and do not create `.meta` files.
- Use the **exact file names and folders** below (lower-case, `.png`). The code loads them by name.
- You decide the look. Requirements: one **consistent original style** across every asset (do not imitate any existing game's characters or art):
  stylized hand-painted 2D fantasy, bold readable silhouettes, clean dark outlines, saturated colors, arcane theme (glowing runes, crystals, magic).
  Camera: **3/4 top-down** (looking down at ~50°). Light from top-left.
- Teams: **Player = blue/cyan**, **Enemy = red/crimson**. Team color must be obvious at a small size (units are shown ~90–140 px tall on a 1080×1920 screen).
- Everything except `arena_bg`, `menu_bg` and card illustrations must be **PNG with real alpha transparency** (no checkerboard, no white/colored halo, no ground, no cast shadow — the game adds its own shadow).
  If your image generator cannot output alpha, generate on a flat chroma color and key it out with a script, then check the edges.
- Crop each transparent sprite tightly (about 4% padding). Pixel sizes below are targets; exact size is not critical (the game scales sprites by height), aspect ratio and content are.
- No text, letters, numbers, watermarks or UI inside images (except `logo.png`).
- Work in the phases below, in order. After each phase, write the marker file named in that phase so the other agent knows it can use the assets.
- Before starting, write a 10–15 line `Assets/Art/STYLE.md` (palette hex codes, outline rule, shading rule) and follow it.

## Phase 1 — required (marker: `Assets/Art/_PHASE1_DONE.txt` listing all files created)

### Arena — `Assets/Art/Arena/`
**`arena_bg.png` — exactly 1080×1920, opaque.** Top-down view of the battlefield, drawn as ground only (NO towers, NO units, NO text, NO UI).
Pixel coordinates (origin top-left, x right, y down). Please respect them as closely as you can, the game logic uses them:
- Playable field: x 20…1060, y 110…1620. Outside it: decorative border (dark forest, rocks, crystals). Ground: grass/arcane stone, not noisy — units must read clearly on it.
- **River**: horizontal band across the whole width, centered at **y = 870**, about 90 px thick, glowing arcane water.
- **Two stone bridges** crossing the river, centered at **x = 240** and **x = 840**, about 150 px wide.
- **Two roads** (lanes), about 130 px wide, vertical, centered at **x = 240** and **x = 840**, running from y ≈ 460 to y ≈ 1280 across the bridges.
- Round stone **tower platforms** (~210 px diameter) centered at **(240, 460)**, **(840, 460)** [enemy] and **(240, 1280)**, **(840, 1280)** [player].
- Larger **fortress platforms** (~320 px diameter) centered at **(540, 270)** [enemy] and **(540, 1470)** [player].
- From each tower platform the road continues and curves inward to the fortress platform of the same side.
- Top half (enemy side) has subtle red accents (banners, crystals, ground tint), bottom half (player side) subtle blue accents. Layout is mirror-symmetric top/bottom.
- Zones y 0…110 and y 1620…1920 will be covered by UI: just continue ground/decoration there, nothing important.

**`menu_bg.png` — 1080×1920, opaque.** Title-screen illustration: two arcane towers (blue vs red) facing each other under a magical sky; keep the upper third calm (logo goes there) and the lower half fairly dark/calm (buttons go there). No text.

**`logo.png`** — transparent, ~900×360: the title text "ARCANE TOWERS" as a fantasy game logo.

### Buildings — `Assets/Art/Buildings/` (transparent, 3/4 top-down, base at the bottom of the image)
- `tower_blue.png`, `tower_red.png` — arcane defense tower with a glowing crystal on top (~420×560).
- `fortress_blue.png`, `fortress_red.png` — the main fortress, clearly bigger and more important than a tower (~640×640).
- `tower_ruins_<blue|red>.png`, `fortress_ruins_<blue|red>.png` — destroyed versions, same canvas and footprint (made by `Tools/art/make_fx.py` from the intact sprites).

### Units — `Assets/Art/Units/` (transparent, ~512×512, full body, feet near the bottom edge, one character per image)
Blue (player) units walk **up the screen**, so draw them **seen from behind (3/4 back view)**.
Red (enemy) units walk **down the screen**, so draw them **from the front (3/4 front view)**. Same design, different team color and view.
| files | unit |
|---|---|
| `knight_blue.png`, `knight_red.png` | **Rune Knight** — armored melee warrior, sword + shield with glowing runes. Medium size. |
| `archer_blue.png`, `archer_red.png` | **Spellbow** — hooded ranger with a bow that shoots arcane arrows. Slim. |
| `golem_blue.png`, `golem_red.png` | **Crystal Golem** — huge slow stone golem with crystals in the team color; attacks buildings with fists. Biggest unit. |
| `drake_blue.png`, `drake_red.png` | **Emberwing** — small flying drake/wyvern with spread wings (seen from above/behind for blue, front for red); spits fire. |
| `imp_blue.png`, `imp_red.png` | **Sparkling** — tiny mischievous arcane imp with a little dagger; deployed in packs of three. Smallest unit. |

### Card illustrations — `Assets/Art/Cards/` (512×512, opaque, square portrait/icon with a simple painted background, no text, no frame)
`card_knight.png`, `card_archer.png`, `card_golem.png`, `card_drake.png`, `card_imps.png` (three imps),
`card_meteor.png` (spell: a flaming arcane meteor), `card_heal.png` (spell: green-gold healing rune circle), `card_freeze.png` (spell: ice storm / frozen rune).
Cards are neutral (not team-colored) but the units should be recognizable as the same characters.

### UI — `Assets/Art/UI/` (transparent)
- `ui_card_frame.png` (~400×520) — ornate card frame; the inner window (where the 512×512 illustration shows) must be transparent.
- `ui_panel.png` (256×256) — dark arcane stone/wood panel with a border, designed for 9-slice (uniform center, ~48 px borders).
- `ui_button.png` (256×96) — fantasy button, 9-slice friendly, no text.
- `ui_energy_icon.png` (128×128) — the "energy" resource: a glowing arcane crystal / mana drop (purple-magenta).

### Effects — `Assets/Art/FX/` (transparent)
- `fx_arrow.png` — glowing arcane arrow pointing **right** (~256×64).
- `fx_orb_blue.png`, `fx_orb_red.png` — tower magic bolt/orb (~128×128).
- `fx_fireball.png` — small fireball pointing **right** (~192×96) (drake attack).
- `fx_meteor.png` — big flaming meteor falling **straight down** (~256×384).
- `fx_explosion.png` — single-frame fiery explosion burst seen from above (~512×512).
- `fx_heal_circle.png` — top-down green-gold healing rune circle (~512×512).
- `fx_freeze_circle.png` — top-down icy blue rune circle with frost (~512×512).
- `fx_ice_block.png` — translucent ice crystal chunk used to cover a frozen unit (~256×256).
- `fx_slash.png` — white/cyan melee slash arc (~256×256).
- `fx_spawn_circle.png` — **white** summoning rune ring (it will be tinted in code) (~256×256).
- `fx_smoke.png` — soft grey smoke puff (~256×256).
- `fx_spark.png` — small **white** 4-point star spark (~64×64).

## Phase 2 — optional, only after Phase 1 is complete (marker: `Assets/Art/_PHASE2_DONE.txt`)
Frame animations for each unit and team, **same character, same canvas size and same position of the feet in every frame** (so the sprite does not jitter):
- `Assets/Art/Units/Anim/<unit>_<team>_walk_0.png … _walk_3.png` (4-frame walk cycle)
- `Assets/Art/Units/Anim/<unit>_<team>_attack_0.png … _attack_2.png` (3-frame attack: wind-up, hit, recover)
with `<unit>` ∈ knight, archer, golem, drake, imp and `<team>` ∈ blue, red. Only deliver a set if its frames are really consistent;
skip a set rather than deliver a jittery one (the game falls back to procedural animation for missing sets).

## Phase 3 — better animations and death effect (marker: `Assets/Art/_PHASE3_DONE.txt`)
The Phase 2 frames are clean and consistent, but in the game the units look almost static: the walk frames differ by only a few
pixels and the attack is barely visible. Redo the animation sets with **the same characters, same canvas (512×512), same scale and
the same feet position** as the existing `Assets/Art/Units/<unit>_<team>.png`, using the same pipeline as Phase 2 so the character
stays identical — only the motion must become much bigger and readable at 90–140 px on screen.

### 3.1 Walk cycle — 8 frames
`Assets/Art/Units/Anim/<unit>_<team>_walk_0.png … _walk_7.png` (overwrite 0–3, add 4–7). A full looping cycle (frame 7 flows into frame 0):
- **knight, archer, golem, imp**: real alternating steps — one foot lifts (at least 6 % of the sprite height) while the other is
  planted, contact / passing / contact poses; body bobs 3–4 % of the height and leans slightly into the step; arms, weapon,
  shield, cape or hood sway in counter-motion. Golem: heavy, slow, shoulders roll. Imp: fast scurry, body low, tail whips.
- **drake** (flying): full wing beat — wings fully up → mid → fully down → mid, body rises and sinks a little, tail follows with delay.

### 3.2 Attack — 6 frames
`Assets/Art/Units/Anim/<unit>_<team>_attack_0.png … _attack_5.png` (overwrite 0–2, add 3–5):
0 anticipation, 1 full wind-up, 2 strike in motion (smear / motion arc allowed), **3 impact (the moment damage is dealt)**,
4 follow-through, 5 recover towards the idle pose.
- **knight**: sword raised high behind the head, then a wide downward slash (arc of 90° or more), shield pulled back.
- **archer**: raises the bow, draws the string fully, releases, bow recoils. Do **not** draw the arrow flying — it is a separate sprite.
- **golem**: both fists rise overhead, then a heavy slam forward/down, body squashes on impact.
- **drake**: neck and head pull back, chest swells, head snaps forward with open mouth and a small flash at the mouth. No fireball in the frame.
- **imp**: quick lunge forward with a claw swipe.
Remember the views: blue = 3/4 back view (attacks go up the screen), red = 3/4 front view (attacks go down the screen).

### 3.3 Death effect — drops of arcane energy
When a unit dies it bursts into drops of energy that fall to the ground (colors from STYLE.md: `#C84BFF` / `#FF77FF`, bright highlight, dark indigo outline):
- `Assets/Art/FX/fx_energy_drop.png` — one glossy teardrop of arcane energy, point **up**, round end down, ~128×128, transparent background.
- `Assets/Art/FX/fx_energy_splash.png` — a small splash seen from the game camera: a short crown of energy with 5–7 tiny droplets flying outward, ~256×256, transparent background.

### 3.4 Tower shot (optional)
- `Assets/Art/FX/fx_crystal_flash.png` — **white** star-shaped flash with soft glow (it is tinted in code and shown on the tower crystal when it fires), ~256×256.

Only deliver a set if all its frames are consistent; skip a set rather than deliver a jittery one. Do not change any other existing file.

## Self-check before writing a marker file
Open each image and verify: correct name/folder, real transparency, no text, consistent style and team colors, arena coordinates respected.
