# Deadeye — project context

Formerly "BullsEye" (single Meridian rooftop prototype). Now a full marksmanship game.

## Status (Dec 2026)
- Unity 6000.3.24f1, URP 17.3, legacy Input Manager. Builds cleanly: `Build/Windows/Deadeye.exe` (~188 MB), zip at `Build/Deadeye-Windows.zip`.
- Content:
  - 66 weapons in 12 categories, 46 attachments, 36 levels across 7 environment scenes.
  - 4 operators (Hawk, Viper, Ghost, Frost): third-person by default; aiming switches to the first-person sight picture; V toggles.
  - Free Range mode, Armory with live 3D preview, Operators screen, settings, pause and results.

## Layout
- `ArtSource/GameData/*.py` — weapons, calibers, attachments and levels (single source of truth). Run `python codegen.py ../../Assets/Deadeye/Scripts/Data/Db.Generated.cs`.
- `ArtSource/Blender/*.py` — Blender 4.5 generators: guns, attachments, creatures, props, operators → FBX into `Assets/Deadeye/Resources/Models/{Guns,Attachments,Creatures,Props,Characters}`.
  - Every model has `Origin`, `Front`, `Top` and `Right` empties; Unity re-orients from these (`Assets.Orient`).
- `Assets/Deadeye/Scripts`:
  - `Data`: stats derived from physics.
  - `Weapons`: ballistics (G1-style drag, wind), GunRig, WeaponController.
  - `Player`: controller, CharacterRig (procedural animation + two-bone IK), helicopter/vehicle platforms.
  - `Targets`
  - `Audio`: everything synthesised at runtime.
  - `UI`: code-built uGUI.
  - `Core`: LevelRunner, EnvController, GameState.
- `Assets/Deadeye/Editor`: the `Deadeye` menu.
  1. Configure (URP, template materials, post FX, layers 8=Targets 9=Player).
  2. Download CC0 Poly Haven HDRIs and textures (4 IDs 404 → procedural fallback).
  3. Skies.
  4. Build environment scenes.
  5. Build EXE.
  - `>> DO EVERYTHING` runs all five.

## Known issues / next ideas
- Large stretched UI images need `cullTransparentMesh = false` (done in `UIKit.Image`).
- Tree prototypes log a "Nature/Soft Occlusion" warning (harmless; billboards are disabled by distance).
- Ideas: real recorded gunshot samples, skinned character with mocap, more environments, controller support.
