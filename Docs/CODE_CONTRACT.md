# Arcane Towers — code contract (shared by all code agents)

Unity **6000.6.7f1**, URP (3D renderer, we draw 2D sprites with an orthographic camera), **new Input System only**
(`activeInputHandler = 1`: never use `UnityEngine.Input`; all pointer input goes through uGUI `EventSystem` interfaces;
keyboard shortcuts via `UnityEngine.InputSystem.Keyboard.current`). UI = uGUI (`com.unity.ugui` 2.6) with **legacy `UnityEngine.UI.Text`** (no TextMeshPro).
No Physics / colliders / NavMesh / Animator controllers / coroutine-heavy magic: plain `Update` loops and small tweens.

General rules
- Namespace `ArcaneTowers` everywhere. One public type per file, file name = type name. Folder given per type below (under `Assets/Scripts/`).
- Serialized fields: `[SerializeField] private` + public read-only property when other classes need it. Names below are binding (an editor builder wires them by name via `SerializedObject`).
- Every class and every non-trivial method gets a short `/// <summary>` **in Ukrainian** (the student must explain the code at a defense). Identifiers in English. Keep code simple and readable; no reflection, no LINQ in per-frame code, no clever generics.
- Do not create `.meta` files, scenes, prefabs or assets — only `.cs`. Do not edit files owned by another agent; if the contract seems wrong, follow it anyway and report the issue in your final message.
- World: 1 unit = 100 px. Camera orthographic size 9.6, portrait 9:16 (10.8 × 19.2 units), origin at screen center, everything at z = 0. Player is at the bottom and attacks **up** (+y), Enemy at the top attacks **down**.
- Sprite draw order: `SpriteRenderer.sortingOrder = Mathf.RoundToInt(-y * 100)` for ground things (+3000 for flying units, +6000 for FX). Arena background = −30000.
- All gameplay code must do nothing while `GameManager.Instance.State != MatchState.Playing` (units/towers/energy/AI freeze).

## Shared types — `Core/GameEnums.cs` (owner: GAMEPLAY agent; this one file may hold all enums + the extension class)
```csharp
public enum Team { Player = 0, Enemy = 1 }
public enum TargetKind { Ground, Air, Building }
[System.Flags] public enum TargetMask { None = 0, Ground = 1, Air = 2, Building = 4 }
public enum CardType { Troop, Spell, Building }
public enum SpellType { Damage, Heal, Freeze }
public enum Lane { Left = 0, Right = 1 }
public enum MatchState { Countdown, Playing, Finished }
public enum MatchResult { None, Victory, Defeat, Draw }      // from the human player's point of view
public enum Difficulty { Easy, Normal, Hard }
public enum SfxId { Click, Error, CardPlay, Spawn, MeleeHit, ArrowShot, TowerShot, FireShot, Explosion, Heal, Freeze,
                    UnitDeath, TowerDestroyed, Victory, Defeat, Draw, LastMinute, Countdown }
public enum VfxId { Explosion, Smoke, Spark, Slash, SpawnCircle, HealCircle, FreezeCircle, IceBlock, Meteor, HitFlash }
public static class GameEnumsExt {
    public static Team Opponent(this Team t);
    public static bool Includes(this TargetMask mask, TargetKind kind);
    public static float Forward(this Team t);   // +1 for Player, -1 for Enemy (direction along y)
}
```

## Data (ScriptableObjects) — `Data/` (owner: GAMEPLAY agent)
All with `[CreateAssetMenu(menuName = "Arcane Towers/...")]`, public fields (plain data containers, public fields are OK here).

`UnitData`: `string id, displayName; float maxHealth, damage, attackInterval, attackRange, detectionRange, buildingDetectionRange (aggro on enemy buildings: 4.5, golem 5.5), moveSpeed, bodyRadius;`
`bool isFlying; TargetMask canTarget; bool isRanged; Sprite projectileSprite; Color projectileTrailColor; float projectileSpeed = 8; SfxId attackSfx;`
`Sprite spritePlayer, spriteEnemy; Sprite[] walkFramesPlayer, walkFramesEnemy, attackFramesPlayer, attackFramesEnemy; float visualHeight = 1.2f;`
`bool hasRebirth; float rebirthDeathDamage = 50, rebirthDeathRadius = 1, rebirthBuildingMultiplier = 0.5f, rebirthEggHealth = 180, rebirthHatchSeconds = 4, rebirthEggVisualHeight = 1.05f; Sprite rebirthEggSpritePlayer, rebirthEggSpriteEnemy;`
plus `public float Dps => damage / attackInterval;` and helpers `Sprite GetSprite(Team)`, `Sprite GetRebirthEggSprite(Team)`, `Sprite[] GetWalkFrames(Team)`, `Sprite[] GetAttackFrames(Team)`.

