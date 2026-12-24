using System.Reflection;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Tests.Effects;

/// <summary>A static model with morph clips, built in memory: a quad that slides along X, one unit of its size a shape.</summary>
internal static class MorphModels
{
    /// <summary>The clip whose key at <c>k</c> seconds puts the quad at X = 10 × k, for k from 0 to 3.</summary>
    public const string Slide = "slide";

    /// <summary>As <see cref="Slide"/>, a shape being held until the next key.</summary>
    public const string Jump = "jump";

    /// <summary>
    /// The model, whose quad is 2 units wide around the origin. With a <paramref name="device"/> its buffers are made there;
    /// without one nothing of it can be drawn.
    /// </summary>
    public static StaticModel Create(GraphicsDevice device = null, Color? color = null)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone } };
        mesh.SetData(
            [
                new VertexPositionNormalTexture(new Vector3(-1f, -1f, 0f), Vector3.UnitZ, new Vector2(0f, 1f)),
                new VertexPositionNormalTexture(new Vector3(-1f, 1f, 0f), Vector3.UnitZ, Vector2.Zero),
                new VertexPositionNormalTexture(new Vector3(1f, 1f, 0f), Vector3.UnitZ, new Vector2(1f, 0f)),
                new VertexPositionNormalTexture(new Vector3(1f, -1f, 0f), Vector3.UnitZ, Vector2.One),
            ],
            [0u, 1u, 2u, 0u, 2u, 3u]);
        if (color is { } vertexColor)
        {
            mesh.SetColors([vertexColor, vertexColor, vertexColor, vertexColor]);
        }

        var targets = new StaticMorphTarget[3];
        for (int index = 0; index < targets.Length; index++)
        {
            Vector3 delta = Vector3.UnitX * 10f * (index + 1);
            targets[index] = new StaticMorphTarget($"x{index + 1}", null, [delta, delta, delta, delta], null);
        }

        mesh.SetMorphTargets(targets);
        var model = new StaticModel { Name = "Slider", RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0 } };
        model.Meshes.Add(mesh);
        model.MorphClips.Add(new StaticMorphClip(Slide, 3.0, [new StaticMorphChannel(["Root"], AnimationInterpolationMode.Linear, Keys())]));
        model.MorphClips.Add(new StaticMorphClip(Jump, 3.0, [new StaticMorphChannel(["Root"], AnimationInterpolationMode.Step, Keys())]));
        if (device != null)
        {
            mesh.Initialize(device);
        }

        // The buffers are made above, or cannot be: the component must not make them again.
        typeof(StaticModel).GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, true);
        return model;
    }

    private static StaticMorphKey[] Keys()
    {
        var keys = new StaticMorphKey[4];
        for (int index = 0; index < keys.Length; index++)
        {
            keys[index] = new StaticMorphKey(index, index == 0 ? default : new StaticMorphWeights([index - 1], [1f]));
        }

        return keys;
    }
}
