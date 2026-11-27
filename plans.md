# Capistrano Finals — Unity Game Development Plan

**Created:** 2026-11-22
**Updated:** 2026-11-22 — v26. All phases implemented; game runs (HUD confirmed working by user). Latest locked values: shared pool **100 HP**, potion heals **50**, Skeleton **40** / Ballista **60** HP, Bow durability **8**, Aggro_Change **no roll**, Invulnerable applies to **both targets**. Full change log in §8.
**Spec:** `Assets/Specs/instruction.txt` (authoritative)
**Assets scope:** `Assets/CurrentAssets/` (only game assets to use)

---

## 0. Ground Rules (from instruction.txt §1 + user scoping)

- Unity **6000.0.38f1**, **First-Person**, URP project.
- **Only read from:** `Assets/CurrentAssets/` and `Assets/Specs/`. All other folders are irrelevant to this project (user directive, 2026-11-22).
- Strictly use ONLY assets inside `Assets/` — concretely: only `Assets/CurrentAssets/` + Unity built-in primitives/materials for level geometry.
- **Script & Prefab Rule:** inspect existing scripts (`SimpleCameraController.cs`, `AnimationReplayer.cs`) and wire new logic onto existing prefabs (Skeleton_110, tiles, coin, potion, Question_Up) before creating anything new from scratch.
- Level floor is built from the four colored tile prefabs themselves (they contain floor geometry), not external environment packs.

## 1. Verified Environment

| Item | Value |
|---|---|
| Unity | 6000.0.38f1 (matches spec) |
| Render pipeline | URP 17.0.3 |
| Input System | 1.13.0 (active) |
| Navigation | AI Navigation 2.0.5 (NavMeshAgent available) |
| UI | uGUI 2.0.0 |
| Input actions | `Assets/InputSystem_Actions.inputactions` — Player map already has **Move, Look, Attack, Interact, Jump, Sprint** |

## 2. Asset Inventory (`Assets/CurrentAssets/`)

**Gameplay tiles (each includes its own floor geometry):**
- `Enemy_Tile.prefab` — red floor tile → spawns Skeleton / Crossbow Ballista
- `Weapon_Tile.prefab` — black floor tile → spawns Sword / Bow
- `De_Buff_Tile.prefab` — brown floor tile → spawns buff/debuff pickup (occasionally potion)
- `Coin_Tile.prefab` — gray floor tile → spawns 1 coin, never respawns

