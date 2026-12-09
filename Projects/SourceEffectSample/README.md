# SourceEffectSample

A project with no gameplay DLL whose catalogue holds an effect as its text source (ADR-0297): `Effects/Ripple.fx`, asset type `fx`, which includes `Effects/Ripple.fxh`. The effect is a short full-screen effect for the full-screen pass (ADR-0288): it declares `SceneTexture`, `ViewSize` and a parameter of its own, `RippleStrength`.

The project keeps only the source. The tooling compiles it into a derived file, `.cache/effects/Effects/Ripple.fx.cfx`, marked with the SHA-256 of `Ripple.fx` and `Ripple.fxh`. The runtime loads that file for the asset and never compiles; it refuses a missing or stale one. `.cache/` is ignored by git: delete it and the editor writes it again.

## Open in the editor

Open `Projects/SourceEffectSample/SourceEffectSample.json` in the editor.

## What to look at

- When the project opens, `.cache/effects/Effects/Ripple.fx.cfx` appears, and the diagnostics show one message for the effect.
- Save a change to `Effects/Ripple.fx`, then to `Effects/Ripple.fxh`: the editor compiles the effect again and rewrites the `.cfx` (its time stamp and a new message).
- Save a syntax error: the diagnostics show it with its line, and the previous `.cfx` is left as it is. The editor keeps the last good effect for the next acquisition.
- `AssetInfos.json`: the entry `Ripple`, whose `file_name` is the `.fx` source.

## Limit

The project has no gameplay DLL, so nothing starts the full-screen pass: the effect is not shown in Play, and the world only shows its background colour. The tests load the effect from this project instead (`CasaEngine.Tests`, project effect cache and effect loader tests).
