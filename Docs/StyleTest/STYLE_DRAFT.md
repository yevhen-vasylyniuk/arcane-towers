# Arcane Towers — Art V2 Style Guide (Draft)

## 1. Direction & Identity
- **Genre mood**: Dark heroic fantasy in the spirit of classic stylized painterly RTS games — weighty forged iron, weathered stone, antique brass trim, chunky exaggerated armour, oversized pauldrons and weapons, and vivid glowing runes/crystals.
- **100% original**: All silhouettes, armour shapes, rune geometry (angular arcane chevrons, faceted diamonds, split runes), towers, and UI frames are original to Arcane Towers. No characters, factions, crests, or UI motifs copied from Warcraft/Blizzard, Clash Royale/Supercell, or other games.
- **Dark mood, bright readable picture**: The atmosphere is brooding dusk fantasy, never muddy or near-black. High local contrast, strong directional key lighting, and bright emissive runes keep every unit readable at 120–140 px tall on a 1080×1920 screen.

## 2. Palette (Hex)
### Environment (Mid-Values — Never Near-Black)
- Dusk flagstones / lane stone: `#4A5161` (base), `#68738A` (top-left lit bevel), `#313745` (mortar & cracks)
- Cold moss / highland turf: `#48604F` (base), `#627E66` (lit patches), `#324439` (edge shade)
- Arcane river water: `#296B8A` (deep), `#3CAED4` (mid current), `#9EF5FF` (glowing foam & ripples)
- Weathered stone & timber bridge accents: `#6C5540` (warm stone/wood), `#3E4552` (iron bands)

### Armour, Stone & Metals
- Forged dark iron / steel: `#3D4452` (base), `#5E6A7E` (lit plane), `#99A9BF` (chipped edge glint), `#212632` (recess)
- Aged brass / antique bronze trim: `#8C6634` (base), `#CC9D4B` (warm highlight), `#F3D58E` (specular), `#4D3418` (patina)
- Fortress & tower masonry: `#484F5E` (base), `#6D778C` (lit facet), `#292E3A` (deep bevel)

### Team Colours & Emissive Magic (Brightest, Most Saturated Elements)
- **Player (Azure / Frost-Arcane)**:
  - Team cloth & enamelled plates: `#1D6FD8` (shadow) → `#2FA8FF` (core) → `#6BCBFF` (lit highlight)
  - Glowing runes / crystals / eyes: `#F2FFFF` (near-white core) → `#7FF6FF` (inner glow) → `#2FA8FF` (outer halo)
- **Enemy (Crimson / Ember-Arcane)**:
  - Team cloth & enamelled plates: `#981B1E` (shadow) → `#E0302E` (core) → `#F55D4A` (lit highlight)
  - Glowing runes / crystals / eyes: `#FFF6E8` (near-white core) → `#FF8A3D` (inner glow) → `#E0302E` (outer halo)
- **Neutral UI Arcane Energy**: `#B84DFF` (core violet) → `#F2C2FF` (bright core)

## 3. Lighting & Shading Rules
- **Key light**: Strong warm ivory-gold key light (`#FFE8C2`) from **top-left (~45°)** giving clear 3–4 value planes (deep crevice shadow, local midtone, warm lit plane, crisp chipped-edge highlight).
- **Rim light**: Coloured rim light along the shadow-side contour (cyan `#58CCFF` for blue team, fiery amber `#FF7A38` for red team) so silhouettes pop sharply against mid-value stone and moss.
- **Emissive glow**: All crystals, engraved runes, eyes, and magic cores are painted near-white at the center surrounded by a saturated team-coloured halo ready for URP Bloom.
- **Brushwork**: Unified hand-painted stylized technique across units, buildings, arena, cards, and UI — visible painterly brush strokes, chipped stone facets, hammered metal scratches, and weathered patina on large surfaces.

## 4. Outline & Proportions
- **Outline**: Dark hand-painted contour (`#1B1E2A` cool slate / `#261E1D` warm umber) with organic varying weight — never flat uniform black vector lines.
- **Chunky RTS proportions**: Oversized layered pauldrons, broad heroic chest/shoulders, chunky gauntlets and heavy weapons, compact sturdy legs; readable silhouette at 120–140 px tall.
- **Camera & Framing**:
  - Consistent **3/4 top-down (~50° tilt)** for units, buildings, and arena.
  - Units: `512×512` transparent PNG, feet near bottom edge (~4% padding), **no baked ground shadows**. Player (`blue`) = **3/4 back view** advancing up-lane; Enemy (`red`) = **3/4 front view** advancing down-lane.
  - Buildings: `tower_*` `420×560`, `fortress_*` `640×640`, transparent PNG, stone base near bottom edge (~4% padding), glowing crystal centered at the top (~79% height from bottom on towers for projectile muzzle alignment).
  - Cards: `512×512` opaque painterly portraits, dramatic lighting, no text or frames.
