using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.AI;

/// <summary>A steering wall stands where its entity is drawn, at the length authored on it (ADR-0432).</summary>
public sealed class SteeringWallWorldPoseTests
{
    [Fact]
    public void AWallOfAChildEntityUnderAScaledParent_IsWhereTheEntityIsDrawn()
    {
        var parent = new Entity { RootComponent = new TransformComponent { LocalScale = new Vector3(3f) } };
        var child = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) } };
        parent.AddChild(child);
        var wall = new SteeringWallComponent { LocalStart = new Vector2(0f, -1f), LocalEnd = new Vector2(0f, 1f) };
        child.AddComponent(wall);

        ISteeringWallProvider provider = wall;

        Assert.Equal(new Vector2(30f, -1f), provider.SteeringWallStart);
        Assert.Equal(new Vector2(30f, 1f), provider.SteeringWallEnd);
    }
}
