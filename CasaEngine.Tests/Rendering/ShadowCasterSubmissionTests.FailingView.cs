using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public sealed partial class ShadowCasterSubmissionTests
{
    private sealed class NoPose : ISkinnedMeshPoseProvider
    {
        public Matrix[] SkinningPalette => null!;
        public Vector4[] DualQuaternionSkinningPalette => null!;
        public bool CanUseDualQuaternionSkinning => false;
        public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration) => null!;
        public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh) => Matrix.Identity;
    }

    // A script that submits one skinned mesh, then fails. The harness plays the game policy: the exception propagates.
    private sealed class FailingScript : GameplayProxy
    {
        private readonly SkinnedMeshRendererComponent _renderer;

        public FailingScript(SkinnedMeshRendererComponent renderer) => _renderer = renderer;

        public override void Draw()
        {
            var mesh = (RiggedModel)RuntimeHelpers.GetUninitializedObject(typeof(RiggedModel));
            GC.SuppressFinalize(mesh);
            _renderer.AddMesh(mesh, Matrix.Identity, new NoPose(), default(SkinningModeSelection));
            throw new InvalidOperationException("broken draw");
        }

        public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world) { }
        public override void Update(float elapsedTime) { }
        public override void OnHit(Collision collision) { }
        public override void OnHitEnded(Collision collision) { }
        public override void OnBeginPlay(CasaEngine.Framework.Scene.World.World world) { }
        public override void OnEndPlay(CasaEngine.Framework.Scene.World.World world) { }
        public override FailingScript Clone() => new(_renderer);
    }

    /// <summary>
    /// Draws, through <paramref name="render"/>, a world with a box and a script that submits a skinned mesh then fails: the
    /// exception leaves, and no mesh stays queued for the next view.
    /// </summary>
    internal static void AssertAFailedViewLeavesNoMesh(Action<RenderView, RenderFrame, IViewFlushableRenderer[]> render)
    {
        var harness = new Harness();
        var skinned = new SkinnedMeshRendererComponent(harness.Video.Game);
        var root = AddBox(harness, Ahead);
        root.Owner!.SetGameplayProxy(new FailingScript(skinned));
        var view = CasaEngine.Tests.Application.HeadlessGameRig.NewView("edit");
        view.World = harness.Video.World;
        var frame = CreateFrame(Shadows(), Sun());

        Assert.Throws<InvalidOperationException>(() => render(view, frame, [harness.Static, skinned]));

        Assert.Equal(0, harness.Static.PendingMeshCount);
        Assert.Empty((IList)typeof(SkinnedMeshRendererComponent)
            .GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(skinned)!);
    }

    // The editor viewport draws through this pipeline: a view that fails must not leave its meshes for the next one.
    [Fact]
    public void AnOverlayViewWhoseWorldDrawFails_LeavesNoMeshInTheQueues()
        => AssertAFailedViewLeavesNoMesh((view, frame, renderers)
            => new OverlayViewPipeline().RenderView(null!, view, in frame, renderers));
}