`PlacedBuildingData` (building cards, `Data/PlacedBuildingData.cs`): `id, displayName, maxHealth, lifetime, damage, attackInterval, attackRange, minRange, canTarget, shotsPerVolley, volleySpreadX, splashRadius, projectileSprite, projectileSpeed, arcHeight (0 = homing), attackSfx, bodyRadius, footprintTiles, visualHeight, muzzleFraction, spritePlayer/Enemy, attackFramesPlayer/Enemy, releaseFrame, rubbleSprite` + `GetSprite(Team)`, `GetAttackFrames(Team)`.

`BuildingData`: `string displayName; float maxHealth, damage, attackInterval, attackRange, bodyRadius; float visualHeight; float muzzleFraction = 0.79f;` (`muzzleFraction` = height of the crystal/muzzle as a fraction of the sprite height from its bottom)
`Sprite spritePlayer, spriteEnemy, spriteRuins, projectilePlayer, projectileEnemy; float projectileSpeed = 9;`

`CardData`: `string id, displayName; [TextArea] string description; Sprite icon; int cost; CardType type; int winsToUnlock;`
building part: `PlacedBuildingData building;` (type `Building`), `bool IsBuilding`.
troop part: `UnitData unit; int spawnCount = 1;`
spell part: `SpellType spellType; float radius; float amount; float duration; float tickInterval = 0.5f; float buildingMultiplier = 1; float castDelay;`
(`amount` = damage for Damage; HP healed per tick for Heal; damage on impact for Freeze. `duration` = zone life for Heal, freeze time for Freeze.)
`public bool IsSpell => type == CardType.Spell;`

`GameConfig`: `float matchDuration = 240; float lastMinuteDuration = 60; int maxEnergy = 10; float startEnergy = 5; float energyPerSecond = 0.5f;`
`float lastMinuteEnergyMultiplier = 2; int deckSize = 6; int handSize = 4; float countdownSeconds = 3; int minTroopCardsInDeck = 4; int minSpellCardsInDeck = 1; float unitDeployTime = 1;`
`CardData[] allCards; CardData[] defaultDeck;` + `public bool IsDeckValid(IList<CardData> deck, out string reasonUkr)`.

## GAMEPLAY agent — world objects
`Core/ArenaLayout.cs` — `MonoBehaviour`, singleton `ArenaLayout.Instance` (set in `Awake`).
Serialized: `float riverY = 0.9f, riverHalfWidth = 0.45f, bridgeHalfWidth = 0.6f; Vector2 arenaMin = (-5.2,-6.5), arenaMax = (5.2,8.5);`
`Transform[] leftLaneWaypoints, rightLaneWaypoints` (ordered from the Player fortress to the Enemy fortress: P_fortress, P_tower, bridge south, bridge north, E_tower, E_fortress);
`Tower playerFortress, playerLeftTower, playerRightTower, enemyFortress, enemyLeftTower, enemyRightTower;`
API: `Tower GetFortress(Team)`, `Tower GetLaneTower(Team, Lane)`, `Tower[] GetBuildings(Team)` (fortress, left, right),
`Vector2[] GetLanePath(Lane lane, Team mover)` (player→enemy order for Player movers, reversed for Enemy movers),
`Lane LaneOf(Vector2 pos)` (x < 0 → Left), `bool IsOnOwnHalf(Vector2 p, Team t)`, `Vector2 ClampToDeployZone(Vector2 p, Team t)` (own half, 0.4 away from the river band, inside arena with 0.3 margin), `Vector2 ClampToArena(Vector2 p)`,
placement grid: `const float TileSize = 0.5f`, `Vector2 SnapToGrid(Vector2 p, int footprintTiles)` (odd footprint → tile centres, even → tile corners; origin (0,0)), `Vector2 SnapToDeployGrid(p, footprintTiles, team)` (clamp + snap + step one tile inward if snapping left the zone), `bool CanPlaceBuilding(Vector2 snappedPos, float radius, Team team)` (no overlap with any `Health.Kind == Building` by radii, not into the river/bridge band);
`Vector2 Steer(Vector2 pos, Vector2 dest, bool flying)` — flying: returns `dest`; ground: if `pos` and `dest` are on the same side of the river and `pos` is not inside the river band → `dest`; otherwise first walk to the entrance of the nearest bridge (bridge x = lane waypoint x, i.e. ±3) on the unit's side, then straight across to the exit on the far side. Ground units must never be inside the river band outside a bridge.