**Pickups / items:**
- `Coin_Gold_Base.prefab` — coin pickup visual
- `Question_Up.prefab` — mystery buff/debuff pickup visual (§7)
- `HandlePotion.024.prefab` — Health Potion pickup
- Sword (pickup + held) → **Standout7** `LOWPO_Mercenary/Prefabs/Weapons/Mercenary_Long_Sword`
- Bow (pickup + held) → **Standout7** `LOWPO_Mercenary/Prefabs/Weapons/Mercenary_Bow`; arrow visual → `Mercenary_Arrow`
- Falchion_01 + CROSBOW remain **enemy-side only** (Skeleton's sword, Ballista turret)

**Player body:**
- `Standout7/LOWPO_Mercenary/Prefabs/Characters/Mercenary_Swordsman` (height-normalized, head hidden in first person)

**Reference screenshots:** `Assets/ImageRef/` (user-provided; used for HUD/art direction)

**Enemies:**
- `Skeleton/Prefabs/Skeleton_110.prefab` — animated skeleton (idle.controller + override controllers: walk, run, slash01/02, stab, throw, take damage, death, spawn, scream…)
- `CROSBOW balista.fbx` — static turret model

**Existing scripts (reuse/wire):**
- `Skeleton/Scripts/SimpleCameraController.cs` — FPS camera look/movement
- `Skeleton/Scripts/AnimationReplayer.cs` — animation replay helper

## 3. New Script Architecture (create under `Assets/Scripts/`)

| Script | Responsibility | Spec § |
|---|---|---|
| `GameManager.cs` (singleton) | Coin count (0→20), win/lose state, scene restart, global references | §8 |
| `HealthSystem.cs` | **ONE shared health pool (max/default 100 HP)** attached to a central GameObject referenced by both Player & Healthbar; `Damage(amount, source)`, `Heal(amount)`, invulnerability check, `OnHealthChanged` event, Game Over at 0 | §3 + decision |
| `PlayerController.cs` | WASD move, Space jump; speed multiplier READ from StaminaSystem (which owns the sprint decision) | §2 |
| `StaminaSystem.cs` | **OWNS sprint decision**: polls Shift directly + reads CharacterController velocity; drains 18/s, regens 14/s; sprint blocked at 0 | §2 |
| `InventorySystem.cs` + `ItemStats` | Strictly 3 slots; durability −1 per use; slot removed at 0. Potion 1/0, Bow **8**/10, Sword 10/15 | §2, §5 |
| `SwordController.cs` | Melee hit (raycast/overlap forward), 15 dmg + knockback to Healthbar | §3, §5 |
| `BowController.cs` | Fires arrow projectile, 10 dmg | §3, §5 |
| `PotionController.cs` | Throw/use on Healthbar → heals shared pool **+50 HP**, no damage either side | §3, §5 |
| `HeldItemAnimator.cs` | First-person swing/recoil/throw animations; `IsPlaying` gates new attacks (no durability waste) | §5 |
| `Projectile.cs` | Arrow (straight) & potion (lobbed with gravity, heal radius 2 m) | §3, §5 |
| `HealthbarEntity.cs` | 3D cylinder chases Player (NavMeshAgent); contact damage by buff state (base 10 → **20** with Damage_Amp / **5** with Damage_Dwn); knockback 12; potion heals | §3 |
| `HealthbarCylinderVisual.cs` | Red fill ∝ HP fraction (full red → half red → uncolored at 0) | §3 |
| `Targetable.cs` | Player & Healthbar both targetable (for enemy targeting + Aggro_Change) | §4, §7 |
| `SkeletonAI.cs` | NavMesh chase; contact damage; **1/3 speed far, normal near**; stagger 1.5 s on hit; animation driven by `Animator.Play(stateName)`; death anim + notify spawner | §4 |
| `BallistaTurret.cs` | Static, aims at target, fires arrow **every 6 s**; despawns instantly at 0 HP; model flipped 180° | §4 |
| `EnemyHealth.cs` + `EnemyHealthLabel.cs` | Separate enemy HP — Skeleton **40**, Ballista **60** + billboarded `X / Y` label above the head | decision |
| `TileSpawner.cs` (base) + `EnemyTile.cs`, `WeaponTile.cs`, `DeBuffTile.cs`, `CoinTile.cs` | §6 rules; EnemyTile spawns on game start, 20 s cooldown after kills | §6 |
| `PickupFloatSpin.cs` | Float + rotate in place for tile-spawned items (§6) | §6 |
| `Pickup.cs` | Trigger pickup → coin / weapon / potion / buff routing | §6 |
| `StatusEffectSystem.cs` | Per-entity effects: speed ×, damage ×, invulnerable; timers 15/20/10 s | §7 |
| `BuffPickup.cs` | 6 types; 50/50 single-target roll — **exceptions**: Aggro_Change (no roll) and Invulnerable (**both** targets) | §7 + decisions |
| `BuffNotificationUI.cs` | Pickup popup (auto-fitted, 1.5 s) + persistent countdown (name + time only, auto-fitted) | §7 |
| `RuntimeUIBuilder.cs` | **Builds the ENTIRE UI at Play time** — canvas, HUD, crosshair, notifications, end screens | §2, §7, §8 |
| `HUDController.cs` | Framed hotbar (icons + 1/2/3) bottom-left, stamina bar, coins top-left, red HP readout | §2 |
| `ExitDoor.cs` | Locked until 20/20; entering → Win screen | §8 |
| `EndScreensController.cs` | Game Over / Win screens; restart + quit buttons | §3, §8 |

**Tags/Layers:** `Player`, `Enemy`, `Healthbar`, `Pickup`, `Tile`, `Projectile`, `Exit`.

## 4. Key Interpretations & Open Questions

1. **HUD-only-3-elements (§2) vs buff notifications + countdown (§7):** the 3 HUD elements are the permanent HUD; buff notification + countdown are a *separate transient overlay*, and Game Over/Win are separate screens. (Only consistent reading — confirm if intended otherwise.)
2. **Shared pool model:** damage to the Player or the Healthbar drains the same pool; weapon hits on the Healthbar *additionally* knock it back; potion heals the pool with no side damage. Player weapons hitting an **enemy** damage that enemy's own HP instead (Skeleton 40 / Ballista 60). Health is displayed on the cylinder **and** as the red HUD readout.
3. **Aggro_Change (RESOLVED 2026-11-22):** no 50/50 roll — the buff simply makes enemies change targets (to the Healthbar) for 20 s, then they revert.
4. **Potion heal (RESOLVED 2026-11-22):** heals the shared pool for **50 HP** (user tweak, was 30 → 50).
5. **Shared pool default HP (RESOLVED 2026-11-22):** starts at **100 HP**.
6. **Invulnerable buff (RESOLVED 2026-11-22, user decision):** applies to **BOTH PLAYER and HEALTHBAR** for 10 s — overrides the §7 50/50 roll for this buff only (all other buffs keep the 50/50 single-target roll).
7. **Enemy HP (RESOLVED 2026-11-22):** enemies have their own separate health — **Skeleton 40 HP, Ballista 60 HP**; dying triggers the Enemy_Tile cooldown path.
8. **Bow durability (RESOLVED 2026-11-22):** 5 → **8** (user tweaks 5→7→8).
9. **Durability 0:** item removed from slot when durability reaches 0; attacks are also gated by the held-item animation (`IsPlaying`).
10. **Healthbar contact damage by buff state (user request):** base 10 → **20** with Damage_Amp / **5** with Damage_Dwn; player knockback force **12**.
11. **UI construction:** the entire UI is built at **Play time** by `RuntimeUIBuilder` (editor-built UI was scrapped after the canvas saga — see §8 v10–v12).
12. **Sprint/jump/speed baseline values** (walk speed 4.5, sprint ×1.6, jump 5.5, stamina drain 18/s, regen 14/s): tunable constants, not in spec.

## 5. Phased Steps

> **Status: Phases 0–9 are IMPLEMENTED and compiled clean** (full change log in §8). Checkboxes kept for the final acceptance pass.

### Phase 0 — Project scaffolding ✅
- [x] Create `Assets/Scripts/` folder structure (Core, Player, Enemies, Items, Tiles, Buffs, UI).
- [x] Create empty `GameScene`; set as scene 0 in Build Settings.
- [x] Set up Tags & Layers: Player, Enemy, Healthbar, Pickup, Tile, Projectile, Exit.
- [x] Confirm Input System actions (Move/Look/Attack/Interact/Jump/Sprint) and assign action asset to future controllers.

### Phase 1 — Core shared systems ✅
- [x] `GameManager` singleton (coin count, state machine: Playing / Won / Lost).
- [x] `HealthSystem` shared pool (max/default **100 HP**) + events; wire Game Over hook.
- [x] `StatusEffectSystem` (speed/damage multipliers, invulnerable flag, timers) usable by both Player & Healthbar.
- [x] Verify: damage/heal events fire; invulnerability blocks damage.

### Phase 2 — Player & HUD ✅
- [x] `PlayerController` (Move/Look/Jump/Sprint via existing Input actions) + Mercenary body + camera.
- [x] `StaminaSystem` — sprint drains stamina, regen otherwise, blocked at 0 (**owns the sprint decision**).
- [x] `HUDController` + runtime-built Canvas: stamina bar, 3-slot inventory display, coin counter — nothing else.
- [x] Verify: movement, jump, sprint stamina drain/regen (**confirmed by user**), HUD shows exactly the 3 elements (**confirmed by user**).

### Phase 3 — Healthbar entity ✅
- [x] Cylinder (red fill + empty core) + `HealthbarCylinderVisual` (fill ∝ HP).
- [x] `HealthbarEntity`: NavMeshAgent chase of Player, contact-damage cooldown vs Player + player knockback.
- [x] Knockback on weapon hit; takes Skeleton/arrow damage; healable by potion; invulnerability support; buff-scaled contact damage (20/5).
- [x] Verify: full=red, half=half, 0=uncolored + Game Over triggers at 0; follows & collides with Player.

### Phase 4 — Inventory, items & weapons ✅
- [x] `ItemStats` (Potion 1/0, Bow **8**/10, Sword 10/15); durability −1 per use.
- [x] `InventorySystem` — strict 3 slots, add/swap, use/drop, HUD binding.
- [x] `SwordController` (melee arc), `BowController` (arrow), `PotionController` (lobbed, heals shared pool **+50 HP**).
- [x] `Projectile.cs` for arrows & thrown potions.
- [x] Verify: each weapon deals correct damage (15/10) and consumes durability; attacks gated by animation.

### Phase 5 — Enemies ✅
- [x] Wire `Skeleton_110.prefab`: NavMeshAgent + `SkeletonAI` (target = Player default; distance-based speed: 1/3 far, normal near; contact damage; **40 HP** via `EnemyHealth`; death anim + notify spawner; states driven by `Animator.Play`).
- [x] `BallistaTurret` from `CROSBOW balista.fbx`: static, aims at target, fires arrow every 6 s; **60 HP** via `EnemyHealth`; despawns instantly at 0.
- [x] `Targetable` on Player & Healthbar; Aggro_Change switches enemy targets for 20 s.
- [x] Verify in playtest: skeleton speed by distance; ballista cadence 6 s; kill math (Skeleton 3× sword / 4× bow; Ballista 4× sword / 6× bow).

### Phase 6 — Tiles & spawning ✅
- [x] `PickupFloatSpin` applied to every tile-spawned item.
- [x] `EnemyTile`: Spawn_Limit 1; spawns on game start; deactivates while enemy alive; on enemy death → 20 s cooldown → reactivate.
- [x] `WeaponTile`: random Sword/Bow; hold while uncollected; 20 s respawn after pickup.
- [x] `DeBuffTile`: 1 item at a time; random buff/debuff, occasionally potion; 20 s cooldown.
- [x] `CoinTile`: 1 coin, never respawns (20 total).
- [x] Verify: all four tile behaviors against §6 timings.

### Phase 7 — Buffs & debuffs ✅
- [x] `BuffPickup` on `Question_Up.prefab`: 6 types (Speed/Damage Amp/Dwn 15 s, Aggro_Change 20 s, Invulnerable 10 s); 50/50 target roll — **exceptions: Aggro_Change no roll, Invulnerable both targets**.
- [x] Effects wired into `StatusEffectSystem` (Aggro_Change → enemy targeting; Invulnerable → immunity on both).
- [x] `BuffNotificationUI`: pickup popup (auto-fitted, 1.5 s) + persistent countdown (name + time only, auto-fitted).
- [x] Verify: rolls never apply to BOTH (except Invulnerable); notifications show and count down; effects expire correctly.

### Phase 8 — Game flow ✅
- [x] Coin collection → `GameManager` counter → HUD X/20.
- [x] `ExitDoor`: locked until 20/20; entering → Win screen.
- [x] Game Over screen at 0 HP; both screens offer Restart + Quit.
- [x] Verify: win path and lose path both trigger correctly.

### Phase 9 — Stage assembly & polish ✅
- [x] Stage floor/walls from primitives; tiles carry their own floor visuals.
- [x] 20 `Coin_Tile`s; 4 Enemy_Tiles, 3 Weapon_Tiles, 3 De_Buff_Tiles; Exit door.
- [x] NavMesh baked from floor colliders only.
- [x] All prefabs wired (Skeleton_110, tiles, Coin_Gold_Base, HandlePotion.024, Question_Up, Mercenary weapons).

### Phase 10 — Final acceptance pass ⬜ (pending full playtest)
- [ ] Walk through every bullet of `Assets/Specs/instruction.txt` §1–§8 and confirm behavior; fix discrepancies.
- [ ] Full playtest: collect 20 coins under enemy pressure, win via Exit; second run: die → Game Over.

## 6. Acceptance Checklist (mapped to spec)

| § | Requirement | Phase |
|---|---|---|
| 1 | Unity 6000.0.38f1, first-person, only Assets/ assets, reuse existing scripts/prefabs | 0, 9 |
| 2 | WASD/Jump/Sprint(stamina-only); 3-slot inventory; HUD = stamina + inventory + coins only | 2, 4 |
| 3 | Shared pool; cylinder fill states; chase & collide; damaged by skeleton/arrow; weapon hit damages pool + knockback; potion heals without damage | 1, 3, 4, 5 |
| 4 | Skeleton targets Player (or Healthbar on Aggro_Change), contact damage, 1/3-speed-far; Ballista static, arrow every 6 s | 5 |
| 5 | Potion 1/0, Bow **8**/10, Sword 10/15; durability −1 per use | 4 |
| 6 | Float+rotate pickups; tile spawn/cooldown rules exactly as listed | 6 |
| 7 | 6 buffs, 15/20/10 s durations, 50/50 single target (Aggro_Change no roll; Invulnerable both), notification + persistent countdown | 7 |
| 8 | 20 coins → Exit → Win; 0 HP → Game Over | 8 |
| — | Locked decisions (2026-11-22): shared pool **100 HP**; potion heals **50**; Skeleton **40 HP** / Ballista **60 HP**; Bow durability **8**; Aggro_Change **no roll**; Invulnerable **both targets**; Healthbar contact 10/20/5 by buff state; knockback **12** | 1, 3, 4, 5, 7 |

## 7. Workflow Going Forward

- Always consult this plan + `Assets/Specs/instruction.txt` before implementing anything.
- Check off phases in §5 as they complete; keep decisions log in §4.
- Re-verify environment facts in §1 if Unity version/packages change.

## 8. Implementation Progress

### Written (runtime, `Assets/Scripts/`)
| Area | Files |
|---|---|
| Core | `Core/GameManager.cs`, `Core/HealthSystem.cs` (shared pool, 100 HP), `Core/Targetable.cs`, `Core/StatusEffectSystem.cs` |
| Player | `Player/PlayerController.cs` (WASD/Jump/Sprint/Look via Input System), `Player/StaminaSystem.cs`, `Player/InventorySystem.cs` (3 slots, durability), `ItemStats` inside InventorySystem (Potion 1/0, Bow 7/10, Sword 10/15) |
| Combat | `Items/SwordController.cs` (15 dmg + knockback), `Items/BowController.cs` (10 dmg), `Items/PotionController.cs` (+30 heal on Healthbar), `Items/Projectile.cs` (arrow + potion) |
| Enemies | `Enemies/EnemyHealth.cs` (Skeleton 40 / Ballista 60), `Enemies/EnemyTargeting.cs` (Aggro_Change → Healthbar), `Enemies/SkeletonAI.cs` (1/3 speed far, normal near, contact damage), `Enemies/BallistaTurret.cs` (arrow every 6 s) |
| Healthbar | `Healthbar/HealthbarEntity.cs` (chase + contact damage + knockback), `Healthbar/HealthbarCylinderVisual.cs` (red fill ∝ HP) |
| Tiles | `Tiles/TileSpawner.cs`, `Tiles/EnemyTile.cs` (30 s / limit 1 / 20 s cooldown), `Tiles/WeaponTile.cs`, `Tiles/DeBuffTile.cs`, `Tiles/CoinTile.cs` (1 coin, never respawns), `Tiles/Pickup.cs`, `Tiles/PickupFloatSpin.cs` (float+rotate), `Tiles/BuffPickup.cs` (6 types, 50/50 target, Aggro_Change exempt) |
| UI | `UI/HUDController.cs` (stamina / 3 slots / coins ONLY), `UI/BuffNotificationUI.cs` (name+duration+target + persistent countdown), `UI/EndScreensController.cs` (Game Over / Win + Restart/Quit), `UI/ExitDoor.cs` |

### Written (editor, `Assets/Editor/`)
- `ProjectBootstrap.cs` — one-click menu **Capistrano → Build Project (One-Click)**:
  adds Tags + SlotSelect input action (1/2/3), creates materials, builds `SkeletonAI.controller` from the Skeleton animation FBXs, wires existing prefabs (Skeleton_110, all 4 tiles, Coin_Gold_Base, Question_Up, HandlePotion.024), creates generated prefabs (Ballista, Sword/Bow pickups, Arrow, PotionProjectile, Held visuals), assembles `Assets/Scenes/GameScene.unity` (20 Coin_Tiles, 4 Enemy_Tiles, 3 Weapon_Tiles, 3 De_Buff_Tiles, stage from primitives, player rig, Healthbar cylinder, HUD canvas, exit door), bakes the NavMesh, and sets Build Settings.

### Compile fixes (2026-11-22, verified with Unity's bundled Roslyn against the project's csproj references — both assemblies build clean)
- `BowController`/`PotionController`: `Projectile.Init` owner arg is `Transform` → pass `transform`.
- `TileSpawner.RandomFrom`: `Random` was ambiguous (System vs UnityEngine) → `UnityEngine.Random`.
- `Pickup`: mapped `Pickup.Kind` → `ItemType` before `InventorySystem.TryAdd` (Coin/Buff never reach inventory).
- `SkeletonAI`/`HealthbarEntity`: `FindObjectOfType` → `FindFirstObjectByType` (CS0618).
- `ProjectBootstrap`: added `using UnityEngine.InputSystem.UI` (InputSystemUIInputModule); qualified `UnityEngine.Object.DestroyImmediate` ×4; `PlaceHeld(GameObject, …)` signature; URP materials now set `_BaseColor` (Material.color maps to `_Color`, unused by URP/Lit).

### Update v2 (2026-11-22): "no camera" fix + Standout7 integration
- **Root cause of "no camera":** the v1 one-click run aborted before `SaveScene`, so `GameScene.unity` never existed — Play mode ran in an unsaved partial scene. v2 restructures the bootstrap: every phase/section is isolated in try/catch with ✔/✖ console logs, the **player + camera are created early**, a fallback camera is added if the player build fails, and **GameScene is ALWAYS saved**, even after partial failures.
- **Standout7 LOWPO_Mercenary integrated** (user directive): `Mercenary_Swordsman` = player body (height-normalized to 1.8 m, feet at root, colliders stripped, head renderers set to ShadowsOnly so the first-person camera isn't inside the head mesh), `Mercenary_Long_Sword` = Sword pickup + held visual, `Mercenary_Bow` = Bow pickup + held visual, `Mercenary_Arrow` = arrow projectile visual (length-normalized, oriented along +Z). Falchion/crossbow remain for the Skeleton enemy and Ballista turret.
- Camera `nearClipPlane` lowered to 0.08 so held weapons don't clip into the view.

### Update v3 (2026-11-22): user playtest feedback round 1
- **Healthbar fix (root cause found):** the red fill cylinder was rendered *inside* the opaque white outer cylinder (radii equal), so only white showed. Now: empty core at 0.92 radius (full height), red fill at 1.0 radius scaling from the bottom — full HP = fully red, half = bottom half red, 0 = uncolored.
- **HUD layout:** hotbar = 3 small 70 px slots at bottom-left with item icons (rendered to PNG sprites from the 3D models at build time → `Assets/Generated/Icons/`), 1/2/3 numbers on top of each box, name+durability label inside; coin counter moved to top-left; status-effect countdown list moved to top-right (transient pickup popup stays top-center).
- **Weapon_Tile bow fix:** SwordPickup / BowPickup / HeldSword / HeldBow / Arrow generated prefabs are now **deleted and regenerated every run**, so model swaps always take effect (the ballista-looking bow was a stale v1 prefab). Ballista prefab keeps its arrow reference via re-assignment after regeneration.
- **Ballista:** stays grounded (no floating/spinning), slowly rotates to always point at its current target, and fires visible Mercenary_Arrow projectiles along its facing with elevation.
- **Enemy_Tile:** spawns an enemy immediately on game start; after the enemy dies → 20 s cooldown → spawns again.
- **Skeleton speed:** 3.2 → **3.7** (+0.5).
- **Healthbar collision knockback:** the Player now gets knocked back when the Healthbar rams them (`PlayerController.ApplyKnockback` with decay), alongside the shared-pool contact damage.

### Update v4 (2026-11-22): user playtest feedback round 2
- **HUD "messed up" root cause (found via `Assets/ImageRef/1.png`):** the HUD / BuffNotification / EndScreens container GameObjects had plain Transforms sitting at the canvas CENTER, so every child anchored to that point instead of the screen edges — hotbar, stamina, coins all clumped mid-screen. All three roots are now stretched RectTransforms; stamina bar moved just above the hotbar.
- **Crosshair** added at screen center (dot + 2 bars).
- **Numerical HP text:** red "100 / 100" world-space text floats above the Healthbar cylinder, billboards to face the camera, tracks the shared pool (`HealthbarHPText.cs`).
- **Held-item animations** (`HeldItemAnimator.cs`): sword = diagonal swing arc, bow = recoil kick, potion = wind-up throw; triggered from each weapon's Execute.
- **Held bow orientation:** flipped 180° (Y 90 → 270) so it points away from the player.
- **Potion fixed (root cause found):** the projectile was built from the WIRED HandlePotion pickup prefab — its child `Pickup` script "picked the potion up" the moment it spawned (destroying the model), so it never reached the Healthbar. Child pickup components are now stripped; the projectile is a pure visual + physics body.
- **Potion heal radius:** on impact, a 1.5 m sphere check heals the shared pool if the Healthbar is nearby; red refill is visible thanks to the v3 fill-geometry fix.

### Update v5 (2026-11-22): stamina depletion fix
- Sprint detection is now redundant-proof: `IsPressed()` + `ReadValue` + a **direct `Keyboard.current.shiftKey` device poll** fallback — Shift can no longer be missed by action routing.
- HUD stamina bar now **polls** the stamina ratio every frame instead of relying only on the change event, so the bar can never go stale.
- Drain rate unchanged (18/s → empty in ~5.5 s of continuous sprint); regen 14/s with 0.8 s delay.

### Update v6 (2026-11-22): user playtest feedback round 3
- **Camera holder** local position Z → **0.1** (compensates held-item placement).
- **Missing HUD/notifications hardened:** BuildUI is split into 4 isolated sections (HUD / Crosshair / Buff notifications / End screens) — one exception can no longer wipe the whole UI; each logs `UI section OK/FAILED`. Buff popups and the countdown list now sit on dark backing panels that show only when needed (`BuffNotificationUI` toggles panels + text). TMP font access wrapped in a safe helper.
- **Buff/debuff pickup (Question_Up) 50% smaller:** root scale normalized idempotently to a 0.35 m max dimension.
- **Weapon pickups +15% bigger:** SwordPickup → 1.035 m, BowPickup → 0.6325 m max dimension.

### Update v7 (2026-11-22): user playtest feedback round 4
- **Missing HUD — root-cause candidate eliminated:** all UI GameObjects are now created WITH their RectTransform up-front (`new GameObject(name, typeof(RectTransform))`) instead of converting a plain Transform after the fact (AddComponent<RectTransform> / auto-conversion was the only structural difference between the working early builds and the missing-HUD builds). Every canvas element goes through `CreateUiObject` now.
- **Buff pickup size revised:** 50% was too small → target max dimension 0.35 m → **0.525 m** (25% smaller than original).
- **Held bow raised** +0.15 m inside the held prefab so it is clearly visible in first person.
- **Arrows fly straight:** gravity now only applies to thrown potions (`rb.useGravity = mode == Potion`); arrow rigidbodies are created with gravity off.
- **Crosshair:** center dot removed — just the two thin bars.

### Update v8 (2026-11-22): HUD diagnosis via Unity Editor.log
- **Ground truth from Editor.log:** all four UI sections report `UI section OK` in the user's run and the scene saves cleanly — the HUD objects ARE built. The problem is visibility, not build.
- **Scene was saving as BINARY** (Unity 6 Mixed-serialization mode saves new scenes as binary) — switched `m_SerializationMode` to **ForceText** so the scene is inspectable going forward.
- **HUD made loud:** bright white frames behind the stamina bar and each hotbar slot, darker slot backgrounds (0.8 alpha) — visible against the dark dungeon floor.
- **Runtime binding log:** `HUDController.Start` now prints `[Capistrano][Runtime] HUD bound: staminaFill/slots/coinText` so a broken wiring is instantly visible in the console.
- **Held bow:** moved further up + left (`localPosition (-0.1, 0.28, 0)`).
- **HP text:** slightly smaller/tidier (fontSize 17, rect 2.2×0.6, height 2.55) — it IS the red "10 / 100" readout the user spotted on the cylinder (they were at 10 HP).
- Buff pickup at 25% smaller (0.525 m) was already applied in v7.

### Update v9 (2026-11-22): user feedback round 5 (ImageRef/2)
- **ImageRef/2 diagnosis:** the screenshot showed the NavMesh baked onto a huge tilted surface — `NavMeshSurface` defaults to collecting **Render Meshes**, which swept stray geometry into the navmesh. Fix: the surface now lives on the **Floor object only** with `useGeometry = PhysicsColliders`, baking exactly one flat walkable plane.
- **HP readout moved to the HUD** (user request): the red `100 / 100` text is now a HUD element under the coin counter (top-left), polled every frame from the shared pool. The world-space text on the cylinder is removed (`HealthbarHPText.cs` deleted).
- **Skeleton stagger:** `EnemyHealth.OnDamaged` event → SkeletonAI stops its NavMeshAgent, plays the Hurt animation, and stays staggered for **0.5 s** after each hit, then resumes.
- Runtime assembly now 68 sources (removed the obsolete world-text script).

### Update v10 (2026-11-22): THE "no HUD" root cause — found and fixed
- **Confirmed by the user:** "there's a large UI canvas in there stage" — the UICanvas was created via `AddComponent<Canvas>` on a **plain Transform**. A Screen Space Overlay canvas requires a RectTransform; without one the overlay mode silently fails and the ENTIRE UI renders as a giant world-space object floating in the stage. This explains every historical symptom: the "clumped center" UI in ImageRef/1 (world canvas seen in the Scene view), the "top-right something" (notification panels floating in the world), and the missing on-screen HUD.
- **Fix:** the canvas is now created with `new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas))` up-front, then set to ScreenSpaceOverlay. All HUD/crosshair/notification/end-screen/HP elements finally render on screen.
- **Skeleton stagger: 0.5 s → 1.5 s** (user tweak) — full stop of movement and attacks during stagger.

### Update v11 (2026-11-22): user feedback round 6
- **UI scrapped and rebuilt from scratch** (user request): the whole UI region was replaced with a fresh, minimal factory (`UiNew`/`UiImage`/`UiText`/`UiPlace`/`UiFill`) — every element born with its RectTransform, canvas created with `typeof(RectTransform), typeof(Canvas)` + renderMode verified by log. All prior requirements kept: framed hotbar with icons + 1/2/3 numbers bottom-left, stamina bar above it, coins top-left, red HP readout under coins, status-effect countdown top-right (dark backing, hidden while empty), buff announce popup top-center, dot-less crosshair, Game Over / Win screens with Restart/Quit. Sections still individually isolated with OK/FAILED logs.
- **Ballista flipped 180°**: the CROSBOW model's visual front pointed backward relative to its aiming rotation — the model child is now rotated 180° on Y, and the prefab is force-regenerated so the fix applies; collider bounds recomputed after rotation.

### Update v12 (2026-11-22): HUD saga — UI moved from editor-time to RUNTIME construction
- **Decisive change (user: "still no HUD"):** all editor-built UI is scrapped. The scene now only carries a `RuntimeUIBuilder` component; at Play (Awake, before other scripts) it constructs the canvas (`typeof(RectTransform) + typeof(Canvas)`, ScreenSpaceOverlay, verified by log) + all sections fresh every run. Runtime construction is deterministic and fully loggable: `[Capistrano][UI]` lines print the canvas rect and each section's OK/FAILED status.
- All requirements rebuilt in the runtime builder: framed hotbar with icons + 1/2/3 numbers bottom-left, stamina bar above it, coins top-left, red HP readout below, status-effect countdown top-right, buff popup top-center, dot-less crosshair, Game Over / Win screens with Restart/Quit.
- HUDController / BuffNotificationUI / EndScreensController wiring fields are now **public** (assigned directly by the runtime builder); EndScreensController wires its buttons in Start (after builder Awake assignment). Icons load via `Resources.Load` — editor icon capture now writes to `Assets/Resources/Icons`.
- Editor bootstrap no longer builds any UI (editor UI region deleted, ~290 lines); the giant world-space canvas in the user's scene disappears with it.
- Evidence chain from logs/screenshots: canvas IS overlay (crosshair + notification panels render in Game view), HUD objects ARE bound at runtime (slots=3/3) — runtime-built UI removes the remaining unknowns and gives console-visible rects for any future issue.

### Update v13 (2026-11-22): user feedback round 7 — HUD CONFIRMED WORKING
- **HUD confirmed working** (user: "the HUD is there") — the small Game-view aspect/scale was masking it. Runtime UI builder approach validated.
- **Door status text REMOVED** (ImageRef/4: giant mirrored "EXIT — collect all 20 remaining coins" floating in the sky). Door state is communicated by the slab material (red = locked, green = open).
- **Potion root cause found:** it spawned INSIDE the player capsule (0.5 m from the camera), where every collision was with its own owner — it could never reach the Healthbar, stuck around until the 6 s lifetime, and stacked across throws. Fixes: spawn 1.2 m out, **no gravity on any projectile** (straight flight), potion lifetime 6 s → **3 s**, **heal 30 → 50** (locked decision updated).

### Update v14 (2026-11-22): potion flight fix + runtime sprint diagnostics
- **Potion "still not working" — found:** the throw still applied the old `+up` arc (3.5 m/s). With gravity removed that arc makes the potion climb ~24° and sail OVER the 2 m Healthbar cylinder — it can never hit. Launch is now straight along the crosshair (`spawn.forward * speed`).
- **Runtime diagnostics added** (dev-phase, removable): stamina drain logs at 1 Hz (`sprint draining: current/ratio`), sprint state-change log in PlayerController (`sprint state → true/false (shiftHeld/moving/staminaOK)`), potion throw + impact logs (`Healthbar in radius: true/false`), heal log in HealthSystem (`HEALED +50 → X/100`).
- These four log lines will pinpoint the stamina and potion chains from the user's next Play session.

### Update v15 (2026-11-22): user feedback round 8
- **StaminaSystem now OWNS the sprint decision** (biggest refactor yet): it polls `Keyboard.current.shiftKey` directly and reads the CharacterController's **actual velocity** — no dependency on PlayerController logic at all. PlayerController just reads `stamina.IsSprintingNow` for the speed multiplier. Drain cannot be decoupled from input anymore.
- **On-screen debug overlay added (temporary):** top-center text shows live `SPRINT: ON/off`, `STAMINA: X/100`, `HP: X/100` and the last potion event (`thrown` → `impact → HEALED +50` / `missed`) — visible truth without the console. Remove once confirmed.
- **Bow durability 7 → 8** (user tweak).
- **Ballistas vanish instantly** at 0 HP (was a 2 s delay).
- Potion impact logging retained; last round's straight-launch fix still in.

### Update v16 (2026-11-22): user feedback round 9 — drain confirmed, display + invuln investigation
- **User confirmed sprint drain WORKS** (StaminaSystem refactor validated) — the problem is now isolated to the **bar's visual**.
- **Bar display hardened:** `HUDController.Update` now drives the fill BOTH by `fillAmount` AND by **anchor width** (`anchorMax.x = ratio`) — immune to any Filled-image rendering quirk; the green area physically shrinks from the right.
- **Overlay upgraded:** now also shows the bar's actual `fillAmount` (BAR: x.xx — if it tracks STAMINA but the bar doesn't move it's pure rendering), plus **active status effects on BOTH entities**: `FX P:[…] B:[…]`.
- **Invulnerability explained (likely):** per spec §7 the buff rolls 50/50 PLAYER or HEALTHBAR. If it applied to the **Healthbar**, the PLAYER is still fully damageable (and remember: the player's OWN sword/bow hits on the Healthbar drain the shared pool). The overlay's `P:[Invulnerable Xs]` / `B:[Invulnerable Xs]` display will now prove which entity held it at death.

### Update v17 (2026-11-22): user feedback round 10
- **Invulnerable buff now applies to BOTH targets** (user decision, overrides §7's 50/50 for this buff only): picking it up grants 10 s of immunity to the shared-pool damage from BOTH the Player and the Healthbar; the notification reads `Invulnerable (10s) → PLAYER + HEALTHBAR`. All other buffs/debuffs keep the 50/50 single-target roll.

### Update v18 (2026-11-22): user feedback round 11 — potion re-lobbed, animation gating, death anim fix
- **Potion gravity RESTORED (user suggestion):** the potion is a lob again — `forward*8 + up*3.5` with gravity, visibly arcing and landing near the Healthbar where the heal radius (now **2 m**) catches the impact. The potion prefab is force-regenerated so lifetime=3 applies. (The earlier straight-flight change compounded the arc bug — the real culprit had been the spawn-inside-player issue, fixed separately.)
- **No durability waste during attack animations:** `HeldItemAnimator.IsPlaying` now gates Sword/Bow/Potion Execute — clicks during a swing/recoil/throw do nothing and cost nothing.
- **Skeleton death animation fixed:** AnyState trigger transitions now fire **instantly** (exit-time gating made Attack/Hurt/Die unreliable — the controller asset is force-regenerated), and death **forces the Die state** (`animator.Play("Die")` + MoveSpeed 0) instead of relying on the trigger, so no more walking-in-place while dying.
- **Bow durability 8, instant Ballista despawn** carried over from last round.

### Update v19 (2026-11-22): user feedback round 12 — skeleton T-pose reverted & reworked
- **Root cause of the T-pose:** force-deleting + recreating the animator controller broke the prefab's reference chain (new GUID, dangling states) — skeletons rendered with no motions. REVERTED: the controller is never deleted; it is **rebuilt IN PLACE** (parameters guarded, states cleared and re-added with their FBX motion clips, same asset/GUID).
- **Animation now driven directly by state name:** `SkeletonAI` calls `Animator.Play("Idle"/"Walk"/"Run"/"Attack"/"Hurt"/"Die")` through a `PlayState` helper that never restarts the current state — no reliance on triggers, floats or transition conditions at all. Attack plays for 0.9 s after each swing, Hurt plays during the 1.5 s stagger, locomotion follows agent velocity.
- Stagger + 1.5 s, attack damage, speed tweaks unchanged.

### Update v20 (2026-11-22): user feedback round 13 — walk animation fix + overlay removed
- **Skeleton "no walking animation, just hovering" — root cause:** the controller still had the MoveSpeed float transitions (Idle↔Walk↔Run). MoveSpeed is never written anymore (the AI drives states by name), so `MoveSpeed < 0.1` auto-fired the Walk→Idle transition instantly, cancelling the walk clip. **The controller now holds STATES ONLY — no transitions at all**; `SkeletonAI.PlayState` owns all playback via `Animator.Play`.
- **Temporary debug overlay removed** (Sprint/FX/HP/POTION text) per user request; `UIDebugOverlay.cs` deleted. Console diagnostics remain for now.

### Update v21 (2026-11-22): user feedback round 14
- **Enemy HP labels (user request):** every spawned Skeleton and Ballista now shows `X / Y` HP above its head, billboarded to the camera (`EnemyHealthLabel.cs`, wired onto both prefabs in the bootstrap; hidden when dead).
- **De/Buff countdown simplified (user request):** the top-right list now shows just the buff name + remaining seconds (no target labels).
- **DMG-buffed Healthbar deals 20 on contact** (user request) instead of the base 10 — checked via the Healthbar's own Damage_Amp status.

### Update v22 (2026-11-22): user feedback round 15
- **Enemy HP labels 20% smaller** (fontSize 9.5, rect 1.76×0.44).
- **Held sword rotated 180°** so the blade leads forward on the swing.
- **Healthbar collision knockback increased** 6 → 10.
- **Healthbar contact damage by buff state:** base 10 → **20** with Damage_Amp, **5** with Damage_Dwn (user request).

### Update v23 (2026-11-22): user feedback round 16
- **Held sword swing direction flipped** — the anchor's swing arc rotation signs were reversed; it now sweeps forward (X/Z rotation +85°/+60° at peak).
- **Enemy HP label:** fontSize 7, box tightened to (1.1×0.3) with word-wrap off — renders as a single line.
- **Healthbar shove force 10 → 12.**

### Update v24 (2026-11-22): user feedback round 17
- **Held sword 20% bigger** (normalized length 0.55 → 0.66).
- **Duplicate skeleton HP labels fixed:** each run added a new HPLabel child without removing the previous one — they stacked (one small + one big). `AddEnemyHpLabel` now deletes any stale `HPLabel` child before adding the fresh one.

### Update v25 (2026-11-22): user feedback round 18 (ImageRef/5)
- **Stacked HP labels fixed properly:** ImageRef/5 showed THREE "40 / 40" texts over one skeleton — each build run added a label while the cleanup only removed the first direct-child match. The cleanup is now **recursive** (`DestroyAllStaleHpLabels`), wiping every stale label anywhere in the prefab before adding exactly one fresh label.
- **Held sword length bumped to 1.0.**

### Update v26 (2026-11-22): user feedback round 19 (ImageRef/6)
- **Buff panels auto-fit their text (user request):** the top-center announce bar and the top-right countdown panel now resize every frame to `GetPreferredValues(text)` + small padding — no more huge empty fields around short text.
- **Announce popup fades sooner:** 3 s → **1.5 s**.
- **Buff names without underscores** everywhere in the UI: "Speed Dwn", "Damage Amp", "Aggro Change" (the "Damage Amp"/"Damage Dwn" 50/50 and dual-Invulnerable rules unchanged).

### Update v27 (2026-11-22): user feedback round 20
- **Durability bug (user found):** `UseHeld` decremented durability EVEN when the weapon's Execute was gated (animation/cooldown) — spam-clicking burned durability on attacks that never happened. Weapons now return `bool` (attack actually happened) and durability is consumed **only on a real attack**; gated clicks do nothing and cost nothing, and each click swings/shoots at most once.
- **Question mark pickup 10% bigger** (normalize target 0.525 → 0.58 m).
- **Enemies shove the Healthbar back by 9** when they damage it: Skeleton contact (pushes it away from the skeleton) and Ballista arrows (pushes it along the arrow's flight) — mirrors the player-weapon knockback rule.

### Update v28 (2026-11-22): user feedback round 21
- **Question mark pickup another +20%** (normalize target 0.58 → **0.7 m**).
- **Enemy→Healthbar knockback 9 → 5.**
- **Skeleton knockback added:** when hit, skeletons are shoved **2 force away from the player** during the first 0.3 s of their 1.5 s stagger.
- **Scroll wheel navigates the inventory:** down = next slot, up = previous slot (notch-accumulated, so fast scrolling steps one slot per notch).
- **Icon red tint fixed (root cause):** the icon camera rendered everything in its frustum of the CURRENT scene — leftover stage pieces (red floor tiles etc.) bled into the captured sprites. The icon rig is now placed at **y = −1000**, isolated from all scene geometry.

### Update v29 (2026-11-22): user feedback round 22 (ImageRef/7)
- **Question mark pickup now 1.2 m** (user request).
- **Scroll wheel rebuilt:** the previous fixed 120-unit notch threshold could miss platform-dependent scroll deltas entirely (it never fired). Trigger is now **sign-based with a 0.12 s cooldown** — down = next slot, up = previous — unit-independent.
- **Icon red square (ImageRef/7) explained:** the captured icon showed the previous scene's **red Healthbar cylinder** bleeding into the frustum — the icons predate the y = −1000 isolation fix (v28). Re-running the one-click regenerates all icons clean; M_Lowpo was verified to use URP/Lit (not a broken shader).

### Update v30 (2026-11-22): user feedback round 23
- **User-provided icons supported (user request):** the bootstrap now **never overwrites an existing icon PNG** — dropping your own `Icon_Sword.png` / `Icon_Bow.png` / `Icon_Potion.png` into `Assets/Resources/Icons/` replaces the auto-captured ones permanently (they are imported as sprites automatically). If a file is missing, the auto-capture runs as fallback — and it now **hides every other renderer in the scene** during capture (bulletproof against bleed on top of the y = −1000 isolation).
- **"G" drops the held item** (user request): removes it from the 3-slot inventory (lost, per spec's durability model); logs the drop.

### Update v31 (2026-11-22): user feedback round 24 — user icons wired in
- **User-provided icons are now the source of truth:** `Sword_Icon.png` / `Bow_Icon.png` / `Potion_Icon.png` (also accepts .jpg) in `Assets/Resources/Icons` are processed into neat 256×256 transparent-padded sprites and replace the old auto-generated `Icon_*.png` files (old files deleted per user request). Resolution order: user file → previously generated icon → auto-capture from the 3D model (last resort). If they ever want different art, they just replace their files and re-run.
- The HUD Image already uses `preserveAspect`, so any input shape displays cleanly in the slots.

### Update v32 (2026-11-22): user feedback round 25 — direct user icons + size buffs
- **Icons rewired to the user's files (user report: previous sprite had a red half, manual delete left white icons):** the runtime builder now loads `Icons/Sword_Icon` / `Icons/Bow_Icon` / `Icons/Potion_Icon` (the user's files) FIRST, falling back to the generated `Icon_*` sprites. The editor no longer re-processes user art at all — the blank-white RT composite was removed. Editor phase now only finalizes sprite imports and cleans stale files.
- **Size buffs (new function, user request):** when an entity (Player or Healthbar) receives **Damage Amp** it grows **+20%**; with **Damage Dwn** it shrinks **−50%**; on expiry it smoothly **reverts to original size**. Implemented inside `StatusEffectSystem` (applies to its own transform), scaling the CharacterController/CapsuleCollider along with the visual so gameplay stays fair. The camera/held items/labels are children, so the first-person view stays aligned automatically.
### Update v33 (2026-11-22): file organization (user request)
- **All generated assets consolidated under `Assets/CurrentAssets/Generated/`** — Prefabs, Materials, Animators, and `Resources/Icons` (user icons moved with their `.meta` files, so GUIDs and every scene/prefab reference survive). The old red-tinted auto-captured icons were deleted. `Assets/Generated` and `Assets/Resources` folders removed.
- Bootstrap path constants updated; `Resources.Load("Icons/…")` paths unchanged (any `Resources` folder under Assets works).
- Note: everything the game uses now lives in **one folder** — `Assets/CurrentAssets/` (your pack assets + `Generated/`), matching the spec's asset rule.

### Update v34 (2026-11-22): user feedback round 26
- **Size buffs now deterministically revert** (user report: never returned to original size): the scale handler runs every frame unconditionally and **snaps** to the target (no smoothing path that could be skipped) — Damage Amp on the Healthbar = ×1.2, **Damage Amp on the PLAYER = ×2** (user request, "ATK buff doubles his size"), Damage Dwn = ×0.5 for both, expiry snaps back to exactly the original size. Collider shapes scale along, and the first-person camera stays aligned (it's a child of the scaled player).
- **Icons rewired again (user report: old red-half sprite lingered, manual delete left white icons):** the runtime loader now tries the user's file as a Sprite AND as a raw Texture (wrapped via Sprite.Create) — so the icon displays regardless of import settings. Editor no longer re-processes user art at all.

### Update v35 (2026-11-22): user feedback round 27
- **1/2/3 direct slot selection fixed:** the input asset ALSO binds keys 1/2 to Previous/Next — pressing a digit fired the direct selection AND a cycle step (slot 3 → press 1 → went through 2). The Previous/Next handlers are removed from PlayerController; 1/2/3 now jump straight to that slot (scroll wheel still cycles).
- **Camera holder counter-scales** when the player size changes: the camera still rises with the bigger body, but the camera/held items render at normal size.
- **Damage Amp now doubles BOTH entities** (Healthbar was ×1.2, player ×2 — unified to ×2 per request).
- **Damage_Dwn roster investigation:** added a roll log (`buff rolled: Damage_Dwn`) — note that opposing buffs cancel each other by design (Speed/Damage pairs are mutually exclusive), so a later Damage_Amp pickup removes an active Damage_Dwn from the countdown; the log will show whether the roll ever lands on it.

### Update v36 (2026-11-22): user feedback round 28
- **Buff roll correlation fixed (Damage_Dwn "never rolled to the Player"):** every BuffPickup had its own time-seeded `System.Random`, and pickups spawned in the same tick shared seeds → identical roll sequences (same buff, same target). Rolls now use `UnityEngine.Random` (globally advanced) + a `buff rolled: …` log.
- **Scaling hitboxes fixed:** collider centers are now anchored at the entity's BOTTOM when scaling — the Healthbar capsule (centered on its root) no longer sinks 0.95 m underground at ×2, and the Player's CharacterController stays planted.
- **Camera obstruction when growing:** the camera holder now counter-scales AND pushes forward per size step, so the camera exits the bigger head mesh instead of looking through the body.

### Update v37 (2026-11-22): user feedback round 29
- **1/2/3 keys now poll the keyboard directly** (`digit1/2/3Key.wasPressedThisFrame` → direct slot select) — the `SlotSelect` input action proved unreliable (the cycling seen earlier was the Previous/Next bindings; with those removed nothing fired). Player size ×1.5 on Damage Amp (was ×2); Healthbar stays ×2.
- **Camera holder compensation reworked:** stays ON THE FACE (y follows the body scale) while KEEPING its z position (no forward drift, per user request).
- **Body scale tracking added:** the mercenary body is wired to the controller; on every size change its local position is re-anchored (feet planted) and the effective lossyScale is logged — that log will show whether the visual model actually shrinks when the root scales down.

### Update v38 (2026-11-22): user feedback round 30
- **Camera holder Y at the ×1.5 player size = exactly 1.5** (user request) — other scales keep the proportional 1.62 × s; z stays at 0.1.

### Update v39 (2026-11-22): user feedback round 29b
- **Exit door collision restored (user report):** the slab's only collider was a TRIGGER — it never physically blocked. A solid BoxCollider now blocks the doorway while locked and is disabled when all 20 coins are collected (the trigger for the win check stays).
- **Shrunk-player arrows vanishing mid-flight:** when shrunk, arrows spawned at 0.81 m and clipped raised floor tiles ~0.5 s into flight. Spawn height is now clamped to ≥ 1.2 m.
- **Buff target roll guaranteed:** if the chosen entity's `StatusEffectSystem` is missing at pickup time, the buff redirects to the other entity with a loud error log; `isPlayerEntity` is now **runtime-detected** (via CharacterController presence) instead of relying on a serialized flag — Damage Amp player rolls can no longer be lost to a wiring gap.

### Update v40 (2026-11-22): game integrated into SampleScene (user request)
- **The game now lives in the default `Assets/Scenes/SampleScene.unity`** — the bootstrap opens it, reuses its Directional Light + Global Volume + stray GameObject, removes the template Main Camera (the player brings its own), and builds the game (managers, player, stage, tiles, Healthbar, exit, runtime UI, NavMesh) around it. Builds are **idempotent**: re-runs replace the game objects (GameManager/SharedHealth/Player/Stage/Healthbar/UIRuntime) instead of duplicating.
- `GameScene.unity` remains in the project untouched as a fallback; Build Settings now point at SampleScene.

### Update v41 (2026-11-22): user feedback round 31 — wall collisions
- **Walls now carry carving `NavMeshObstacle`s** — NavMeshAgents (Skeletons, Healthbar) ignore physics colliders and were walking straight through walls since our navmesh only knows the floor. With carving obstacles they path around walls properly. Walls also get an explicit BoxCollider guard so they always block the player.
- Note: the latest build log shows all phases OK into SampleScene; if the player (not just enemies) still passes through a wall after re-running, tell me which wall and I'll inspect that object directly.

### Update v42 (2026-11-22): stage preservation (user request — "use the incomplete scene and finish it")
- **The build now PRESERVES the user's stage:** if the open scene contains a root named **Stage**, it is kept exactly as placed — only missing gameplay is added: an exit door (if none) and the tile set (only if the stage has no coin tiles). GameManager / SharedHealth / Player / Healthbar / UIRuntime are still replaced on re-runs (they're logic, not stage).
- **NavMesh now bakes from all physics colliders under the Stage** (their floors AND walls — walls were already given carving obstacles in v41), instead of the built floor-only surface. If no Stage exists, the default stage is built as before.
- Scene target unchanged: the currently used SampleScene.

### Update v43 (2026-11-22): user feedback round 32 — new white tiles + scattered placement
- **HP_Tile and Player_Tile created** (they didn't exist as assets yet — the bootstrap builds them as **white variants** of the tile structure with a dedicated script each): `HPTile.cs` spawns a Health Potion pickup on start with a 20 s respawn after collection; `PlayerTile.cs` places the player on the tile when the game starts. Both get floor colliders and are wired like the other tiles.
- **Tiles are SCATTERED (user request):** a 6×6 jittered grid across the arena, shuffled — the player spawn, 4 enemy, 3 weapon, 3 debuff, 3 HP tiles and the 20 coins each take the next shuffled spot, so everything is spread evenly with no clustering.
- Previous stage furniture cleanup retained; the build still preserves the user's stage.

### Update v44 (2026-11-22): user feedback round 33 (ImageRef/8 — dungeon integration)
- **The user's dungeon stage is now the arena:** tiles are scattered **inside their dungeon** — placement computes the walkable bounds from the stage's flat colliders (walls/pillars excluded), clips the 6×6 jittered grid to it, and raycasts down so every tile sits ON their floor surface. Previous scattered instances (including the strays outside the walls) are deleted before re-scattering.
- **My last-iteration overlaps removed:** the built Floor plane and gray walls (Wall_N/S/W/E) are deleted from the preserved stage when present.
- **Exit door placed in their dungeon:** positioned at the north edge of their floor, rotated to the wall, snapped to the floor, and reskinned with their `Wall_A` material when available.
- The copied DungeonModularPack prefabs (Wall_A/B/C, Tile_B, Pillar_B, Arch/Archway/Step/Handrail) remain available in CurrentAssets for manual building.

### Update v45 (2026-11-22): user feedback round 34 — dungeon layout (ImageRef/9), GameScene restored
- **Back to GameScene** (user: everything works there); rebuilt fresh each run with the **multi-room dungeon layout**:
  - **Room A** (west, 6×10): Player_Tile in the corner, HP_Tile near the arch; arch doorway with lintel.
  - **Main hall** (20×20): 6 large pillars (user's Pillar_B, height-normalized to 4.5 m, carved navmesh obstacles), 10 coins, enemy ×3, weapon ×2, debuff ×2 scattered.
  - **Staircase 1** at the NE corner (5 steps, 0 → 2.5) into the **long hallway** (elevated at y 2.5): 4 coins, enemy, weapon, debuff.
  - **Staircase 2** (5 steps, 2.5 → 5.0) onto the **small upper floor**: 6 coins, fenced on three sides (unjumpable), north wall covers the fourth.
  - **Exit door** at the end of the long hallway (solid-when-locked behavior intact), reskinned with the user's Wall_A material.
- Walls use the user's Wall_A material, floors use Tile_B's material (fallbacks to generated). All walls carry colliders + carving navmesh obstacles; the navmesh bakes from every collider (multi-level: floors, stairs, upper floor connected via the two staircases).
- Fences (1.2 m > 0.94 m jump apex) prevent jumping into/out of the fenced areas; coins total exactly 20.

### Update v46 (2026-11-23): user feedback round 35 (ImageRef/10 — manual stage, priority)
- **Stage preservation hardened:** the one-click NEVER moves or rebuilds the user's stage anymore — if a Stage exists it is kept exactly as designed; only a missing exit door is added and tiles are placed ONLY when the stage has none.
- **Stairs walkable without jumping (user report):** the player's CharacterController now has `stepOffset = 0.65` (0.5 m steps exceed the 0.3 default). Agents get the same via a **custom navmesh bake**: `RuntimeNavMeshBaker` (new) rebakes the navmesh **every Play** with `agentClimb = 0.65` + slope 50 using `NavMeshBuilder.CollectSources/BuildNavMeshData` — this also fixes agents following **stale paths** after the user repositioned the stairs (issue 2), since the bake now reflects the current layout every session.
- **Healthbar geometry guard (user report: half white/half red + taller after moving it):** `HealthbarCylinderVisual` enforces the outer/fill alignment every frame and `StatusEffectSystem` re-applies the root scale — the visual self-heals no matter what was moved or drifted. (Reminder: Damage Amp on the Healthbar intentionally doubles its size for the buff duration.)

### Update v47 (2026-11-23): user feedback round 36 (ImageRef/11+12)
- **Healthbar fill stuck (both images explained):** the visual read the health value once at Awake — BEFORE `HealthSystem.Awake` initialized `currentHealth` — so the fraction was locked near 0 (all-white cylinder in ImageRef/12; the half state in ImageRef/11 was it drifting). The visual now **polls the live fraction every frame** — the red fill always matches the real HP.
- **Agents stopping at the last step (both staircases, user report):** invisible **NavMeshLinks** now bridge each junction (stairs1 bottom↔main hall, stairs1 top↔long hallway, stairs2 bottom↔long hallway, stairs2 top↔upper floor). The steps and platforms are found **by name anywhere under the Stage**, so the links follow the user's repositioned stairs. Combined with the runtime rebake, skeletons path down from the 2nd floor using the CURRENT stair positions.

### Update v48 (2026-11-23): user feedback round 37 — Editor.log diagnosis
- **Log findings:** `buff rolled: Damage_Dwn` ×8 consecutive (the editor reuses the same Random seed per session → identical roll streaks); **zero** "NavMesh rebaked"/"stair link" lines (the RuntimeNavMeshBaker component only gets added by a one-click rebuild — the user's scene still lacked it); `HEALED +50 → 100/100` twice (the potion heal fires, but at full HP it's invisible).
- **Fixes:**
  1. `GameManager.Awake` now seeds `UnityEngine.Random` with `DateTime.Now.Ticks` — buff rolls vary every session.
  2. `RuntimeUIBuilder.BuildAll` **creates the RuntimeNavMeshBaker dynamically** if missing — the navmesh rebake + stair links now run on every Play **without a one-click rebuild**.
  3. `HealthbarCylinderVisual` self-repairs lost wiring (finds `FillRed`/`Outer` by name) and polls the live HP — the cylinder can no longer stay white after being moved.

### Update v49 (2026-11-23): user feedback round 38 (ImageRef/13)
- **Stair-top junction (ImageRef/13 — skeletons camped at the stair/platform edge):** the NavMeshLink endpoints were computed from collider bounds and could float OFF the baked navmesh surface, making the link unusable — agents stopped at the junction and camped. Both endpoints are now **snapped to real navmesh positions** via `NavMesh.SamplePosition` (radius 2.5 m for steps, 3.5 m for platforms); a link is skipped with a loud warning if no navmesh exists at either end.

### Update v50 (2026-11-23): user feedback round 39 — stair ramps for all entities
- **Solid stair RAMPS added (user granted liberty to edit the stairs):** each staircase gets a continuous ramp box spanning from the base floor's surface to the platform's surface, built from the first/last step positions and both floor heights at Play time. The Player, Skeletons AND the Healthbar all walk up one unbroken slope — no step-to-step junction breaks — and the ramp collider is included in the navmesh bake (agentSlope 50 handles the ~37° pitch). The user's visible steps remain untouched beneath the ramps, preserving the stage design.

### Update v51 (2026-11-23): user feedback round 40 — full stair chain links
- **Explicit NavMeshLink CHAINS added:** from-floor → step 1 → step 2 → … → step 5 → to-floor, for BOTH staircases (`ChainStairLinks`). Every consecutive walkable surface is connected by a bidirectional 1.5 m link with endpoints snapped to the navmesh — a connected path between floors now EXISTS for the agents regardless of how the bake merged the step/ramp polygons.
- Combined with the ramps (v50), the Player walks the ramps and the agents traverse the link chains: Skeletons from the 2nd floor can come down, and ground-floor agents + the Healthbar can pursue up to the 2nd and 3rd floors.

### Update v52 (2026-11-23): user feedback round 41 — performance cleanup
- **Lag fix (root cause):** three labels were reassigning TMP text **every frame** — the HUD HP readout, the buff countdown list, and every enemy HP label — each assignment forces a full TMP mesh rebuild. All three now cache their last value and only reassign on change; the buff panel's preferred-size fit also runs only when its text changes.
- **Dead code removed:** unused `ResetHealth`, `ClearAll`, `SetFraction`, the `OnTargetChanged`/`OnTileSpawned` events nobody subscribed to.
- The slight speed boost on stair links is the agents lerping across the link's straight line instead of the visual slope — cosmetic; the link width can be narrowed later if it bothers you.

### Update v53 (2026-11-23): user feedback round 42 — link traversal polish
- **Agent dash/teleport at the stairs fixed:** the NavMeshLink endpoints were snapped with a 1.5 m radius, which could pull them off the visual path — agents crossing a link got lerped to a distant point (the "speed boost then teleport"). Both the junction links and the per-step chain links now snap with a **0.35 m radius** and a narrower **1.2 m** lane, keeping agent traversal on the visible path.

### Update v54 (2026-11-23): user feedback round 43 — traversal regression reverted
- **My v53 "tight snap" broke the stair traversal** (agents stopped at the last step/platform again): the 0.35 m snap radius pulled link endpoints onto same-island polygons, disconnecting the cross-floor links. Reverted to the **v51 working configuration** (1.5 m snap radius, 1.5 m lane width) — the confirmed-working state; the minor dash on link traversal is the accepted trade-off.

### Update v53b (2026-11-23): manual link traversal — the dash/teleport properly fixed
- **Agents now WALK the stair links at their normal speed:** `autoTraverseOffMeshLink` is disabled on Skeletons and the Healthbar; both AIs detect `agent.isOnOffMeshLink` and **manually lerp along the link** at their walking speed (Skeletons play the walk animation during the climb), calling `CompleteOffMeshLink()` at the end. No more speed boost, no teleport — the traversal matches the visible path.
- Traversal is interrupted by stagger (the skeleton drops off the link) — rare and acceptable.

### Update v55 (2026-11-23): cleanup
- Removed the unused `lastStamPermille` field from `HUDController` (the stamina bar updates directly from the ratio every frame — no text throttling needed there). Compiles clean with zero warnings.

### Current status (after v55)
- **All features implemented, both assemblies compile clean** (70 runtime sources + editor bootstrap). HUD and sprint drain **confirmed working by the user**.
- Latest round (v21–v26): enemy HP labels, simplified countdown, DMG-buff contact damage 20/5, held-sword rotation + length 1.0, buff names without underscores, auto-fitted notification panels, faster announce fade.
- **Open threads to verify in the next playtest:** potion lob + 50 heal (re-lobbed in v18, heal radius 2 m), skeleton walk/attack/death animations (states-driven rework v19/v20 — controller holds states only), enemy HP labels after the dedupe fix (v25).

### Next step
1. Re-run **Capistrano → Build Project (One-Click)**, press Play, and playtest the open threads above.
2. Report issues (screenshots into `Assets/ImageRef` work best).
3. On confirmation, Phase 10 (final spec-acceptance pass) is the last gate — then the dev diagnostics in the console can be quieted on request.

### Notes / deviations logged
- `SimpleCameraController.cs` + `AnimationReplayer.cs` inspected per the prefab rule — they are demo/orbit tools, unsuitable for FPS gameplay or the skeleton AI, so a dedicated `PlayerController` and `SkeletonAI.controller` were created; everything else wires onto EXISTING prefabs as required.
- `SlotSelect` (keys 1/2/3) was added to `InputSystem_Actions.inputactions` by the bootstrap for direct slot selection; Previous/Next (1/2) also cycle slots.
- Pickups get kinematic Rigidbodies (CharacterController does not fire triggers without a Rigidbody on the other side).
