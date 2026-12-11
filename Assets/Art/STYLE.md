# Arcane Towers — Art V2 Style Guide

## 1. Direction & Identity
- **Genre mood**: Dark heroic fantasy in the spirit of classic stylized painterly RTS games — weighty forged iron, carved dusk stone, beaten antique brass trim, chunky exaggerated armour, oversized pauldrons and weapons, and vivid glowing runes/crystals.
- **100% original**: All silhouettes, armour designs, rune geometry (angular chevrons, faceted diamonds, split runes), architecture, cards, and UI frames are original to Arcane Towers. No characters, factions, emblems, or UI copied from Warcraft/Blizzard, Clash Royale/Supercell, or other games.
- **Dark mood, bright readable picture**: Brooding dusk fantasy without near-black crush or muddy values. High local contrast, strong directional key lighting, and bright emissive runes keep every unit readable at 120–160 px tall on a 1080×1920 screen.

## 2. Palette (Hex)
### Environment (Mid-Values — Never Near-Black)
- Dusk flagstones / lane stone: `#4A5161` (base), `#68738A` (top-left lit bevel), `#313745` (mortar & cracks)
- Cold moss / highland turf: `#48604F` (base), `#627E66` (lit patches), `#324439` (edge shade)
- Arcane river water: `#296B8A` (deep), `#3CAED4` (mid current), `#9EF5FF` (glowing ripples & rune swirls)
- Weathered stone & iron bridge accents: `#6C5540` (warm stone/wood), `#3E4552` (wrought iron)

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

## 3. Lighting, Shading & Post-Processing
- **Key light**: Strong warm ivory-gold key light (`#FFE8C2`) from **top-left (~45°)** carving 3–4 clear value planes (crevice shadow, local midtone, warm lit plane, crisp chipped-edge specular).
- **Rim light**: Saturated team-coloured rim light along the shadow-side contour (cyan `#58CCFF` for player, fiery ember `#FF7A38` for enemy) separating silhouettes from the mid-value arena.
- **Emissive glow**: Crystals, runes, eyes, and magic cores are painted near-white at the core with a rich coloured halo so URP Bloom (`threshold 0.9`, `intensity 0.8`, `scatter 0.6`) picks them up cleanly.
- **Brushwork**: Unified hand-painted stylized technique across units, buildings, arena, cards, UI, and FX — visible brush texture, chipped stone facets, hammered metal wear, and weathered patina.

## 4. Outline, Proportions & Framing
- **Outline**: Dark hand-painted contour (`#1B1E2A` cool slate / `#261E1D` warm umber) with organic varying weight — never uniform black vector strokes.
- **Chunky stylized RTS proportions**: Oversized heads/helms, massive layered pauldrons, chunky gauntlets and weapons, compact short legs; silhouettes bold and unmistakable at gameplay size.
- **Camera & Framing**:
  - 3/4 top-down (~50° tilt) for units, buildings, and arena; transparent PNGs with true alpha, ~4% padding, no baked ground shadows, no text.
  - Units: `512×512`, feet anchored near bottom edge (~4% pad). Player (`blue`) = **3/4 back view**; Enemy (`red`) = **3/4 front view**. All walk (`0..7`) and attack (`0..5`) frames share identical canvas, scale, and feet anchor.
  - Buildings: `tower_*` `420×560` (muzzle crystal at top center ~80% height), `fortress_*` `640×640`, base anchored near bottom edge (~4% pad). Clean architectural cobblestone/curb transitions where paths join building platforms.
  - Cards: `512×512` opaque painterly portraits, dramatic dusk lighting, no text or frames.
  - UI: Dark forged iron & chiselled stone with antique brass trim and rune accents; high contrast for Ukrainian text; exact 9-slice borders preserved.
