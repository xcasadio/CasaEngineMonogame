# ADR-0522: The embedded shader compiler is mgfxc 3.8.5.1, the version of MonoGame

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the author's approval of the report on the embedded `mgfxc` (2026-12-25)

## Context

The editor and the converters compile effects with the `mgfxc` of `CasaEngine.Shaders/mgfxc/`. It was 3.8.1.303, unchanged since 2023, while the runtime, the content pipeline and the dotnet tools are MonoGame 3.8.5.1. The same effect compiled by the editor and built by the content pipeline differed: the older compiler declares a matrix such as `World` as 4x4 where the shader reserves three registers, so that setting `World` alone between two draws overwrites the next parameter.

## Decision

- `CasaEngine.Shaders/mgfxc/` holds the files of the NuGet tool `dotnet-mgfxc` 3.8.5.1 needed for the OpenGL and DirectX_11 profiles on Windows x64, unmodified, with their licences (`LICENSES.txt`). They are committed: compiling an effect needs no network and no installed tool.
- A test fails when the version of the embedded `mgfxc.dll` or of its `MonoGame.Framework.dll` differs from the MonoGame the engine runs on.
- The format version of the derived effect file (`.cfx`) is 2. A file of version 1 is compiled again by the editor when the project opens, and refused by the runtime.
- `ShaderCompiler` runs `mgfxc` from the folder of the source and gives it the file name only: this compiler writes the source path into the compiled code.

## Rebuilding the folder

1. Download `https://api.nuget.org/v3-flatcontainer/dotnet-mgfxc/<version>/dotnet-mgfxc.<version>.nupkg` into a new empty folder, check it with `dotnet nuget verify`, and extract it.
2. From `tools/net8.0/any/`, copy `mgfxc.dll`, `mgfxc.deps.json`, `mgfxc.runtimeconfig.json`, `MonoGame.Framework.dll`, `MonoGame.Tool.Dxc.dll`, `SharpDX.dll`, `SharpDX.D3DCompiler.dll` and `runtimes/win-x64/native/mojoshader.dll`, keeping the sub-folder of the last one.
3. Update `LICENSES.txt`: `LICENSE.txt` of the MonoGame commit named in the `.nuspec`, the SharpDX licence and the MojoShader licence.
4. Check that it runs with `NUGET_PACKAGES` set to an empty folder: `dotnet <folder>/mgfxc.dll <effect>.fx <output> /Profile:OpenGL`.

The package used (3.8.5.1, commit `5e9fe9b100ffa67026dff97cc8adffae1414534e`): SHA-256 `c73db0d92c7efb48c53e7acd1acc062869f58198efd8988ee7d1f1ebdf00ca61`, SHA-512 (base64) `mzgb0yAb5bvyXqzFZ+toi/KgTVwQJMEaMesYCUGP/yVDABGsZQpKGhTXbK+SKhlfxvrjA2gzV6zjMBB57iklBA==`.

## Consequences

- The folder is about 2.3 MB (4.1 MB before). It supports Windows x64 only, as before (the old folder held only the Windows x64 MojoShader).
- A project converted earlier must be opened in the editor, or converted again, before a game loads its source effects.
- MojoShader writes the constants of the GLSL with six decimals. A `floor` of an exact division by a constant needs a margin: with 3.8.5.1, `1/128` is written `0.007812`, just under the value, and an exact product floors one level lower. On 2026-12-25 the effects of this repository (engine, demos, `SourceEffectSample`) have no such `floor`: the constant divisors they floor are exact in six decimals (`0.5`, `1/64`), already carry a margin (`PsxQuad.fx`, `ScreenTexelSprite.fx`), or the divisor is a parameter. The effect of the FF7 converter (`battle-swirl.fx`, another repository) has it and is corrected there.
- The three `.fx` of `Projects/RPGDemo/Shaders/` do not compile for OpenGL, with either version (they ask for `vs_4_0`).
