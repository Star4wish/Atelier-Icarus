# Changelog

## 0.7.0 (PROTOTYPE-ALPHA) - 2027-01-01

### Phase 5 (Multi-Planet Stress, Real Dark Fog Combat, B→A Voucher Migration, 3D VFX & Talent Review)
- **Multi-planet tick & real sorter chain**: Fixed `Plugin.Update()` to tick `CalibrationStationComponent` and `AlchemyWorkshopComponent` across every loaded factory in `GameMain.data.factories`. Added `MultiPlanetStressSelfTest` and fixed `MpfSurface` offset scaling + wind-planet selection. Verified live on `TESTMD` across two solid planets (`#103` Ocean + `#106` Desert, real Wind Turbine power, real sorter chain `storage -> sorter -> calibration station -> sorter -> storage`, `409 ticks / 6.95s`, `PASS`, `0` errors). Added Core `MultiWorkshopStressTests`.
- **Real Dark Fog combat & skill hotkey feedback**: Wired real-combat telemetry counters into `CombatPatches` and `DarkFogLootBridge`, added `UIRealtimeTip.Popup` activation tips in `CombatKeyRuntime.TryActivateSkillWithTip`, and added `RealDarkFogCombatSelfTest`. Verified live against a real ground base on `TESTMD` (`31` real kills incl. base core, `xpDelta=155` triggering level `1→2`, milestone `hive.first.Ocean`, `lootDelivered=11`, `4` active skills triggered).
- **B→A voucher migration completed**: Retired all 28 B-stage manufacturing-table voucher recipes from `RecipeRegistration` (Replicator `炼金工房` tab is now a clean **17** recipes: 15 equipment + Calibration Cauldron + Alchemy Workshop, `0` duplicates, `bStageRecipes=0`). Retained native techs `#9219`/`#9220` (`221/221` save compat) and gated crown/prism/codex recipes directly in the A-stage Alchemy Workshop. Added 5 vanilla starter reagents (`reagent.vanilla.*`: iron/glass/copper/silicon/prism) with a "Deposit Basic Reagents" button in the workshop UI and aligned all `ComponentPiece` element digits (`4/1/3/2/5`). Marked `VoucherTransitionCatalog` `[Obsolete]`.
- **3D building animations & VFX**: Added `AtelierBuildingVfxManager` (`[Visuals] EnableBuildingVfx = true`, local-planet only, `180 m` distance culling, zero colliders, safe shader fallback chain resolving `Sprites/Default`). Calibration Cauldron `#9658` gains a spinning astrolabe ring, 8 rising arcane orbs, and a pulsing ground rune ring (amber-red when output blocked); Alchemy Workshop `#9905` gains an orbiting starlight halo + 3 floating synthesis shards, 8 rising elemental sparks, and 4 corner crystal glows. Verified live with paired daylight screenshots and clean `vfxRigsEnd=0` teardown.
- **Talent tree review document**: Added `docs/TALENT_TREE_REVIEW.md` cataloging all 219 talent nodes + 2 independent techs (`#9219`/`#9220`), current formulas, discrepancies, and an 8-item user decision checklist. Icon redraws remain deferred per user request.
- **Core unit tests**: `1058 passed / 0 failed`; Release build: `0 warnings / 0 errors`; live-verified on DSP `0.10.35.29659`.

### Phases 2–4 (3D Upgrade, A-Stage Finalization, MechDawn Avoidance & Combat Closure)
- Upgraded both custom 3D buildings with richer geometry and brighter outdoor PBR textures:
  `alchemy_workshop` (11,455 vertices / 16,050 triangles) and `calibration_cauldron`
  (11,811 vertices / 18,480 triangles). Switched `AtelierDspmModelLoader` to prefer non-Storage
  `PBR Standard` templates (`VF Shaders/Forward/PBR Standard Black Vertex Rotate`).
- Finalized all 31 A-stage alchemy recipes with progressive cycle/power/slot/catalyst values and
  thematic 3x3 hinted boards. Added top-level `AlchemyPieceCatalog` covering all 3 `alchemy.base.*`
  intermediates and all 8 Dark Fog carriers. Cleared all remaining draft labels from the workbench UI.
- Shifted the lower-half Atelier talent tree region down by `-28f` (`Y=-62..-126.32`) to give
  Mechanical Dawn techs `3993`/`3994` (`Y=-55`) full clearance (`page1VisibleTechs=325;
  page1CollisionPairs=0`).
- Added live active combat skill runtime (`CombatKeyRuntime.TryActivateSkill`,
  `DescribeActiveStatus`), `combat-activate-skill` Interop command, `Alt+1..5` hotkeys
  (`[Combat] EnableSkillHotkeys = true`), and end-to-end `DarkFogCombatLiveSelfTest`.

### Wave C
- Added verified Dark Fog elite/boss prototype mapping for DSP 0.10.35.29642: boss `8101`, `8120`;
  elite `8111`, `8112`, `8116`, `8119`, `8130` (7 mappings from the live 31-prototype `LDB.enemies`
  capture). The default prototype table stays empty until explicitly registered.
- Registered and logged the verified mappings from `DataPostLoad`.
- Refreshed the startup runtime-stage banner for v0.7.0 (241 items, 2 custom 3D buildings, 219 native
  talent technologies, 39 combat key effects, 7 verified Dark Fog mappings, real tuning-catalyst
  consumption).
- Debug preview placement now relocates to a clear dry-land spot on the sunlit hemisphere when the player
  stands in shadow, while keeping the existing player-vicinity search as fallback.
- Added Thunderstore/r2modman packaging scaffolding: `manifest.json`, README, changelog and a
  `tools/pack-thunderstore.ps1` packer.

### Wave B
- Implemented all 39 combat key talent effects in Core and runtime: shield absorption, shield prism
  energy, emergency shield restore, damage reduction, immunity, lethal protection and 10 active skills.
- Registered `alchemy.base.neutralizer`, `alchemy.base.essence` and
  `alchemy.base.tuning-catalyst`, bringing the item count to 241.
- Enabled real tuning-catalyst consumption in the Alchemy Workshop; missing catalysts fail cleanly
  without changing inventory.
- Added one-shot `LDB.enemies` prototype diagnostics and old-tech collision details.
- Completed TESTMD live self-tests: talent milestones, loot backend, combat keys and content counts.

### Wave A
- Added the Alchemy Workshop `#9905` 3D model (`alchemy_workshop`, 10,139 vertices / 14,082 triangles).
- Generated 5 new building/base-item icons.
- Fixed the Mecha window equipment button overlapping the native close button.
- Rebalanced the Alchemy Workshop build recipe and fixed the workbench layout and text overflow.
- Added clear-spot search to the debug preview so buildings are not placed inside existing entities.

### Verification
- Core unit tests: 1033+ passed / 0 failed.
- Release build: 0 warnings / 0 errors.
- Live-verified on Dyson Sphere Program 0.10.35.29642.