`Units/Health.cs` — on every unit and building.
`void Init(Team team, TargetKind kind, float maxHealth, float radius)`; props `Team, Kind, Radius, Max, Current, IsDead, Invulnerable, Position (Vector2), Normalized`;
`void TakeDamage(float amount, Health source = null)`, `void SetCurrent(float value)`, `void Heal(float amount)`, `void Freeze(float seconds)`, `bool IsFrozen`;
instance events `Action<Health, float> Damaged, Healed; Action<Health> Died;`
static `IReadOnlyList<Health> All` (alive only; registered in `Init`, removed on death/`OnDisable`), static events `Action<Health, float, Health> AnyDamaged` (target, amount actually dealt, source) and `Action<Health> AnyDied`. Clear static list/events on scene load via `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.

`Units/Targeting.cs` — static helpers, distance to a target is **edge distance** = `|a−b| − target.Radius`.
`Health FindNearest(Vector2 from, Team attackerTeam, TargetMask mask, float maxEdgeDistance)`; overload with a separate `buildingMaxEdgeDistance` (building aggro); `Health FindNearestInBand(from, team, mask, minEdge, maxEdge)` (catapult min range); `void GetInRadius(Vector2 center, float radius, List<Health> results)` (all teams/kinds, alive); `float EdgeDistance(Vector2 from, Health target)`.

`Units/Unit.cs` — root of the generic unit prefab; `[RequireComponent]` Health, UnitMovement, UnitCombat, UnitAnimator.
`void Init(UnitData data, Team team, Lane lane)`; `void MarkReborn(float hatchDeployTime = 0.35f)`; props `Data, Team, Lane, Health, IsDeploying, DeployProgress (0..1), IsReborn`. After `Init` the unit *deploys* for `GameConfig.unitDeployTime` seconds: it stands still and does not search/attack, but is already targetable and damageable; the timer runs only while the match is playing (also while frozen). `Update` is the unit brain, exactly the assignment's algorithm:
1) deploying, frozen or match not playing → idle; 2) `target = combat.AcquireTarget()`; 3) target in attack range → stop + `combat.TryAttack(target)`; 4) else if target → `movement.MoveTowards(target.Position)`; 5) no target → `movement.FollowLane()`.
On death: if `Data.hasRebirth && !IsReborn` (Phoenix first death), trigger fire burst (`VfxId.Explosion` + `SfxId.Explosion`, `rebirthDeathDamage` to enemies in `rebirthDeathRadius`, buildings `× rebirthBuildingMultiplier`) and spawn `PhoenixEgg` via `UnitSpawner.Instance.SpawnPhoenixEgg`; otherwise `VfxManager.SpawnUnitDeath` (detached squash + energy drops, `FX/DeathBurst.cs`) + `AudioManager` UnitDeath, then destroy the GameObject immediately. Static `IReadOnlyList<Unit> All`.

`Units/PhoenixEgg.cs` — `[RequireComponent(Health)]`; immobile ground egg (`TargetKind.Ground`, 180 HP, valid target for ground/air attackers and spells, does not attack). Counts down `rebirthHatchSeconds` (4 s) while playing and not frozen (Freeze pauses the hatch timer). If destroyed before hatching, dies normally; if it survives, hatches via `UnitSpawner.Instance.SpawnReborn` into a full-HP reborn Phoenix (`IsReborn = true`, no second egg) with spawn circle + crystal flash VFX. Static `IReadOnlyList<PhoenixEgg> All`.

`Units/UnitMovement.cs` — `Init(Unit)`, `MoveTowards(Vector2 dest)` (uses `ArenaLayout.Steer`), `FollowLane()` (waypoints of its lane in its direction; starts from the first waypoint ahead of the unit; advances when closer than 0.25; never walks back), `Stop()`, `bool IsMoving`, `Vector2 LastDirection`.
Soft separation: units of the same layer (ground with ground, air with air) push each other apart when overlapping (sum of `bodyRadius`); ground units are also pushed out of every non-destroyed building's radius so they flow around towers. Keeps ground units out of the river (see `Steer`). Sets `sortingOrder` each frame.

`Units/UnitCombat.cs` — `Init(Unit)`, `Health AcquireTarget()` (keeps the current target while it is alive and within `max(detectionRange, buildingDetectionRange) * 1.2`; otherwise re-searches at most every 0.2 s with `Targeting.FindNearest(pos, team, data.canTarget, data.detectionRange, data.buildingDetectionRange)`), `bool InAttackRange(Health)` (edge distance ≤ `attackRange`), `void TryAttack(Health)` (cooldown `attackInterval`; first hit after a 0.35 × interval wind-up; melee → damage immediately + `VfxId.Slash` + sfx; ranged → spawn `Projectile`), `Health CurrentTarget`.

`Units/UnitAnimator.cs` — visuals only. Serialized: `SpriteRenderer body, shadow; Transform visualRoot; Transform healthBar;` public `SpriteRenderer Body`.
`Init(Unit)` picks the team sprite, scales `visualRoot` so the sprite is `data.visualHeight` world units tall (pivot is the sprite center; place it so the feet are at the unit position), flying units get a hover offset (+0.7 y, gentle sine bob) with the shadow staying on the ground.
`SetMoving(bool)`, `PlayAttack(Vector2 direction)`, `PlayHit()` (white overlay flash 0.08 s + small scale punch via `FX/HitFlash.cs`), `SetFrozen(bool)` (light-blue tint + no animation), `FaceX(float dx)` (flipX).
If frame arrays exist (≥ 2 frames, any count up to 12, loaded by `BuilderArt`) play them (walk cycle speed scales with `moveSpeed`; the attack impact frame — index 3 of 6, otherwise the middle one — is shown exactly at the strike moment `0.35 × attackInterval`, same as `UnitCombat`); **always** add procedural motion on `visualRoot`: walk = bob + forward lean + slight tilt + squash/stretch; melee attack = lunge toward the target, ranged = recoil; flying units = wing-beat hover; deploy = fade-in + scale 0.6→1 with overshoot over `unitDeployTime`. This procedural animation must look good on its own because frame arrays may be empty.

`Units/Projectile.cs` — prefab root with a `SpriteRenderer`. `void Launch(Sprite sprite, Vector2 from, Health target, float speed, float damage, Health source, float visualSize = 0.5f, Color? trailColor = null)`; adds a short fading `TrailRenderer` when `VfxManager.TrailMaterial` exists; homing, rotates to face its velocity (sprites point right); on reaching the target: `TakeDamage`, `VfxId.Spark`; if the target dies mid-flight it flies to the last known position and disappears.

`Buildings/Tower.cs` — `[RequireComponent(Health)]`. Serialized: `BuildingData data; Team team; bool isFortress; Lane lane; SpriteRenderer body; Transform muzzle; Projectile projectilePrefab; SpriteRenderer chargeGlow, flashRenderer;`
Props `Data, Team, IsFortress, Lane, Health, IsDestroyed`; event `Action<Tower> Destroyed`. `Awake/Start`: init Health (`TargetKind.Building`), set sprite, scale to `data.visualHeight`.
While playing and not frozen/destroyed: shoots the nearest enemy unit (`TargetMask.Ground | Air`) within `attackRange` every `attackInterval` (projectile from `muzzle`, sfx TowerShot). The muzzle is placed at `data.muzzleFraction` of the sprite height; during the last 0.25 s before a shot (only with a target) a team-colored glow grows on it, a flash plays when firing and the body squashes (recoil). Frozen towers neither charge nor fire.
On death: swap to `spriteRuins`, big `VfxId.Explosion` + smoke, `SfxId.TowerDestroyed`, `CameraShake.Shake`, raise `Destroyed`. The GameObject stays (ruins), Health no longer in `Health.All`.

`Buildings/PlacedBuilding.cs` — `[RequireComponent(Health)]`, building cards. `Init(PlacedBuildingData, Team)`; `static IReadOnlyList<PlacedBuilding> All`; `const BaseOffset` (sprite bottom is 0.35 below the position). Health `Kind = Building`, radius `bodyRadius`. Deploys like units (`unitDeployTime`, spawn circle, rising alpha; no attacks, no decay meanwhile). Lifetime: HP drains by `maxHealth / lifetime` per second through `Health.SetCurrent` (not damage in stats), the HP bar (`HealthBar.Refresh`) shows the timer; at the end it dies (`expired`). Attack: every `attackInterval` nearest enemy matching `canTarget` with edge distance in `[minRange, attackRange]`; attack frames play (0.14 s per frame), at `releaseFrame` it fires `shotsPerVolley` shots from the muzzle (`visualHeight * muzzleFraction` above the base, spread `volleySpreadX`): homing `Projectile` or, when `arcHeight > 0`, an `ArcShot`. Frozen: no attacks, decay continues. Death: body hidden, `rubbleSprite` fades out in 2 s, smoke, `SfxId.TowerDestroyed`. `GameManager` still tracks only the 6 arena `Tower`s.
`Buildings/ArcShot.cs` — boulder: parabola (`arcHeight`) to the target position at launch time, rotates along the path, on landing explosion/smoke VFX + `SfxId.Explosion` + small shake + `damage` to enemies in `splashRadius` matching the mask.
`UnitSpawner.SpawnBuilding(CardData, Vector2, Team)` (prefab `Assets/Prefabs/PlacedBuilding.prefab`, serialized `placedBuildingPrefab`).
`PlayerSide`: `Vector2 ResolvePosition(card, worldPos)` (spells: clamp to arena; troops/buildings: snap to the grid by footprint and clamp into the deploy zone), `bool IsPositionValid(card, pos)` (buildings: `CanPlaceBuilding`), `bool TryPlayCard(int, Vector2, out string reasonUkr)` (building refusal reason «Тут не можна будувати»). `AIController` builds the watchtower defensively (threat in a lane → 1.5–2 units in front of its tower) and the catapult offensively (energy ≥ 7, one alive, at the bridge within range of the player tower of that lane).
`DeployInput` additionally has `gridOverlay` (tiled `helper_grid_cell`, one cell = 0.5) and `footprintMarker` (2x2 square under the ghost, red when `CanPlaceBuilding` fails).

`Spells/SpellCaster.cs` — singleton MonoBehaviour. `void Cast(CardData card, Vector2 position, Team caster)`:
- Damage: `VfxId.Meteor` falls for `castDelay`, then explosion VFX scaled to `radius`, `SfxId.Explosion`, shake; every **enemy** Health in radius takes `amount` (buildings `amount * buildingMultiplier`).
- Heal: `VfxId.HealCircle` zone lives `duration`; every `tickInterval` heals each **friendly unit** (not buildings) in radius by `amount`; `SfxId.Heal`.
- Freeze: `VfxId.FreezeCircle`, every enemy unit **and building** in radius: `Freeze(duration)` + `amount` damage (buildings: `amount * buildingMultiplier`); `SfxId.Freeze`; frozen units show `VfxId.IceBlock` for the duration.

`Units/UnitSpawner.cs` — singleton. Serialized `Unit unitPrefab; PhoenixEgg phoenixEggPrefab;`. `List<Unit> Spawn(CardData card, Vector2 position, Team team)`: `spawnCount` units in a small ring around `position` (radius 0.35 when count > 1), lane = `ArenaLayout.LaneOf`, one `VfxId.SpawnCircle` per unit tinted by team (lasts `unitDeployTime`, shrinks and fades under the unit), `SfxId.Spawn`. Also `PhoenixEgg SpawnPhoenixEgg(UnitData, Vector2, Team, Lane)` (clamps onto land outside river band) and `Unit SpawnReborn(UnitData, Vector2, Team, Lane)` (marks `IsReborn`, plays spawn circle + crystal flash).

`FX/VfxManager.cs` — singleton. Serialized sprites: `explosion, smoke, spark, slash, spawnCircle, healCircle, freezeCircle, iceBlock, meteor, softGlow, energyDrop, energySplash, crystalFlash`; `Material trailMaterial`. Static `Material TrailMaterial`, static `SpawnUnitDeath(SpriteRenderer body, float power01)`, static `SpawnCrystalFlash(Vector2 position, float size = 1.6f, Color? tint = null, float duration = 0.35f)` (no-op without a VfxManager).
`void Play(VfxId id, Vector2 position, float size = 1f, Color? tint = null, float duration = -1f, Transform follow = null)` — spawns a temporary `SpriteRenderer` object animated by code (scale/alpha/rotation curves chosen per id; `size` = world diameter; `duration` < 0 → default per id) and destroys it. Meteor: sprite falls from +6 y to the position during `duration`. HitFlash: quick soft-glow pop. Null sprite → silently skip. Small private helper component for the per-object tween is fine (`FX/VfxInstance.cs`).
`FX/CameraShake.cs` — on the camera; static `void Shake(float amplitude = 0.15f, float duration = 0.3f)`.
`FX/AspectEnforcer.cs` — on the camera; keeps a 9:16 viewport (`camera.rect` pillar/letter-box) in any window size.

`UI/HealthBar.cs` (world-space, GAMEPLAY agent) — sits on a small world-space Canvas child of a unit/tower. Serialized: `Image fill; Text label; bool hideWhenFull; Color playerColor, enemyColor;` `void Bind(Health h)` — follows `Normalized`, label shows the integer HP (if `label` != null), hides itself when the owner dies (for towers shows 0).
Unit calls `GetComponentInChildren<HealthBar>()?.Bind(health)` in `Init`; Tower likewise.

## SYSTEMS agent — rules, economy, cards, AI, audio
`Core/MatchSettings.cs` — static: `Difficulty Difficulty = Normal; List<CardData> PlayerDeck` (null → `config.defaultDeck`), `bool IsTutorial`, `bool IsSimulator`. Survives scene loads (plain statics).
`Core/PlayerProfile.cs` — static: `string Nickname` persisted in `PlayerPrefs` (`"player_name"`, default `"Гравець"`, trimmed to `MinLength = 3`..`MaxLength = 14`), `static event Action Changed`, `static string Sanitize(string raw)`. Displayed on the lobby top-bar profile plate, in `ProfilePopupUI`, and in `UIManager` post-match stats.
`Core/PlayerStats.cs` — static on `PlayerPrefs`: `BattlesPlayed, Wins, ThreeStarWins, CurrentStreak, BestStreak`, `void RecordMatch(MatchResult result, int playerStars)` (called once per real match only — never in tutorial or `BalanceSimulator`; defeat/draw resets `CurrentStreak`), `event Action Changed`, plus `CaptureSnapshot()`/`ApplySnapshot(...)` for editor tests.
`Core/CardUnlocks.cs` — static unlock rules based on `CardData.winsToUnlock`: `IsUnlocked(CardData)`, `CountUnlocked(GameConfig)`, `TotalCards(GameConfig)`, `IsDeckUnlocked(IList<CardData>)`, `GetValidUnlockedDeck(GameConfig, IList<CardData>)` (falls back to `defaultDeck` if any card is locked), `GetNewlyUnlocked(GameConfig, int winsBefore, int winsAfter)`, `FormatRequirement(int)`.
`Core/SceneLoader.cs` — static: `string TargetScene`, `float MinDuration`, `void Load(string sceneName, float minDuration = 1.0f)` (routes scene transitions through `"Loading"` scene; direct start in `"Loading"` defaults to `"MainMenu"` with `1.8f` s).
`Core/MatchStats.cs` — plain class: per team `damageDealt, unitsDeployed, spellsCast, energySpent, towersDestroyed`; `Get(Team)` returns a small `TeamStats` class. Filled by GameManager/PlayerSide (subscribe to `Health.AnyDamaged`: damage is credited to `source.Team` when `source != null`).
`Core/EnergySystem.cs` — MonoBehaviour, one per side. `Init(GameConfig)`, `FillToMax()`, `EnsureAtLeast(float)`, `float Current`, `int Max`, `bool CanAfford(int cost)`, `bool TrySpend(int cost)`, event `Action Changed`. In `Update` (only while Playing) adds `config.energyPerSecond * GameManager.Instance.EnergyRateMultiplier * dt`, clamped to max.
`Cards/CardSystem.cs` — MonoBehaviour, one per side. `Init(IList<CardData> deck, int handSize, bool shuffle)`; `IReadOnlyList<CardData> Hand` (size 4), `CardData NextCard` (front of the queue), `IReadOnlyList<CardData> Queue`; `void CycleCard(int handIndex)` — the used card goes to the **end of the queue** and the **first queued card** takes its hand slot; event `Action<int> HandChanged` (slot index).
`Core/PlayerSide.cs` — MonoBehaviour, one per team; the **only** way to play a card (human UI and AI both call it, so both obey the same rules).
Serialized `Team team; EnergySystem energy; CardSystem cards;` props `Team, Energy, Cards`, optional `Func<int, bool> PlaySlotFilter` (null in normal matches; restricts playable slot during tutorial).
`bool CanPlay(int handIndex, out string reasonUkr)` (energy / state / tutorial filter checks), `bool TryPlayCard(int handIndex, Vector2 worldPos)`: checks state + energy; troops: position clamped with `ArenaLayout.ClampToDeployZone(pos, team)`; spells: `ClampToArena`; spends energy, `UnitSpawner.Spawn` or `SpellCaster.Cast`, `CycleCard`, stats, `SfxId.CardPlay`, raises `Action<CardData, Vector2> CardPlayed`.
`Core/GameManager.cs` — singleton. Serialized `GameConfig config; PlayerSide playerSide, enemySide; ArenaLayout arena; AIController ai;`
Props `Config, State, TimeLeft, IsLastMinute, EnergyRateMultiplier (1 or config.lastMinuteEnergyMultiplier), Result, PlayerStars (0–3), NewlyUnlockedCards, IsTutorial, Stats, CountdownLeft, PlayerSide, EnemySide`, `PlayerSide GetSide(Team)`, `int CalculateStars(Team)`.
Events `Action<MatchState> StateChanged; Action LastMinuteStarted; Action<MatchResult> MatchEnded;`
Flow: `Start` → init both sides (normal match: player deck via `CardUnlocks.GetValidUnlockedDeck`, shuffled; enemy deck: `config.defaultDeck` on Easy, otherwise a random valid deck from `config.allCards`; tutorial: fixed hand `knight, archer, meteor, drake`, full energy, no countdown, paused timer, AI off, player buildings invulnerable). Normal match: Countdown (`config.countdownSeconds`, `SfxId.Countdown` each second) → Playing. Timer counts down; at `lastMinuteDuration` left → `LastMinuteStarted` + `SfxId.LastMinute` + `AudioManager.SetIntense(true)`.
End: a fortress `Destroyed` → immediate end (owner loses). Time out → more **destroyed enemy buildings** wins; tie → higher **total remaining HP of own buildings** wins; tie → Draw. Computes `PlayerStars` (3 on enemy fortress destruction, else destroyed enemy lane towers 0–2); in real matches (`!IsTutorial && !IsSimulator`) calls `PlayerStats.RecordMatch` and populates `NewlyUnlockedCards`. Then state Finished, sfx Victory/Defeat/Draw, `MatchEnded`.
`void Restart()` (reload `"Arena"` via `SceneLoader`), `void RestartImmediate()` (direct synchronous reload for `BalanceSimulator`), `void LoadMenu()` (load `"MainMenu"` via `SceneLoader`), `void StartMatchScene()` static helper (load `"Arena"` via `SceneLoader`).
`AI/AIController.cs` — Serialized `PlayerSide side;` + per-difficulty tunables in a small `[Serializable] class AiProfile { float thinkInterval; float scoreNoise; bool useScoring; float minScoreToAct; }` (`easy, normal, hard`). Uses `MatchSettings.Difficulty`.
Every `thinkInterval` seconds (while Playing): **Easy / `useScoring == false`** = basic AI from the assignment: random affordable card, random lane, troop near its own tower or bridge, damage spell on a random player unit if any.
**Scoring AI**: enumerate candidate actions = each affordable hand card × a few candidate positions; compute a score; add random noise; play the best one if its score ≥ `minScoreToAct`, otherwise wait (this is how it saves energy). Scoring ideas (keep each as a small, named, commented method):
defend — lane threat = sum of `Dps` (+ HP/20) of player units on the AI half of a lane; troops that can target the threat's kind get a big bonus when placed between the threat and the AI tower; air threat needs a unit with `TargetMask.Air`;
attack the weaker lane — bonus for the lane whose player tower has less HP (or is destroyed);
save energy — when there is no threat, cheap actions are penalised while energy < 7, and anything is boosted at energy ≥ 9 (never sit at full energy);
push building — bonus for placing a support troop behind an own tank already walking in that lane; the Building-only tank is preferred when energy ≥ 8;
spells — Damage: best cluster center among player units, score ∝ total damage that would be dealt (needs ≥ 2 units or one unit with HP ≤ amount and cost ≥ 3); Heal: ∝ missing HP of own units in the radius (needs ≥ 2 damaged units or a tank below 60 %); Freeze: when ≥ 2 player units threaten an AI tower or when an own unit is attacking a player tower (freeze that tower).
Expose `string LastDecisionDebug` (one line: chosen card, lane, score) for debugging.
`Audio/AudioManager.cs` — singleton (per scene). Serialized `[Serializable] class SfxEntry { SfxId id; AudioClip[] clips; float volume = 1; }`, `SfxEntry[] sfx; AudioClip music; AudioClip musicIntense; float musicVolume = 0.45f; float sfxVolume = 1f;`
`static void Play(SfxId id, float pitchVariation = 0.06f)` (safe no-op when no instance/clip; limits the same id to one start per 0.04 s), `void SetIntense(bool)` — crossfades (1 s) to `musicIntense` if assigned, otherwise raises music pitch to 1.12. Creates its own AudioSources in `Awake` (2 looping music sources + a small pool of 8 SFX sources).

## UI agent — screens and input (`UI/`)
`LoadingScreen` (scene `"Loading"`) — Serialized: `Image progressFill; Text progressText; Text tipText;` starts async `SceneManager.LoadSceneAsync(SceneLoader.TargetScene)` with `allowSceneActivation = false`, smoothly interpolates the progress bar over at least `SceneLoader.MinDuration`, displays percentage and a random Ukrainian gameplay tip, then activates the target scene.
`UIManager` (Arena HUD) — Serialized: `GameObject timerPill; Text timerText; Image energyFill; Text energyText; Image[] energyPips (10); CardView[] cardViews (4); Image nextCardIcon; Text nextCardCost;`
`GameObject lastMinuteBanner; Text countdownText; Text messageText;` (short feedback like "Недостатньо енергії")
`GameObject resultPanel; Image resultTitle; Sprite[] resultTitleSprites (3); Text resultSubtitle; Image[] resultStars (3); Sprite starOnSprite, starOffSprite; Text resultUnlockText; Text resultStats; Button restartButton; Button menuButton; DeployInput deployInput;`
Reads everything from `GameManager.Instance` and `GameManager.Instance.PlayerSide`. Hides `timerPill` and suppresses `resultPanel` during tutorial. Timer `m:ss`, turns red and pulses in the last minute; the banner "×2 ЕНЕРГІЯ" pops on `LastMinuteStarted`; countdown "3, 2, 1, БІЙ!"; result title `VICTORY` / `DEFEAT` / `DRAW` with Ukrainian subtitle, 3 star icons (earned lit), newly unlocked card notice (`«Нова карта: ...!»`), and stats of both sides (`PlayerProfile.Nickname — Ворог`, destroyed towers, damage, units, spells, energy spent) from `MatchStats`. Buttons call `GameManager.Restart()` / `LoadMenu()` with `SfxId.Click`. Keyboard: `1`–`4` select a card, `Esc` deselects, `R` restarts after the match.
`TutorialDirector` (scene `"Arena"`) — active only when `MatchSettings.IsTutorial == true`. Static `IsTutorialDone` / `SetTutorialDone(bool)` backed by `PlayerPrefs` `"tutorial_done"`. Drives the 6-step scripted tutorial (4-panel spotlight dim, golden highlight frame, bouncing arrow, arena target ring, hint panel with «Далі», always-visible «Пропустити навчання», and «Навчання пройдено!» popup with «В МЕНЮ»). Never modifies `PlayerStats`.
`CardView` — one hand slot. Serialized: `Image icon; Image frame; Text costText; Text nameText; Image dimOverlay; Image energyProgress (radial/vertical fill showing how close the player is to affording it); GameObject selectedHighlight;`
`void Bind(UIManager owner, int slotIndex)`, `void Show(CardData card)` (with a small pop animation when the card changes), `void SetAffordable(bool, float progress01)`, `void SetSelected(bool)`, `void Shake()` (on refusal).
Implements `IPointerClickHandler` (select / deselect) and `IBeginDragHandler, IDragHandler, IEndDragHandler` (drag the card onto the arena to play it at the release point).
`DeployInput` — full-screen transparent raycast target under the HUD widgets (implements `IPointerClickHandler, IPointerMoveHandler` or polls the pointer through event data). Serialized: `Camera worldCamera; SpriteRenderer deployZoneHighlight; SpriteRenderer spellRadiusPreview; SpriteRenderer ghost;`
State: `int SelectedSlot` (−1 = none). `void Select(int slot)`, `void Deselect()`, `void PlayAt(int slot, Vector2 screenPos)`. When a card is selected: troop → show `deployZoneHighlight` (own half) and a ghost sprite of the unit following the pointer (clamped to the deploy zone); spell → show a circle of the spell radius following the pointer. Click on the arena → `PlayerSide.TryPlayCard`; on failure show the reason via `UIManager.ShowMessage`, `SfxId.Error`, shake the card. Screen → world: `worldCamera.ScreenToWorldPoint`.
`MainMenu` (scene `"MainMenu"`, tabbed lobby v2) — Serialized: `GameConfig config; GameObject battlePage; GameObject cardsPage; Button cardsTabButton; Button battleTabButton; GameObject cardsTabSelected; GameObject battleTabSelected; RectTransform cardsTabContent; RectTransform battleTabContent; Text cardsTabLabel; Text battleTabLabel; Button playButton; Text playHintText; Text difficultyLabel; DeckBuilderUI deckBuilder; Button profileButton; Text profileNameText; Button settingsButton; ProfilePopupUI profilePopup; GameObject settingsPanel; Button[] difficultyButtons (3); Button howToButton; Button tutorialButton; Button quitButton; Button settingsCloseButton; GameObject howToPanel; Button howToCloseButton;`
Opens on the "БІЙ" tab; switches between "КАРТИ" and "БІЙ" via bottom tab bar. Clicking the top-left profile plate opens `ProfilePopupUI`. Settings popup holds difficulty buttons (Легко / Нормально / Важко), `VolumeSettingsUI`, «ЯК ГРАТИ», «НАВЧАННЯ» (replays tutorial), «ВИХІД З ГРИ», and Close button. On first launch (`!TutorialDirector.IsTutorialDone`), «В БІЙ» launches the tutorial; afterwards it starts a normal match via `GameManager.StartMatchScene()`.
`ProfilePopupUI` (scene `"MainMenu"`) — modal profile window: avatar, nickname display + pencil button → inline `InputField` + «ЗБЕРЕГТИ» button (3–14 char validation, error text, Enter saves, Escape cancels via new Input System) and «ARCANE STATS» 2×2 tile grid (unlocked cards `N / 10`, wins + `з N боїв`, 3-star wins, best streak). Refreshes on open and on `PlayerStats.Changed` / `PlayerProfile.Changed`.
`DeckBuilderUI` — Serialized: `GameConfig config; Transform gridRoot; DeckCardToggle cardTogglePrefab; Text statusText; Button confirmButton` (optional; `null` in Cards tab). Builds one toggle per `config.allCards` (10 cards; building cards count with troops for the deck minimum), applies lock states from `CardUnlocks` (greyed + lock icon + requirement, non-selectable; falls back to `config.defaultDeck` if saved deck contains a locked card), validates with `config.IsDeckValid`, auto-saves valid selections to `MatchSettings.PlayerDeck`, and refreshes on `PlayerStats.Changed`.
`DeckCardToggle` — Serialized: `Image icon; Text nameText; Text costText; Text descriptionText; GameObject selectedMark; GameObject lockedOverlay; Text lockedText; Button button;` `void Setup(CardData card, bool selected, System.Action<DeckCardToggle> onClick)`, `void SetLocked(bool isLocked, string requirementText)`, `CardData Card`, `bool Selected { get; set; }`, `bool Locked`.

## Cross-agent call list (so signatures match)
`AudioManager.Play(SfxId id, float pitchVariation = 0.06f)` static · `VfxManager.Instance.Play(...)` · `CameraShake.Shake(...)` static · `UnitSpawner.Instance.Spawn(card, pos, team)` · `SpellCaster.Instance.Cast(card, pos, team)` ·
`GameManager.Instance.State / .EnergyRateMultiplier / .Config / .PlayerSide / .EnemySide / .Stats` · `ArenaLayout.Instance.*` · `Health.All`, `Unit.All` · `Tower.Destroyed`.
Singletons: `public static X Instance { get; private set; }` assigned in `Awake`; always null-check `Instance` of **other** singletons before use (VFX/Audio may be absent in a test scene).
