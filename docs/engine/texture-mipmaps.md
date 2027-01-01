# Texture mipmaps from the loader

> **Status:** Implemented
> **Verified against:** `14837dac0`; the release of the source image against `7c8fb2396` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How `Texture2DLoader.GenerateMipmaps` and the `generate_mipmaps` field of a `.texture` asset build a CPU mipmap chain through `MipmapChain`, with limits and the device check in the static shadow demo.
> **Code:** `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs`, `CasaEngine/Framework/Assets/Loaders/MipmapChain.cs`, `CasaEngine/Framework/Assets/Textures/Texture.cs`

`Texture2DLoader` can build the mipmap chain of the textures it loads. Decision: ADR-0101, and ADR-0124 for the `.texture` asset field. Related: ADR-0100 (a tiled detail texture needs mipmaps at a distance).

## Loading with mipmaps

```csharp
var loader = new Texture2DLoader { GenerateMipmaps = true };
var texture = (Texture2D)loader.LoadAsset(path, assetContentManager);
// texture.LevelCount == floor(log2(max(width, height))) + 1
```

`GenerateMipmaps` is **false by default** (one level, as `Texture2D.FromStream` returns it). When true:

- level 0 is the decoded image, bit for bit;
- level `i` has `max(1, width >> i)` x `max(1, height >> i)` pixels (the MonoGame convention), down to 1 x 1;
- each level is the 2 x 2 box average of the previous one, per channel, rounded to the nearest value; alpha is straight (not premultiplied) and averaged like the colour channels; on an odd dimension the last row or column is not sampled; on an axis of length 1 the block is 1 pixel wide;
- the format is `SurfaceFormat.Color`;
- the cost is load time (read back, CPU average, upload) and about +33 % video memory.

## Asking for the chain from a `.texture` asset

A game that loads its textures by id, from assets, sets `generate_mipmaps` in the `.texture` file (ADR-0124). Origin of the example: the ids and the `sampler_state` of `TextureJson` in `CasaEngine.Tests/EditorServices/TextureAssetDocumentTests.cs`, with the name changed and `generate_mipmaps` added. The ten keys of `sampler_state` are all read with no check for a missing key (`JsonHelper.GetSamplerState`, called by `Texture.Load`), so all of them are required; a missing one makes the load fail and `AssetLoader<T>` returns `null` (see [assets.md](assets.md)).

```json
{
  "id": "0e470a8a-1582-5839-9a0c-96d2adc604eb",
  "name": "Car.Paint.Texture",
  "texture_asset_id": "a4f6260f-45cc-58b4-9d69-de59ac8e43ef",
  "generate_mipmaps": true,
  "sampler_state": {
    "texture_filter": "Linear",
    "address_u": "Clamp",
    "address_v": "Clamp",
    "address_w": "Clamp",
    "border_color": { "r": 10, "g": 20, "b": 30, "a": 255 },
    "max_anisotropy": 4,
    "max_mip_level": 3,
    "mip_map_level_of_detail_bias": 0.5,
    "comparison_function": "Less",
    "filter_mode": "Comparison"
  }
}
```

- The field is optional and false when absent: a file without it loads with `Texture.Resource` as the shared image at one level.
- When true, `Texture.GenerateMipmaps` is true and `Texture.Load(AssetContentManager)` builds the chain once: it reads the level 0 pixels of the image and creates its own `Color` texture with the full chain (`MipmapChain.UploadChain`). `Texture.Resource` is that owned texture; later `Load` calls (materials, meshes, sprites, tile maps share a `Texture`) leave it as it is.
- An image already in the cache (a sprite uses it, or it was loaded before) is not modified: the texture takes it, copies it and gives it back, and its other users still see one level.
- An image nothing else loaded is read for the copy only and disposed before `Load` returns; it is never cached. Whoever loads the same image later reads the file again, as do two `.texture` files with mipmaps on one image. The graphics driver reclaims the memory of the disposed image at the next `Present`.
- `Texture.Dispose` frees the owned texture. After a device loss, `OnDeviceReset` rebuilds the chain from the image by the same rule.
- The image must be `SurfaceFormat.Color`; otherwise `Load` throws an `InvalidOperationException` naming the texture asset and the image asset.
- The serializer (`EditorAssetJsonSerializer`) writes the field only when it is true. The `.texture` document of the editor does not edit it: set it in the file; saving the document keeps it.
- Cost: the same as `Texture2DLoader.GenerateMipmaps` (read back, CPU average, upload, about +33 % video memory), paid once per texture at load time.

## Refreshing the levels of a texture painted at runtime

Create the texture with `mipMap: true`, paint level 0 into a `Color[]`, then upload the chain:

```csharp
var texture = new Texture2D(device, w, h, mipMap: true, SurfaceFormat.Color);
Color[] pixels = new Color[w * h];
// ... paint pixels ...
MipmapChain.UploadChain(texture, pixels);   // level 0 and every level below
```

`MipmapChain` (namespace `CasaEngine.Framework.Assets.Loaders`) also exposes the pure part, usable without a graphics device:

| Member | Role |
|---|---|
| `GetLevelCount(width, height)` | `floor(log2(max(width, height))) + 1` |
| `GetLevelSize(size, level)` | `max(1, size >> level)` |
| `ComputeNextLevel(source, width, height)` / span overload | one level from the previous one |
| `ComputeLevels(level0Pixels, width, height)` | the whole chain (entry 0 is the array passed in) |
| `UploadChain(texture, level0Pixels)` | writes the chain into a `Color` texture made with `mipMap: true` |

The array-returning methods allocate; call them at load time or on an occasional repaint, not every frame.

## Limits

- Only `SurfaceFormat.Color` textures. Mipmaps stored in files (DDS) are not read by this loader.
- The cube map loader is not concerned.
- The sampler state of the material decides whether the levels are used (linear mip filtering, anisotropic).

## Checking it on a real device

`StaticShadowValidationDemo` with `CASAENGINE_SHADOW_DEMO_MIPMAP_CHECK=1` writes a 37 x 19 PNG and a 64 x 32 TGA to a temporary folder, loads them with `GenerateMipmaps = true`, logs the level count and every level size, compares level 0 with `Texture2D.FromStream` and every level with the CPU chain read back from the device, logs `verdict=PASS|FAIL` and deletes the files. Start it with `CASAENGINE_START_DEMO="Static shadow validation demo"`; the lines are in the demo's `log.txt`.

This check was not replayed for this page (the `manual check missing` value of the header): the behaviour described here comes from the code and the tests, and no demo was started.
