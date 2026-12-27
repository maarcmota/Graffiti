# Project Context

## Project

- Unity project located in `D:\Unity Projects\Graffiti`.
- Unity Editor version: `6000.6.7f1`.
- The project uses URP: a Universal Render Pipeline asset is assigned in Graphics Settings, and pipeline assets are also assigned to the quality levels. It includes packages such as Cinemachine, Input System, TextMeshPro/UI, Timeline, AI Navigation, and Unity Test Framework.
- A Unity MCP package (`com.ivanmurzak.unity.mcp`) is installed.
- Project assets include `Assets\ZonaShow`, `Assets\Malbers Animations`, `Assets\Multiplayer-Chat-using-Netcode-for-Gameobjects-with-Unity-main`, `Assets\Plugins`, and `Assets\Scenes`.
- The CW plugins include `PaintCore`, intended as a reusable engine for painting on arbitrary surfaces, plus `PaintIn3D` and `CW.Common`.

## Asset naming

- Use the following general structure: `<type>_<project>_<category>_<name>[_variant][_number]`.
- Use PascalCase for descriptive segments and keep prefixes and channel abbreviations in uppercase.
- Separate logical segments with `_`; do not combine variant, channel or version information into one unstructured segment.
- Primary asset prefixes:
  - `SM` — Static Mesh.
  - `SK` — Skeletal Mesh.
  - `M` — Material.
  - `T` — Texture.
  - `P` — Prefab.
  - `S` — Scene.
  - `A` — Audio.
- Project and category abbreviations:
  - `ZS` — Zona Show.
  - `BLK` — Blockout.
  - `ENV` — Environment.
  - `CHAR` — Character.
  - `VFX` — Visual effects.
- Materials use `M_<project>_<category>_<name>[_variant][_number]`.
  - Examples: `M_ZS_BLK_Atlas`, `M_ZS_BLK_Atlas_Red`, `M_ZS_BLK_Atlas_Red_01`, `M_ZS_ENV_FloorConcrete`, `M_ZS_CHAR_Player`.
- Prefer the material's function or visual family over implementation details. `Atlas` is appropriate when the material represents a reusable color atlas; it is not a replacement for the variant or the category.
- Static Meshes use `SM_<project>_<category>_<name>[_variant][_number].fbx`.
  - Examples: `SM_ZS_ENV_WallBrick_01.fbx`, `SM_ZS_BLK_Cube_01.fbx`, `SM_ZS_PROPS_Bench_Wood_01.fbx`.
- Skeletal Meshes use `SK_<project>_<category>_<name>[_variant][_number].fbx`.
  - Examples: `SK_ZS_CHAR_Player_01.fbx`, `SK_ZS_CHAR_DogFila_01.fbx`.
- Distinguish generated Unity assets from source files by folder and type, not only by name. Imported Unity meshes may retain or receive the mesh prefix automatically, while source `.fbx` files keep the same prefix and remain grouped by exporter/origin folders.
- Use an additional type prefix for special mesh categories when needed:
  - `COL` — Collision mesh or simplified collision geometry.
  - `LOD` — Explicit level-of-detail mesh.
  - `RIG` — Rig/skeleton-only source file.
- For an environment kit, use semantic names instead of generic names:
  - `SM_ZS_ENV_WallConcrete_Corner_01.fbx`
  - `SM_ZS_PROP_BenchPark_Wood_01.fbx`
- Avoid broad names such as `SM_ZS_OBJ_Thing.fbx` and never use `Final`, `New`, `Copy` or `Fixed` as versions. Use numbered variants or explicit descriptive variants.
- Prefabs use `P_<project>_<category>_<name>[_variant][_number].prefab`.
  - Examples: `P_ZS_ENV_BenchWood_01.prefab`, `P_ZS_CHAR_Player_01.prefab`, `P_ZS_VFX_Fire_Bonfire_01.prefab`.
- A prefab name should describe the reusable object or actor, not its placement or implementation state.
- Use descriptive variants for intentionally different visual or gameplay configurations:
  - `P_ZS_PROP_BenchPark_Wood_01.prefab`
  - `P_ZS_PROP_BenchPark_Metal_01.prefab`
- Reserve `_01`, `_02` and subsequent numbers for concrete variants or repeated asset configurations. Do not use `_Copy`, `_Backup`, `_New` or `_Final`.
- Texture names use `T_<project>_<category>_<name>[_variant]_CH[_number]`, where `CH` identifies the texture channel or purpose.
  - Examples: `T_ZS_BLK_Atlas_01_C`, `T_ZS_BLK_Atlas_01_N`, `T_ZS_BLK_Atlas_01_ORM`.
  - Common channels: `C` — Base Color; `N` — Normal; `ORM` — Occlusion/Roughness/Metallic packed texture; `M` — Metallic; `R` — Roughness; `AO` — Ambient Occlusion; `H` — Height; `D` — Displacement.
