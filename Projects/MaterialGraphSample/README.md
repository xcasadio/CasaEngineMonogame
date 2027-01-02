# MaterialGraphSample

Materials declared without C# code. `Materials/Bands.matdef` declares a material type, `Effects/Bands.fx` is its effect, written by hand, and three `.material` files set it differently. `MaterialWorld` shows them on three boxes.

| File | Content |
|---|---|
| `Effects/Bands.fx` | Coloured bands that climb the surface, animated by `MaterialTime`. |
| `Materials/Bands.matdef` | The type: a transparent surface with three settings. |
| `Materials/BlueBands.material` | The defaults of the type. |
| `Materials/OrangeBands.material`, `Materials/GreenBands.material` | Other color, band count and speed. |

Open the project in the editor: the effect is compiled into `.cache/effects/`, and **Create Material** on `Bands.matdef` makes a new material of the type. The time of a world does not advance in the editor outside Play, so the bands move in Play and in the material preview only.

A material of a project type casts the solid shadow of its model and fills the scene depth. These materials have `cast_shadows` set to `false`, because their surface lets the scene through.

See [material-definitions.md](../../docs/engine/material-definitions.md). The folder is named for the material graph, which will add its files here.
