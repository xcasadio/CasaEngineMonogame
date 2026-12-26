using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public partial class SceneDepthPrepassGpuTests
{
    /// <summary>ADR-0410: the shape is in the vertices, so the depth pass draws a morphed opaque mesh where the colour pass does.</summary>
    [GpuFact]
    public void AMorphedOpaqueMesh_WritesTheDepthOfItsShape()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            StaticModel model = MorphModels.Create(rig.Device);
            StaticMorphClip clip = model.MorphClips[0];
            using var instance = new StaticMorphMeshInstance(model.Meshes[0], clip, clip.Channels[0], default, loop: false);
            const float distance = 20.0f;
            const int row = Size / 2 * Size;

            // The quad of the base shape covers the whole view; a tenth of a second later it moved by half its width.
            foreach ((double time, bool leftCovered) in new[] { (0.0, true), (0.1, false) })
            {
                instance.Show(time);
                rig.Begin();
                rig.RunStaticPass([rig.StaticItem(instance.Mesh, material, distance)]);
                float[] depth = rig.ReadDepth();

                Assert.Equal(leftCovered, MathF.Abs(depth[row + 4] - distance) < 0.2f);
                Assert.Equal(!leftCovered, depth[row + 4] == Background);
                Assert.True(MathF.Abs(depth[row + Size - 4] - distance) < 0.2f, $"the right side at {time}: {depth[row + Size - 4]}");
            }

            model.Meshes[0].VertexBuffer.Dispose();
            model.Meshes[0].IndexBuffer.Dispose();
        });
    }
}