- When the asset is already scoped inside a project or category folder, project/category prefixes may be omitted. They should be retained when assets need to be searched or reused outside those folders.

## Gameplay tags

- Objects that provide uneven walking surfaces must use the Unity tag `Stair` exactly; Unity tag names are case-sensitive.
- Apply `Stair` to stairs and irregular walkable surfaces, including debris, small rocks and similar geometry used to improve Malbers movement on uneven terrain.
- The tag should describe movement behavior, not visual category. A staircase made of rock remains `Stair` if it is intended to be traversed as uneven terrain.

## Third-party tools and plugins

- Document source or asset changes to third-party tools in this context, noting the affected tool/file, what changed, and why. Prefer project-specific prefab variants over editing vendor originals. Keep a separate summary for larger plugin overviews.

### Vendor source changes

- PaintCore: `Assets\Plugins\CW\PaintCore\Required\Scripts\CwColor.cs` replaces `[SerializeField]` on the nested `Contribution` class with `[System.Serializable]`; the original attribute caused compiler error CS0592.
- Malbers Animations: `Assets\Malbers Animations\Common\Scripts\Animal Controller\ComboManager.cs` makes `ActiveComboSequence` return `null` if there is no active combo. `OnModeEnd` checks for a missing sequence, but its former property accessed `ActiveCombo.CurrentSequence` before that check and threw when a combo was not selected. This guard was exercised during an attack-release test without reproducing the exception.
- ZsCharacterController: `Assets\ZonaShow\zs Character Controller\Common\Scripts\Weapons\Scripts\MShootable.cs` guards `ProjectilePool?.Clear()` in `OnProjectileChanged` so switching projectiles at runtime works when projectile pooling is disabled (`poolSize = 0`).

### PaintBall prototype

- Scene: `Assets\ZonaShow\Scenes\1 - PlayGround Empty Controller.unity` equips `Steve Player` with `Assets\ZonaShow\Prefabs\Bow PaintBall.prefab`. The variant fires `Assets\ZonaShow\Prefabs\Paint Ball Projectile.prefab`, adapted from PaintIn3D's “Paint Ball Throwing” demo with Malbers `MProjectile` and PaintIn3D `CwPaintDecal`/`CwHitCollisions`. It uses no projectile pool because the projectile is destroyed on impact. `Assets\ZonaShow\Prefabs\Paint Surface.prefab` is the demo paintable mesh, positioned at `(3, 0, 5)` with scale `(0.6, 0.6, 0.6)`.
- Startup and hit bridge: `Assets\ZonaShow\Scripts\PaintBallBowStartup.cs` initializes/equips the configured bow without duplicating the manager's scheduled reset; immediately before firing it re-enables `MProjectile`, `CwPaintDecal`, and `PaintBallProjectilePainter`. `Assets\ZonaShow\Scripts\PaintBallProjectilePainter.cs` forwards `MProjectile.OnRayCastHit` into PaintIn3D's hit cache. The physical `CwHitCollisions` listener stays disabled to prevent duplicate painting.
- Spaceship target: `Space Ship Surface` uses the Spaceship mesh and project copy `Assets\ZonaShow\Spaceship Paint.mat` of the Bricks material. `_UseUV2 = 0` makes `_MainTex` use UV0, matching the paintable mesh's Primary UV channel. Its paint group is 90, matching the projectile decal; it is positioned at `(0.5, 0.9, 7)` in front of the player's runtime spawn `(0, 0, 0)`. UV2 generation remains enabled on the source model but is not used for this setup. The working `01 Basic Setup` scene was the reference for painting `_MainTex` with Primary UV.
- Controls: the player's Malbers weapon inputs are `Action2` to aim and `Action1` to attack.
- Validation limits: a controlled `FireProjectile` test previously changed 260 of 16,384 sampled texture pixels, including 235 yellow paint pixels. A later check confirmed the pre-fire callback restores disabled projectile components and a test raycast hit queues PaintIn3D commands. A complete physical-input shot and a final texture readback after that activation fix have not been verified.

- See `Resumo PaintCore.md` for the plugin overview and license notes.

### Enemy prototype (Option A)

