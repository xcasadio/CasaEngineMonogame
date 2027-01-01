using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ParallaxLayers;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Scene.PictureFollowTestRig;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// A parallax layer (ADR-0612) seen by a camera that follows an entity by shifting its picture (ADR-0609): the layer reads the
/// shift in the projection of the view and keeps its share of it.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PictureFollowParallaxLayerTests
{
    private const float Frame = 1f / 60f;

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    [InlineData(0f)]
    public void WhileThePictureFollowsTheTarget_TheLayerKeepsItsShareOfTheWay(float share)
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        var layer = new ParallaxLayerComponent { ViewShare = new Vector2(share) };

        // Twice as far as the hero: the share holds at any depth.
        Vector3 place = At(0f) * 2f;
        rig.World.Update(Frame);
        AssertNear(Vector2.Zero, DrawnAt());

        for (int step = 1; step <= 4; step++)
        {
            var walked = new Vector2(step * 0.3f, step * -0.1f);
            hero.RootComponent.LocalPosition = At(walked.X, walked.Y);
            rig.World.Update(Frame);

            AssertNear(Vector2.Zero, rig.Place(hero));
            AssertNear(walked, rig.Centre);
            AssertNear(-walked * share, DrawnAt());
        }

        Vector2 DrawnAt()
        {
            Assert.True(LayerPlane.TryCreate(place, Vector3.Right, Vector3.Up, out LayerPlane plane));
            RenderFrame frame = RenderFrameFactory.From(rig.Camera);
            Assert.True(layer.TryGetShift(in plane, in frame, out Vector3 shift));
            return rig.Place(place + shift);
        }
    }
}
