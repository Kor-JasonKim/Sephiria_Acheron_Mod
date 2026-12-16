# Acheron ultimate radial color transition (phase 6)

Extract at the mod project root. This supersedes `acheron_ultimate_phase6_color.zip` (the global LUT prototype), not the phase 5 afterimages. Back up locally modified `Entry.cs` and `deploy.ps1` before replacement. Other ultimate combat files and all 71 existing PNGs are unchanged.

## Build the shader once

The source is included, but a compiled Windows AssetBundle is not included. Use an activated Unity Editor matching the game's exact Unity version. In PowerShell:

```powershell
Select-String -Path $logPath -Pattern 'Initialize engine version:' | Select-Object -First 1
Unblock-File .\build-ultimate-wave.ps1
Unblock-File .\deploy.ps1
.\build-ultimate-wave.ps1
.\deploy.ps1
```

The shader build script detects Unity version from the default Player.log; optionally use `-UnityVersion` and `-UnityEditor` to supply the exact version and editor executable. Install the matching editor in Unity Hub if needed. A temporary empty Unity project is generated outside the repository. The shader has no URP package include dependency and the editor script builds a StandaloneWindows64 AssetBundle. Actual shader compatibility with the game's renderer still needs verification. The script does not modify game files. Once built, subsequent mod deployments use the bundle without rebuilding it.

Output: `package/assets/fx/ultimate/acheron_ultimate_wave.bundle`. This is now required by deploy.ps1 (71 PNGs + 1 bundle). Only distribute the mod package, not the temporary Unity project/editor scripts. Keep source shader/editor build helper in the source repo. A licensed Unity Editor is needed for the build, not for installing or playing the finished mod.

## Implementation

Uses the game's URP Renderer2D camera sorting layer capture (reflection). The capture boundary is temporarily set to the layer immediately below the highest sorting layer; overlay sorting order 32765, existing afterimages 32766, character 32767. The shader samples the capture and converts pixels inside an expanding aspect-corrected circle to luminance, retaining strong crimson and blending a red ring at the edge. The center is the movement system's planned draw position. Restoration currently uses a uniform fade from 3.65–4.25 s, until the final shatter VFX is implemented.

No change to actual targets, damage weights, hit times, control locks, or 4.5s sequence timeline. The sequence clock starts after visual setup; slow initial bundle load may extend real freeze time slightly. On failure, the radial overlay is skipped, normal colors remain and gameplay continues. No change to post-processing Volume/LUT settings.

Limitations: relies on the 2D renderer providing `_CameraSortingLayerTexture` from the modified capture boundary; reflection field names, texture orientation, render target resolution, and camera compositing are not runtime-verified. Existing effects sampling the original capture boundary may look different during the ultimate. Renderer settings are restored on disposal. Strong red world objects may retain color as well. UI and any world objects drawn above the overlay are unaffected; exact ordering of game HUD and damage particles must be checked in-game. If the overlay is black, pink, offset, upside down, or absent, cancel/finish the ultimate and send the diagnostic logs instead of changing game renderer settings manually.

```powershell
Select-String -Path $logPath -Encoding UTF8 -Pattern '\[AcheronMod\]\[(UltimateColor|UltimateSequence)\]' | ForEach-Object { $_.Line }
```

Check the `Renderer`, `Ready`, `Phase`, `Released` lines and any `Radial setup failed` message. Test circle shape and origin, full coverage at 0.85s, color of blade and afterimages, correct hit labels, recovery at 4.25s and repeat activation. No game DLL/Unity Editor is available in the development container, so this is a source-level implementation, not a tested compiled bundle.