- Prefab: `Assets\ZonaShow\Prefabs\P_ZS_CHAR_Enemy_01.prefab` (variant of `Assets\ZonaShow\zs Character Controller\Animal Controller\Human\Steve AI Enemy.prefab`, using the `ZsCharacterController` namespace). Placed in `Assets\ZonaShow\Scenes\LVL_ZS_AbandonedWarehouse.unity` under `────────── Characters ──────────`.
- Option A layout: `Simple Follow` child (active) runs `ZsCharacterController.FollowTarget` + `Assets\ZonaShow\Scripts\Enemy\ZsEnemyVision.cs` (no NavMesh required). `AI Control and Brain` child (`NavMeshAgent` + `MAnimalAIControl` + `MAnimalBrain` wired to `Eyes`) is pre-configured and disabled for later stealth/NavMesh migration. `Assets\ZonaShow\Prefabs\zs Character Controller.prefab` also has `AITarget` attached.
- Health & Bow damage: Enemy `Stats` Health is `100`. `Bow PaintBall.prefab`, `Bow Collectable PaintBall.prefab`, and `Paint Ball Projectile.prefab` (`Assets\ZonaShow\Scripts\Weapons\ZsPaintBallProjectile.cs`, `KeepValues = false`, trigger collider, `SphereCastAll` sweep) deal `50` base damage and penetrate any number of enemies (prioritizing headshots and hitting each enemy once per pass while still stopping/painting on solid walls); root `MDamageable` applies `1x` (`50` torso) and `R_Head`'s `MDamageable` applies `2x` (`100` headshot instant kill). Root `CapsuleCollider` stops below head height (`y = 1.48`).
- Player-enemy & item pass-through: `ProjectSettings/DynamicsManager.asset` ignores physics collisions between `Animal` (20) ↔ `Enemy` (23), `Animal` (20) ↔ `Item` (30), and `Enemy` (23) ↔ `Item` (30) so players and enemies pass cleanly through each other and collectable items while bow SphereCasts (`LayerMask`), `MPickUp` (`Ignore Raycast` ↔ `Item`), and floor physics (`Default` ↔ `Item`) continue working.
- Flash distraction ammo & Chat commands: `Assets\ZonaShow\Prefabs\P_ZS_VFX_FlashProjectile_01.prefab` (`Assets\ZonaShow\Scripts\Weapons\ZsFlashProjectile.cs`) detonates a flash burst on impact that calls `ZsEnemyVision.FlashDistract(...)`, immediately zeroing awareness/pursuit and briefly blinding enemies in range. `Assets\ZonaShow\Scripts\Weapons\ZsBowAmmoController.cs` on `zs Character Controller.prefab` switches the equipped bow between `Paint Ball Projectile.prefab` and `P_ZS_VFX_FlashProjectile_01.prefab`. `Assets\ZonaShow\Prefabs\P_ZS_UI_Chat_01.prefab` (extracted from `Main.unity` into `LVL_ZS_AbandonedWarehouse.unity`, anchored bottom-left) drives `ChatManager.cs` with `T` to focus/type, locking player `InputSource` while typing, and supporting `/ammo flash` and `/ammo regular`.
- Overhead HUD: `Enemy Status HUD` child uses `Assets\ZonaShow\Scripts\Enemy\ZsEnemyStatusHUD.cs`, `Assets\ZonaShow\UI\T_ZS_UI_WhitePixel.png`, and `Assets\ZonaShow\Materials\M_ZS_UI_AlwaysOnTop.mat` (`Assets\ZonaShow\Shaders\ZS_UI_AlwaysOnTop.shader`, `ZTest Always`, `Queue = Overlay`) to display Health (top) and Vision/Awareness (bottom) with camera billboarding, distance-compensated scaling, and visibility through walls.
- Player combat, contact attack & debug hacks: `Assets\ZonaShow\Scripts\Player\ZsPlayerCombatStatus.cs` (100 HP, 5s initial spawn invincibility for both health and enemy detection, adjustable 5m wall-safe knockback, 1s invulnerability shield with translucent cyan bubble VFX) + `Assets\ZonaShow\Prefabs\P_ZS_UI_PlayerHUD_01.prefab` (`ZsPlayerHealthHUD.cs`, top-left HP + shield bar + 3-circle Threat Level indicator + grenade cook fuse bar). `Assets\ZonaShow\Scripts\Enemy\ZsEnemyContactAttack.cs` on `P_ZS_CHAR_Enemy_01.prefab` triggers Malbers `Attack1` animation and deals `50` contact damage (`FollowTarget.stopDistance = 0.75`). `ChatManager.cs` adds `/hack health <int>`, `/enemy <ID>` (`ZsEnemyRegistry.asset`: `E01`), and `/item <ID>` (`ZsItemRegistry.asset`: `I01` Arco PaintBall, `I02` Estilingue, `I03` → Granada PaintBall; `E03` reserved for Enemy 3).
- Threat Levels (0–3), Peaceful Dialogue & Cookable PaintBall Grenade (`I03`): `Assets\ZonaShow\Scripts\Player\ZsThreatLevel.cs` + `Assets\ZonaShow\Scripts\Weapons\ZsWeaponThreatTag.cs` compute live threat tier from equipped weapon (`0` unarmed Peaceful, `1` Non-Lethal Slingshot or Bow `ammo flash`, `2` Lethal Bow `ammo regular`, `3` Explosive Grenade). At Level 0 (and unalerted), `ZsEnemyVision` ignores the player and `Assets\ZonaShow\Scripts\Enemy\ZsEnemyDialogue.cs` + `Assets\ZonaShow\Prefabs\P_ZS_UI_Dialogue_01.prefab` (`ZsSimpleDialogueUI.cs`) enable `[E]` single-screen dialogue; if already alerted, holstering only returns to peaceful after evasion. `Assets\ZonaShow\Scripts\Enemy\ZsEnemyThreatCombat.cs` escalates enemy attacks to ranged `50`-damage shots at Level 2 and grenade throws at Level 3. `Assets\ZonaShow\Prefabs\Grenade Collectable PaintBall.prefab` (`ZsGrenadePickup.cs`, single-use `1` per pickup) + `ZsPlayerGrenadeController.cs` (implements `IThrower`, wired to native `MDisplayTrajectory` + `LineRenderer` + `Cross.mat` `Hit Point` + `Aim`, suppressing unarmed `Attack1`/`Block` modes so no punch plays) + `Assets\ZonaShow\Prefabs\P_ZS_VFX_PaintGrenade_01.prefab` (`ZsPaintGrenade.cs`) provide an equippable single-use cookable sphere grenade exploding with PaintIn3D PaintBall decals and splash VFX.

