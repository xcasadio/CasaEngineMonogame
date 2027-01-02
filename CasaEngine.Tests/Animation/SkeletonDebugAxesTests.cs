using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public sealed class SkeletonDebugAxesTests
{
    [Fact]
    public void TheAxesOfAJoint_AreDrawnTowardTheirPositiveDirections()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new GameComponentCollection());
        var lines = new Line3dRendererComponent(game);
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        var pose = new SkeletonPoseModel(skeleton);
        pose.UpdateFromLocalPose(new SkeletonPoseLocal(skeleton));

        SkeletonDebugVisualizer.Draw(lines, pose, Matrix.Identity, SkeletonDebugDrawOptions.Default with { AxisLength = 1f });

        var queued = (IList)typeof(Line3dRendererComponent)
            .GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(lines)!;
        var ends = queued.Cast<object>()
            .Select(line => (Vector3)line.GetType().GetProperty("End")!.GetValue(line)!)
            .ToArray();
        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }, ends);
    }
}
