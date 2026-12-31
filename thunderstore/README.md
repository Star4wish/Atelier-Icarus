# Atelier-Icarus (v0.7.0 PROTOTYPE-ALPHA)

Atelier-Icarus adds an alchemy-themed progression layer to Dyson Sphere Program: an Alchemy Workshop, a
Calibration Station, a five-slot equipment system and a four-branch native talent tree.

**Status: PROTOTYPE-ALPHA.** This is an in-development build, not a complete or balanced gameplay release.
Features are live-tested on DSP 0.10.35.29642, but the project still tracks known gaps in its full
development document.

## Requirements

- Dyson Sphere Program **0.10.35.29642** (the version used for live verification)
- **BepInEx 5.4.17** (listed in `manifest.json`)
- **DSPCore 0.3.0** (required; install separately)
- **dot.dsp.mutators 0.4.0** (required; install separately)

`DSPCore` and `dot.dsp.mutators` are not listed in `manifest.json` dependencies because no published
Thunderstore dependency strings are confirmed for them. Install those two mods first, then install this
package. With a mod manager, add them as local/manual dependency installs or place all three mods in the
same profile.

## Installation

1. Install BepInEx 5.4.17 into the game folder (the game's BepInEx 5 setup).
2. Install DSPCore 0.3.0 and dot.dsp.mutators 0.4.0.
3. Install this package.
4. Start the game and create a **new save**.

### New-save-only policy

Atelier-Icarus is **not compatible with existing saves**. Load only a new save created with the mod
enabled. Legacy technology conversion is fixed at 0, and old development test saves may be invalid.
Back up your saves before trying the mod.

## Features (v0.7.0)

- **Replicator `炼金工房` tab** and a shared Atelier recipe page.
- **Two custom 3D buildings**: `calibration_cauldron` (Calibration Station) and `alchemy_workshop`
  (Alchemy Workshop), each with its own embedded `.dspm` model and textures.
- **241 items**, including 3 `alchemy.base.*` materials and custom equipment/talent items.
- **Calibration Station** with power-aware operation, T1-T5 + Legend quality, AIC2 and native TWK02.
- **5-slot Equipment Window** opened with **F7** (main cannon, secondary, shield, armor, thruster).
- **4-branch native talent tree**: 219 native talent technologies plus the `qualityCap999`
  technology and the `prismResearch` gate.
- **Upgrade-page relayout**: 99 hidden / 101 retained vanilla technologies, including the restored
  Drive Engine `2901..2906`.
- **39 combat key talent effects**, including shields, damage reduction, lethal protection and
  10 active skills.
- **7 verified Dark Fog elite/boss prototype mappings** (boss `8101`, `8120`; elite `8111`, `8112`,
  `8116`, `8119`, `8130`), based on the live `LDB.enemies` capture of 31 prototypes.
- **Real tuning-catalyst consumption** in the Alchemy Workshop.
- **Two-view workshop UI** and an inspectable workshop workbench.

## Credits

- **DSPCore** and **dot.dsp.mutators** by their respective authors: the content, tech and mutator
  foundations this mod builds on.
- **BepInEx** team for the mod loader.
- The Dyson Sphere Program modding community for documentation and tooling.

## Notes

- Development status, verification logs and known gaps are tracked in the project's `PROGRESS.md` and
  its full development document.
- This build does not modify or claim ownership of third-party technology positions.