## Current conversation context

- The user wants this file to preserve project context and be updated as we learn or make meaningful changes across the project.
- Although the project is configured to use URP, the user expected it to be using Unity's Built-in Render Pipeline. Whether that expectation is a desired change or just a mistaken assumption is not yet confirmed.
- The project has a `ChatManager` script at `Assets\ZonaShow\Scripts\ChatManager.cs` (prefab `Assets\ZonaShow\Prefabs\P_ZS_UI_Chat_01.prefab`). It displays messages in a bottom-left `VerticalLayoutGroup`, focuses with `T`, submits via `TMP_InputField.onSubmit` / `Return` (supporting both Legacy Input and Unity Input System), locks player `InputSource` while typing, and executes commands requiring a leading `/` (`/ammo flash`, `/ammo regular`, `/hack health <int>`, and `/enemy <ID>`).
- The ZonaShow scripts currently include `ChatManager.cs`, `ChatMessage.cs`, and `ZsAnimal\ZsAnimal.cs`. This is not a complete inventory of the project.

## Markdown documents

- Project planning and context documents are in `Context\`:
  - `Context.md` — project context.
  - `Resumo PaintCore.md` — overview of PaintCore, its role in the CW painting plugins, project integration, and license notes.
  - `Resumo Malbers Animal Controller.md` — practical summary of Malbers Animal Controller.
  - `Mecanicas\` — per-mechanic design and implementation reference documents:
    - `Mecanicas\IA_e_Combate.md` — AI (stealth, detection, evasion, states) and combat rules (health, hitboxes, ammo, gadgets, enemy HUD).
    - `Mecanicas\Debugs_e_Game_Manager.md` — Game Manager responsibilities, debug chat, ammo hacks (`/ammo flash`, `/ammo regular`), and planned cheat/telemetry tools.
    - `Mecanicas\Mascaras.md` — Mask system (~20 planned masks, starting with Dog mask), Unity architecture (`ZsMaskDefinition`/`ZsMaskRegistry`/`ZsPlayerMaskController`), Blender rig/weight groups pipeline (`MSK_root` + secondary bones), and character João (`Steve` mesh adjustment + pelvis +15% + `MaskSocket`).
  - `Backlog\` — project backlogs, prototype scope (`Zonashow - Prototipo.md`), mechanics notes (`Zonashow - Mecanicas.md`), and market study.
  - `GDD_Craft_Again.md` — earlier game design document.
  - `GDD_Zona_Show.md` — Zona Show GDD.
- Unity MCP skill documentation is in `.claude\skills\` (`SKILL.md` files).
- The multiplayer chat example has its README at `Assets\Multiplayer-Chat-using-Netcode-for-Gameobjects-with-Unity-main\README.md`.

### Checklist prioritization

- Prioritize checklist items implicitly through their order (most important at the top, least important at the bottom, within each category when categorized).
- Keep priority hidden: do not add explicit priority labels/tags (such as `[P0]`–`[P3]`, High/Medium/Low) or priority legends, and preserve the plain `- [ ]` checklist format.

## Maintenance

- Never delete files or folders inside `Context\`. Their contents may be updated, but the files themselves must be preserved; if a document seems obsolete, keep it rather than deleting it.

Update this document when the user shares durable project decisions, when implementation work meaningfully changes the architecture, workflows, or important behavior, and whenever a third-party tool or plugin is modified. Keep confirmed facts separate from assumptions, and avoid recording transient debugging details.
