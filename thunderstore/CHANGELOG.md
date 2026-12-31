# Changelog

## 0.7.0 (PROTOTYPE-ALPHA) - 2027-01-01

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
