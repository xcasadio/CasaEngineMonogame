
using CasaEngine.Core.Logging;
using CasaEngine.Core.Math;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;


/*  TODO 
//  lots to do still and think about.
// Fix the animations there is a small discrepancy between my animations and visual studios model viewer which also isn't perfect it is irking me.
// link the textures to the shader in the model 
//  a) change the texture for diffuse to a list so a model can allow for multi texturing i dunno how many or if any models actually use this.
//     ... however assimp holds texture arrays for diffuse uv textures and others so it seems to be something that exists ill have to go back and change that.
//  b) add in the normal mapping to the shader. 
//  c) add in a normal map generator algorithm, this would be nice.
//  d) add in heightmapping humm i never actually got around to writing one yet so that will need a seperate test project with a proof of concept effect.
//
// Other kinds of animations need to be added but since these are primarily world space transforms that will be quite a bit easier.
// I just need to decide how to handle it, could even just use the bone 0 transform for that which i have added as a dummy node.
//
// Deformer animations also need to be added i need to do a little more research before i add that 
// Althought the principal is simple.
// I have no idea how assimp intends these deformations to be used as mesh vertice deforms ir bone deforms for example ect...
// 
// Improve the draw method so it draws itself better improve the effect file so i can test the above stuff.
// I suppose i should read things like the specular and diffuse values ect... 
// but this is minor most people will use there own effect pixel shaders anyways.
// Maybe stick the effect into the model.
//
// There is also the notion of were these steps belong some maybe belong in the loader some maybe the model.
// there is also the question of do i want a seperate temporary model in the loader and then a seperate xnb written and read model later on.
// there is also the question of is that even smart at this point and maybe should it just be bypassed altogether and the files written in csv xml or as dats.
//
 */

/// https://github.com/willmotil/MonoGameUtilityClasses

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The rigged model  i stuffed the classes the rigged model uses in it as nested classes just to keep it all together.
/// I don't really see anything else using these classes anyways they are really just specific to the model.
/// Even the loader should go out of scope when its done loading a model and then even it is just going to be a conversion tool.
/// After i make a content reader and writer for the model class there will be no need for the loader except to change over new models.
/// However you don't really have to have it in xnb form at all you could use it as is but it does a lot of processing so... meh...
/// </summary>
public class RiggedModel : IAssetable
{
    public Effect Effect;
    public int NumberOfBonesInUse = 0;
    public int NumberOfNodesInUse = 0;
    public readonly int MaxGlobalBones = 128; // 78       
    public readonly Matrix[] GlobalShaderMatrixs; // these are the real final bone matrices they end up on the shader.
    private readonly Vector4[] _dualQuaternionSkinningPalette;
    private readonly List<RiggedMaterialImage> _ownedMaterialImages = new();
    private readonly List<ImmediateTransparentMesh> _immediateTransparentMeshes = new();
    private static readonly Comparison<ImmediateTransparentMesh> ImmediateTransparentOrder = CompareImmediateTransparentMeshes;
    public readonly List<RiggedModelNode> FlatListToBoneNodes = new();
    public readonly List<RiggedModelNode> FlatListToAllNodes = new();
    public RiggedModelMesh[] Meshes;

    /// <summary>
    /// The meshes of the source file that no node of its scene uses, read only when the reader is asked to
    /// (<see cref="Assets.Animations.GltfRiggedModelReader.ReadUnplacedMeshes"/>). They are never drawn.
    /// </summary>
    public List<RiggedModelMesh> UnplacedMeshes { get; } = new();

    /// <summary>
    /// The materials of the source file that no read primitive uses, read only when the reader is asked to
    /// (<see cref="Assets.Animations.GltfRiggedModelReader.ReadUnusedMaterials"/>).
    /// </summary>
    public List<RiggedModelMaterial> UnusedMaterials { get; } = new();

    /// <summary>
    /// The animations of morph weights of the source file, read only when the reader is asked to
    /// (<see cref="Assets.Animations.GltfRiggedModelReader.ReadMorphTargets"/>), for the import of a static model (ADR-0410). The
    /// skinned runtime does not play them: it has its own <see cref="MorphClips"/>.
    /// </summary>
    public List<RiggedMorphWeightClip> MorphWeightClips { get; } = new();

    /// <summary>
    /// 1×1 white fallback texture used for skinned meshes that ship without a texture.
    /// Provided by the renderer at content-load time.
    /// </summary>
    public static Texture2D DefaultTexture { get; set; }

    /// <summary>
    /// The texture a draw of <paramref name="mesh"/> binds as its base colour: the texture of the mesh, else <paramref name="fallback"/>
    /// (a 1×1 white texture) when it is usable on <paramref name="device"/>, else null, in which case the mesh is not drawn.
    /// A fallback is usable when it is not null, not disposed and was created by <paramref name="device"/>.
    /// </summary>
    internal static Texture2D ResolveMeshTexture(RiggedModelMesh mesh, Texture2D fallback, GraphicsDevice device)
    {
        if (mesh.Texture != null)
        {
            return mesh.Texture;
        }

        if (fallback != null && !fallback.IsDisposed && ReferenceEquals(fallback.GraphicsDevice, device))
        {
            return fallback;
        }

        return null;
    }

    public RiggedModelNode RootNodeOfTree; // The actual model root node the base node of the model from here we can locate any node in the chain.
    public RiggedModelNode FirstRealBoneInTree; // unused as of yet. The actual first bone in the scene the basis of the users skeletal model he created.
                                                //public RiggedModelNode globalPreTransformNode; // the accumulated orientations and scalars prior to the first bone acts as a scalar to the actual bone local transforms from assimp.

    // initial assimp animations
    public readonly List<RiggedAnimation> OriginalAnimations = new();
    private readonly List<AnimationClip> _animationClips = new();
    private readonly List<MorphTarget> _morphTargets = new();
    private readonly List<MorphClip> _morphClips = new();
    private SkinnedMeshBounds.JointBox[][] _skinnedJointBoxes;
    private RiggedModelMesh[] _skinnedJointBoxesMeshes;
    private float _bindLargestDimension;
    private RiggedModelMesh[] _bindLargestDimensionMeshes;
    int _currentAnimation = 0;
    public int CurrentFrame = 0;
    public bool AnimationRunning = false;
    bool _loopAnimation = true;
    public float CurrentAnimationFrameTime = 0;

    public SkeletonDefinition SkeletonDefinition { get; private set; }
    public SkeletonPoseLocal LocalPose { get; private set; }
    public SkeletonPoseModel ModelPose { get; private set; }
    public AnimationController AnimationController { get; private set; }
    public IReadOnlyList<AnimationClip> AnimationClips => _animationClips;
    public IReadOnlyList<MorphTarget> MorphTargets => _morphTargets;
    public IReadOnlyList<MorphClip> MorphClips => _morphClips;
    public SkinningMode SkinningMode { get; set; } = SkinningMode.LinearBlend;
    public Vector4[] DualQuaternionSkinningPalette => _dualQuaternionSkinningPalette;
    public bool CanUseDualQuaternionSkinning { get; private set; } = true;
    public event Action<AnimationEventKeyframe> AnimationEventTriggered;
    public event Action<SkeletonPoseLocal, SkeletonPoseModel> PosePostProcessing;

    /// <summary>
    /// Uses static animation frames instead of interpolated frames.
    /// </summary>
    public readonly bool UseStaticGeneratedFrames = false;

    // mainly for testing to step thru each frame.
    public float OverrideAnimationFrameTime = -1;

    /// <summary>
    /// Instantiates the model object and the boneShaderFinalMatrix array setting them all to identity.
    /// </summary>
    public RiggedModel()
    {
        GlobalShaderMatrixs = new Matrix[MaxGlobalBones];
        _dualQuaternionSkinningPalette = new Vector4[MaxGlobalBones * 2];
        for (int i = 0; i < MaxGlobalBones; i++)
        {
            GlobalShaderMatrixs[i] = Matrix.Identity;
        }

        CanUseDualQuaternionSkinning = DualQuaternion.TryWriteSkinningPalette(GlobalShaderMatrixs, _dualQuaternionSkinningPalette);
    }

    public void Initialize(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        for (var meshIndex = 0; meshIndex < Meshes.Length; meshIndex++)
        {
            Meshes[meshIndex].Initialize(graphicsDevice, SkinningModeShaderResolver.ResolveVertexDeclaration(SkinningMode));
        }
    }

    public void Dispose()
    {
        ReleaseMeshGraphicsResources();
        for (int i = 0; i < _ownedMaterialImages.Count; i++)
        {
            _ownedMaterialImages[i].Dispose();
        }
        _ownedMaterialImages.Clear();
    }

    public void OnDeviceReset(GraphicsDevice device, AssetContentManager assetContentManager)
    {
        ArgumentNullException.ThrowIfNull(device);

        for (int i = 0; i < _ownedMaterialImages.Count; i++)
        {
            var image = _ownedMaterialImages[i];
            var previousTexture = image.Texture;
            var previousLegacyTexture = image.LegacyTexture;
            try
            {
                image.Load(device);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                throw new InvalidOperationException($"Failed to restore image {image.ImageIndex} of rigged model '{image.ModelPath}'.", exception);
            }

            if (Meshes == null || (ReferenceEquals(previousTexture, image.Texture)
                && ReferenceEquals(previousLegacyTexture, image.LegacyTexture)))
            {
                continue;
            }

            for (int meshIndex = 0; meshIndex < Meshes.Length; meshIndex++)
            {
                var mesh = Meshes[meshIndex];
                mesh.Texture = RemapTexture(mesh.Texture, previousTexture, image.Texture);
                mesh.Texture = RemapTexture(mesh.Texture, previousLegacyTexture, image.LegacyTexture);
                mesh.TextureNormalMap = RemapTexture(mesh.TextureNormalMap, previousTexture, image.Texture);
                mesh.TextureNormalMap = RemapTexture(mesh.TextureNormalMap, previousLegacyTexture, image.LegacyTexture);
                mesh.TextureHeightMap = RemapTexture(mesh.TextureHeightMap, previousTexture, image.Texture);
                mesh.TextureHeightMap = RemapTexture(mesh.TextureHeightMap, previousLegacyTexture, image.LegacyTexture);
                mesh.TextureReflectionMap = RemapTexture(mesh.TextureReflectionMap, previousTexture, image.Texture);
                mesh.TextureReflectionMap = RemapTexture(mesh.TextureReflectionMap, previousLegacyTexture, image.LegacyTexture);

                if (previousLegacyTexture == null && mesh.Texture == null
                    && ReferenceEquals(mesh.ImportedMaterial?.BaseColorTexture?.Image, image))
                {
                    mesh.Texture = image.LegacyTexture;
                }
            }
        }

        ReleaseMeshGraphicsResources();
        Initialize(device);
    }

    private static Texture2D RemapTexture(Texture2D current, Texture2D previous, Texture2D replacement)
    {
        return previous != null && ReferenceEquals(current, previous) ? replacement : current;
    }

    internal void OwnMaterialImage(RiggedMaterialImage image)
    {
        _ownedMaterialImages.Add(image);
    }

    private void ReleaseMeshGraphicsResources()
    {
        if (Meshes == null)
        {
            return;
        }

        for (int meshIndex = 0; meshIndex < Meshes.Length; meshIndex++)
        {
            Meshes[meshIndex].ReleaseGraphicsResources();
        }
    }
    /*
    /// <summary>
    /// As stated
    /// </summary>
    public void SetEffect(Effect effect, Texture2D texture, Matrix world, Matrix view, Matrix projection)
    {
        Effect = effect;
        //texture = texture;
        Effect.Parameters["TextureA"].SetValue(texture);
        Effect.Parameters["World"].SetValue(world);
        Effect.Parameters["View"].SetValue(view);
        Effect.Parameters["Projection"].SetValue(projection);
        Effect.Parameters["Bones"].SetValue(GlobalShaderMatrixs);
    }

    /// <summary>
    /// As stated
    /// </summary>
    public void SetEffectTexture(Texture2D texture)
    {
        Effect.Parameters["TextureA"].SetValue(texture);
    }*/

    /// <summary>
    /// Convienience method pass the node let it set itself.
    /// This also allows you to call this is in a iterated node tree and just bypass setting non bone nodes.
    /// </summary>
    public void SetGlobalShaderBoneNode(RiggedModelNode n)
    {
        if (n.IsThisARealBone)
        {
            GlobalShaderMatrixs[n.BoneShaderFinalTransformIndex] = n.CombinedTransformMg;
        }
    }

    /// <summary>
    /// Update
    /// </summary>
    public void Update(float elapsedTime)
    {
        if (AnimationController != null && LocalPose != null && ModelPose != null)
        {
            AnimationController.Update(elapsedTime);
            LocalPose = AnimationController.OutputPose;
            ModelPose.UpdateFromLocalPose(LocalPose);

            if (PosePostProcessing != null)
            {
                PosePostProcessing(LocalPose, ModelPose);
                ModelPose.UpdateFromLocalPose(LocalPose);
            }

            ApplyModernPoseToNodes(LocalPose, ModelPose);
            RefreshDualQuaternionSkinningPalette();
            CurrentAnimationFrameTime = AnimationController.CurrentTimeSeconds;
            AnimationRunning = AnimationController.IsPlaying;

            if (AnimationController.HasAnimationGraph)
            {
                CurrentFrame = 0;
            }
            else if (_currentAnimation >= 0 && _currentAnimation < OriginalAnimations.Count)
            {
                var secondsPerFrame = (float)OriginalAnimations[_currentAnimation].SecondsPerFrame;
                CurrentFrame = secondsPerFrame > 0f
                    ? (int)(CurrentAnimationFrameTime / secondsPerFrame)
                    : 0;
            }

            return;
        }

        if (AnimationRunning)
        {
            UpdateModelAnimations(elapsedTime);
        }

        IterateUpdate(RootNodeOfTree);
        UpdateMeshTransforms();
        RefreshDualQuaternionSkinningPalette();
    }

    /// <summary>
    /// Gets the animation frame corresponding to the elapsed time for all the nodes and loads them into the model node transforms.
    /// </summary>
    private void UpdateModelAnimations(float elapsedTime)
    {
        if (OriginalAnimations.Count > 0 && _currentAnimation < OriginalAnimations.Count)
        {
            CurrentAnimationFrameTime += elapsedTime;
            float animationTotalDuration;
            if (_loopAnimation)
            {
                animationTotalDuration = (float)OriginalAnimations[_currentAnimation].DurationInSecondsLooping;
            }
            else
            {
                animationTotalDuration = (float)OriginalAnimations[_currentAnimation].DurationInSeconds;
            }

            // just for seeing a single frame lets us override the current frame.
            if (OverrideAnimationFrameTime >= 0f)
            {
                CurrentAnimationFrameTime = OverrideAnimationFrameTime;
                if (OverrideAnimationFrameTime > animationTotalDuration)
                {
                    OverrideAnimationFrameTime = 0f;
                }
            }

            // if we are using static frames.
            CurrentFrame = (int)(CurrentAnimationFrameTime / OriginalAnimations[_currentAnimation].SecondsPerFrame);
            int numbOfFrames = OriginalAnimations[_currentAnimation].TotalFrames;

            // usually we aren't using static frames and we might be looping.
            if (CurrentAnimationFrameTime > animationTotalDuration)
            {
                if (_loopAnimation)
                {
                    CurrentAnimationFrameTime -= animationTotalDuration;
                }
                else // animation completed
                {
                    CurrentFrame = 0;
                    CurrentAnimationFrameTime = 0;
                    AnimationRunning = false;
                }
            }

            // use the precalculated frame time lookups.
            if (UseStaticGeneratedFrames)
            {
                // set the local node transforms from the frame.
                if (CurrentFrame < numbOfFrames)
                {
                    int nodeCount = OriginalAnimations[_currentAnimation].AnimatedNodes.Count;
                    for (int nodeLooped = 0; nodeLooped < nodeCount; nodeLooped++)
                    {
                        var animNodeframe = OriginalAnimations[_currentAnimation].AnimatedNodes[nodeLooped];
                        var node = animNodeframe.NodeRef;
                        node.LocalTransformMg = animNodeframe.FrameOrientations[CurrentFrame];
                    }
                }
            }

            // use the calculated interpolated frames directly
            if (UseStaticGeneratedFrames == false)
            {
                int nodeCount = OriginalAnimations[_currentAnimation].AnimatedNodes.Count;
                for (int nodeLooped = 0; nodeLooped < nodeCount; nodeLooped++)
                {
                    var animNodeframe = OriginalAnimations[_currentAnimation].AnimatedNodes[nodeLooped];
                    var node = animNodeframe.NodeRef;
                    // use dynamic interpolated frames
                    node.LocalTransformMg = OriginalAnimations[_currentAnimation].Interpolate(CurrentAnimationFrameTime, animNodeframe, _loopAnimation);
                }

            }
        }
    }

    /// <summary>
    /// Updates the node transforms
    /// </summary>
    private void IterateUpdate(RiggedModelNode node)
    {
        if (node.Parent != null)
        {
            node.CombinedTransformMg = node.LocalTransformMg * node.Parent.CombinedTransformMg;
        }
        else
        {
            node.CombinedTransformMg = node.LocalTransformMg;
        }

        //// humm little test
        //if (node.name == "Armature")
        //    node.CombinedTransformMg = Matrix.Identity;

        // set to the final shader matrix.
        if (node.IsThisARealBone)
        {
            GlobalShaderMatrixs[node.BoneShaderFinalTransformIndex] = node.OffsetMatrixMg * node.CombinedTransformMg;
        }

        // call children
        foreach (RiggedModelNode n in node.Children)
        {
            IterateUpdate(n);
        }
    }

    // ok ... in draw we should now be able to call on this in relation to the world transform.
    private void UpdateMeshTransforms()
    {
        if (AnimationController != null || OriginalAnimations.Count == 0)
        {
            return;
        }

        // try to handle when we just have mesh transforms
        for (int i = 0; i < Meshes.Length; i++)
        {
            // This feels errr is hacky.
            //meshes[i].nodeRefContainingAnimatedTransform.CombinedTransformMg = meshes[i].nodeRefContainingAnimatedTransform.LocalTransformMg * meshes[i].nodeRefContainingAnimatedTransform.InvOffsetMatrixMg;
            if (OriginalAnimations[CurrentPlayingAnimationIndex].AnimatedNodes.Count > 1)
            {
                Meshes[i].NodeRefContainingAnimatedTransform.CombinedTransformMg = Matrix.Identity;
            }

        }
    }


    /// <summary>
    /// Sets the global final bone matrices to the shader and draws it.
    /// </summary>
    public void Draw(GraphicsDevice gd, Matrix world, Matrix viewProjection)
    {
        Initialize(gd);
        RefreshDualQuaternionSkinningPalette();

        var effectiveSkinningMode = SkinningMode == SkinningMode.DualQuaternion && CanUseDualQuaternionSkinning
            ? SkinningMode.DualQuaternion
            : SkinningMode.LinearBlend;

        if (effectiveSkinningMode == SkinningMode.DualQuaternion)
        {
            Effect.Parameters[ShaderParameterNames.BonesDualQuaternion]?.SetValue(_dualQuaternionSkinningPalette);
            if (Effect.Techniques["RiggedModelDrawDualQuaternion"] != null)
            {
                Effect.CurrentTechnique = Effect.Techniques["RiggedModelDrawDualQuaternion"];
            }
        }
        else
        {
            Effect.Parameters[ShaderParameterNames.Bones]?.SetValue(GlobalShaderMatrixs);
            if (Effect.Techniques["RiggedModelDraw"] != null)
            {
                Effect.CurrentTechnique = Effect.Techniques["RiggedModelDraw"];
            }
        }

        // A mesh whose imported material is marked unlit takes its own technique (ADR-0607); an effect without it draws every mesh alike.
        EffectTechnique litTechnique = Effect.CurrentTechnique;
        EffectTechnique unlitTechnique = Effect.Techniques[effectiveSkinningMode == SkinningMode.DualQuaternion
            ? "RiggedModelDrawUnlitDualQuaternion"
            : "RiggedModelDrawUnlit"];

        // The immediate draw has no component, so no tint and no dissolve (ADR-0295, ADR-0296, ADR-0386).
        Effect.Parameters[ShaderParameterNames.SkinnedTintAmount]?.SetValue(0.0f);
        Effect.Parameters[ShaderParameterNames.SkinnedBaseTintAmount]?.SetValue(0.0f);
        Effect.Parameters[ShaderParameterNames.SkinnedDissolveAmount]?.SetValue(0.0f);
        // Nor any texture flipbook region (ADR-0450).
        Effect.Parameters[ShaderParameterNames.SkinnedFlipbookSource]?.SetValue(Vector4.Zero);

        bool supportsCoverage = Effect.Parameters[ShaderParameterNames.SkinnedSourceCoverage] is not null
            && Effect.Parameters[ShaderParameterNames.SkinnedOverrideCoverage] is not null
            && Effect.Parameters[ShaderParameterNames.SkinnedDoubleSided] is not null
            && Effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput] is not null
            && Effect.Parameters[ShaderParameterNames.OpacityTexture] is not null;
        if (!supportsCoverage)
        {
            for (var index = 0; index < Meshes.Length; index++)
            {
                var mesh = Meshes[index];
                var texture = ResolveMeshTexture(mesh, DefaultTexture, gd);
                if (texture is not null && mesh.VertexBuffer is not null && mesh.IndexBuffer is not null)
                {
                    DrawImmediateMesh(gd, mesh, texture, world, viewProjection, false, default, litTechnique, null);
                }
            }

            return;
        }

        BlendState savedBlend = gd.BlendState;
        DepthStencilState savedDepth = gd.DepthStencilState;
        RasterizerState savedRasterizer = gd.RasterizerState;
        SamplerState savedSampler0 = gd.SamplerStates[0];
        SamplerState savedSampler1 = gd.SamplerStates[1];
        var sourceParameter = Effect.Parameters[ShaderParameterNames.SkinnedSourceCoverage];
        var overrideParameter = Effect.Parameters[ShaderParameterNames.SkinnedOverrideCoverage];
        var doubleSidedParameter = Effect.Parameters[ShaderParameterNames.SkinnedDoubleSided];
        var premultiplyParameter = Effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput];
        Vector4 savedSource = sourceParameter.GetValueVector4();
        Vector4 savedOverride = overrideParameter.GetValueVector4();
        float savedDoubleSided = doubleSidedParameter.GetValueSingle();
        float savedPremultiply = premultiplyParameter?.GetValueSingle() ?? 0.0f;
        try
        {
            premultiplyParameter?.SetValue(0.0f);
            for (int index = 0; index < Meshes.Length; index++)
            {
                var mesh = Meshes[index];
                var texture = ResolveMeshTexture(mesh, DefaultTexture, gd);
                if (texture is null || mesh.VertexBuffer is null || mesh.IndexBuffer is null)
                {
                    continue;
                }

                var coverage = SkinnedMaterialCoverage.Resolve(mesh, null, null);
                if (coverage.IsBlend)
                {
                    Matrix meshWorld = world * GetMeshNodeTransform(mesh);
                    Vector4 clip = Vector4.Transform(new Vector4(mesh.Centroid, 1.0f), meshWorld * viewProjection);
                    float depth = MathF.Abs(clip.W) > 1e-8f ? clip.Z / clip.W : clip.Z;
                    _immediateTransparentMeshes.Add(new ImmediateTransparentMesh(mesh, texture, depth, index));
                }
                else
                {
                    if (coverage.IsLegacy)
                    {
                        gd.BlendState = savedBlend;
                        gd.DepthStencilState = savedDepth;
                    }

                    gd.RasterizerState = mesh.IsDoubleSided ? RasterizerState.CullNone : savedRasterizer;
                    gd.SamplerStates[0] = mesh.UseNearestFiltering ? SamplerState.PointClamp : savedSampler0;
                    gd.SamplerStates[1] = gd.SamplerStates[0];
                    DrawImmediateMesh(gd, mesh, texture, world, viewProjection, true, coverage, litTechnique, unlitTechnique);
                }
            }

            _immediateTransparentMeshes.Sort(ImmediateTransparentOrder);
            foreach (var item in _immediateTransparentMeshes)
            {
                gd.RasterizerState = item.Mesh.IsDoubleSided ? RasterizerState.CullNone : savedRasterizer;
                gd.SamplerStates[0] = item.Mesh.UseNearestFiltering ? SamplerState.PointClamp : savedSampler0;
                gd.SamplerStates[1] = gd.SamplerStates[0];
                DrawImmediateMesh(gd, item.Mesh, item.Texture, world, viewProjection, true,
                    SkinnedMaterialCoverage.Resolve(item.Mesh, null, null), litTechnique, unlitTechnique);
            }
        }
        finally
        {
            gd.BlendState = savedBlend;
            gd.DepthStencilState = savedDepth;
            gd.RasterizerState = savedRasterizer;
            gd.SamplerStates[0] = savedSampler0;
            gd.SamplerStates[1] = savedSampler1;
            sourceParameter.SetValue(savedSource);
            overrideParameter.SetValue(savedOverride);
            doubleSidedParameter.SetValue(savedDoubleSided);
            premultiplyParameter?.SetValue(savedPremultiply);
            Effect.CurrentTechnique = litTechnique;
            _immediateTransparentMeshes.Clear();
        }
    }

    private void DrawImmediateMesh(
        GraphicsDevice gd,
        RiggedModelMesh mesh,
        Texture2D texture,
        Matrix world,
        Matrix viewProjection,
        bool supportsCoverage,
        SkinnedMaterialCoverage coverage,
        EffectTechnique litTechnique,
        EffectTechnique unlitTechnique)
    {
        bool unlit = unlitTechnique is not null && mesh.ImportedMaterial is { Unlit: true };
        Effect.CurrentTechnique = unlit ? unlitTechnique : litTechnique;
        if (unlit)
        {
            Effect.Parameters[ShaderParameterNames.BaseColor]?.SetValue(mesh.ImportedMaterial.UnlitBaseColor);
        }

        if (supportsCoverage)
        {
            if (!coverage.IsLegacy)
            {
                gd.BlendState = coverage.IsBlend ? coverage.SourceBlendState : BlendState.Opaque;
                gd.DepthStencilState = coverage.IsBlend ? DepthStencilState.DepthRead : DepthStencilState.Default;
            }

            coverage.Bind(Effect, DefaultTexture ?? texture);
            Effect.Parameters[ShaderParameterNames.SkinnedDoubleSided]?.SetValue(mesh.IsDoubleSided ? 1.0f : 0.0f);
            Effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput]?.SetValue(coverage.IsBlend ? 1.0f : 0.0f);
            texture = coverage.ResolveColorTexture(texture);
        }

        Effect.Parameters[ShaderParameterNames.BasColorTexture]?.SetValue(texture);
        var meshWorld = world * GetMeshNodeTransform(mesh);
        Effect.Parameters[ShaderParameterNames.World]?.SetValue(meshWorld);
        Effect.Parameters[ShaderParameterNames.WorldInverseTranspose]?.SetValue(Matrix.Transpose(Matrix.Invert(meshWorld)));
        Effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(meshWorld * viewProjection);
        Effect.CurrentTechnique.Passes[0].Apply();
        gd.SetVertexBuffer(mesh.VertexBuffer);
        gd.Indices = mesh.IndexBuffer;
        gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.NumberOfVertices, 0, mesh.NumberOfIndices / 3);
    }

    private static int CompareImmediateTransparentMeshes(ImmediateTransparentMesh left, ImmediateTransparentMesh right)
    {
        int depth = right.Depth.CompareTo(left.Depth);
        return depth != 0 ? depth : left.SubmissionIndex.CompareTo(right.SubmissionIndex);
    }

    private readonly record struct ImmediateTransparentMesh(RiggedModelMesh Mesh, Texture2D Texture, float Depth, int SubmissionIndex);

    public void RefreshDualQuaternionSkinningPalette()
    {
        CanUseDualQuaternionSkinning = DualQuaternion.TryWriteSkinningPalette(GlobalShaderMatrixs, _dualQuaternionSkinningPalette);
    }

    public int CurrentPlayingAnimationIndex
    {
        get => _currentAnimation;
        set
        {
            var n = value;
            var animationCount = _animationClips.Count > 0 ? _animationClips.Count : OriginalAnimations.Count;
            if (animationCount == 0)
            {
                _currentAnimation = 0;
                return;
            }

            if (n >= animationCount)
            {
                n = 0;
            }

            if (n < 0)
            {
                n = 0;
            }

            _currentAnimation = n;
        }
    }

    /// <summary>
    /// This takes the original assimp animations and calculates a complete steady orientation matrix per frame for the fps of the animation duration.
    /// </summary>
    public void CreateStaticAnimationLookUpFrames(int fps, bool addLoopingTime)
    {
        for (var index = 0; index < OriginalAnimations.Count; index++)
        {
            OriginalAnimations[index].SetAnimationFpsCreateFrames(fps, this, addLoopingTime);
        }
    }

    public void BeginAnimation(int animationIndex)
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        CurrentAnimationFrameTime = 0;
        CurrentPlayingAnimationIndex = animationIndex;

        if (_currentAnimation < _animationClips.Count)
        {
            AnimationController!.Play(_animationClips[_currentAnimation], _loopAnimation);
        }

        AnimationRunning = true;
    }

    public bool BeginAnimation(string animationName)
    {
        if (!TryGetAnimationIndex(animationName, out var animationIndex))
        {
            return false;
        }

        BeginAnimation(animationIndex);
        return true;
    }

    public void PlayAnimationGraph(IAnimationGraphNode graphRoot)
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        AnimationController!.PlayGraph(graphRoot);
        CurrentAnimationFrameTime = 0f;
        CurrentFrame = 0;
        AnimationRunning = true;
    }

    public void CrossFadeToAnimation(int animationIndex, float durationSeconds)
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        CurrentPlayingAnimationIndex = animationIndex;

        if (_currentAnimation >= _animationClips.Count)
        {
            BeginAnimation(animationIndex);
            return;
        }

        AnimationController!.CrossFade(_animationClips[_currentAnimation], durationSeconds, _loopAnimation);
        AnimationRunning = true;
    }

    public void StopAnimation()
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        AnimationController?.Stop();
        AnimationRunning = false;
    }

    public void PauseAnimation()
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        AnimationController?.Pause();
        AnimationRunning = false;
    }

    public void ResumeAnimation()
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        AnimationController?.Resume();
        AnimationRunning = true;
    }

    public void SeekAnimation(float timeSeconds)
    {
        if (!EnsureLegacyAnimationRuntime())
        {
            return;
        }

        AnimationController?.Seek(timeSeconds);
        CurrentAnimationFrameTime = timeSeconds;
    }

    public bool TryGetAnimationIndex(string animationName, out int animationIndex)
    {
        animationIndex = -1;
        if (string.IsNullOrWhiteSpace(animationName))
        {
            return false;
        }

        for (var index = 0; index < _animationClips.Count; index++)
        {
            if (string.Equals(_animationClips[index].Name, animationName, StringComparison.Ordinal))
            {
                animationIndex = index;
                return true;
            }
        }

        return false;
    }

    public void InitializeRuntimeAnimation()
    {
        if (RootNodeOfTree == null || FlatListToAllNodes.Count == 0)
        {
            return;
        }

        var skeletonDefinition = BuildSkeletonDefinition();
        var runtimeClips = new List<AnimationClip>(OriginalAnimations.Count);
        for (var animationIndex = 0; animationIndex < OriginalAnimations.Count; animationIndex++)
        {
            runtimeClips.Add(BuildAnimationClip(OriginalAnimations[animationIndex], skeletonDefinition));
        }

        OverrideRuntimeAnimationAssets(skeletonDefinition, runtimeClips);
    }

    public void OverrideRuntimeAnimationAssets(SkeletonDefinition skeletonDefinition, IReadOnlyList<AnimationClip> animationClips)
    {
        CheckRuntimeAnimationAssets(skeletonDefinition, animationClips);

        SkeletonDefinition = skeletonDefinition;
        LocalPose = null;
        ModelPose = null;
        AnimationController = null;

        _animationClips.Clear();
        for (var clipIndex = 0; clipIndex < animationClips.Count; clipIndex++)
        {
            _animationClips.Add(animationClips[clipIndex]);
        }

        CurrentAnimationFrameTime = 0f;
        CurrentFrame = 0;
        AnimationRunning = false;
        _currentAnimation = 0;
        ResetModernPoseToBindPose();
    }

    /// <summary>Throws when the skeleton does not fit the nodes of this model, or a clip is not on that skeleton.</summary>
    internal void CheckRuntimeAnimationAssets(SkeletonDefinition skeletonDefinition, IReadOnlyList<AnimationClip> animationClips)
    {
        ArgumentNullException.ThrowIfNull(skeletonDefinition);
        ArgumentNullException.ThrowIfNull(animationClips);

        if (FlatListToAllNodes.Count != skeletonDefinition.Count)
        {
            throw new InvalidOperationException("The imported skeleton does not match the rigged model node count.");
        }

        for (var jointIndex = 0; jointIndex < skeletonDefinition.Count; jointIndex++)
        {
            if (!string.Equals(FlatListToAllNodes[jointIndex].Name, skeletonDefinition.GetJoint(jointIndex).Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The imported skeleton joint '{skeletonDefinition.GetJoint(jointIndex).Name}' does not match rigged model node '{FlatListToAllNodes[jointIndex].Name}' at index {jointIndex}.");
            }

            // ADR-0395: a skeleton imported before its model declared an attach point would give the joint back to the bone walks.
            bool isDeclaredByTheSkeleton = skeletonDefinition.GetJoint(jointIndex).IsDeclaredAttachPoint;
            if (FlatListToAllNodes[jointIndex].IsDeclaredAttachPoint != isDeclaredByTheSkeleton)
            {
                throw new InvalidOperationException($"The imported skeleton joint '{FlatListToAllNodes[jointIndex].Name}' has attach_point {isDeclaredByTheSkeleton}, but the rigged model node has attach_point {FlatListToAllNodes[jointIndex].IsDeclaredAttachPoint}: import the skeleton again.");
            }
        }

        for (var clipIndex = 0; clipIndex < animationClips.Count; clipIndex++)
        {
            if (!ReferenceEquals(animationClips[clipIndex].Skeleton, skeletonDefinition))
            {
                throw new InvalidOperationException($"Animation clip '{animationClips[clipIndex].Name}' does not reference the provided skeleton instance.");
            }
        }
    }

    public void OverrideRuntimeMorphAssets(IReadOnlyList<MorphTarget> morphTargets, IReadOnlyList<MorphClip> morphClips)
    {
        ArgumentNullException.ThrowIfNull(morphTargets);
        ArgumentNullException.ThrowIfNull(morphClips);

        var meshCount = Meshes?.Length ?? 0;

        for (var targetIndex = 0; targetIndex < morphTargets.Count; targetIndex++)
        {
            var target = morphTargets[targetIndex] ?? throw new ArgumentException("Morph targets cannot contain null entries.", nameof(morphTargets));
            if (target.MeshIndex >= meshCount)
            {
                throw new InvalidOperationException($"Morph target '{target.Name}' references mesh index {target.MeshIndex}, but the rigged model only has {meshCount} meshes.");
            }
        }

        for (var clipIndex = 0; clipIndex < morphClips.Count; clipIndex++)
        {
            var clip = morphClips[clipIndex] ?? throw new ArgumentException("Morph clips cannot contain null entries.", nameof(morphClips));
            for (var channelIndex = 0; channelIndex < clip.Channels.Count; channelIndex++)
            {
                var channel = clip.Channels[channelIndex];
                if (channel.MeshIndex >= meshCount)
                {
                    throw new InvalidOperationException($"Morph clip '{clip.Name}' references mesh index {channel.MeshIndex}, but the rigged model only has {meshCount} meshes.");
                }
            }
        }

        _morphTargets.Clear();
        for (var targetIndex = 0; targetIndex < morphTargets.Count; targetIndex++)
        {
            _morphTargets.Add(morphTargets[targetIndex]);
        }

        _skinnedJointBoxes = null;

        _morphClips.Clear();
        for (var clipIndex = 0; clipIndex < morphClips.Count; clipIndex++)
        {
            _morphClips.Add(morphClips[clipIndex]);
        }
    }

    private bool EnsureLegacyAnimationRuntime()
    {
        if (AnimationController != null && LocalPose != null && ModelPose != null)
        {
            return true;
        }

        if (SkeletonDefinition == null)
        {
            return false;
        }

        LocalPose = SkeletonDefinition.CreateLocalBindPose();
        ModelPose = new SkeletonPoseModel(SkeletonDefinition);
        AnimationController = new AnimationController(SkeletonDefinition);
        AnimationController.AnimationEventTriggered += eventKeyframe => AnimationEventTriggered?.Invoke(eventKeyframe);
        ModelPose.UpdateFromLocalPose(LocalPose);
        ApplyModernPoseToNodes(LocalPose, ModelPose);
        return true;
    }

    private void ResetModernPoseToBindPose()
    {
        if (SkeletonDefinition == null)
        {
            return;
        }

        var bindLocalPose = SkeletonDefinition.CreateLocalBindPose();
        var bindModelPose = new SkeletonPoseModel(SkeletonDefinition);
        bindModelPose.UpdateFromLocalPose(bindLocalPose);
        ApplyModernPoseToNodes(bindLocalPose, bindModelPose);
    }

    private SkeletonDefinition BuildSkeletonDefinition()
    {
        var joints = new SkeletonJointDefinition[FlatListToAllNodes.Count];
        var bindModelTransforms = new Matrix[FlatListToAllNodes.Count];

        for (var jointIndex = 0; jointIndex < FlatListToAllNodes.Count; jointIndex++)
        {
            var node = FlatListToAllNodes[jointIndex];
            node.SkeletonJointIndex = jointIndex;

            var bindLocalTransform = BoneTransform.FromMatrix(node.BindLocalTransformMg);
            var localBindMatrix = bindLocalTransform.ToMatrix();
            var parentJointIndex = node.Parent?.SkeletonJointIndex ?? -1;
            bindModelTransforms[jointIndex] = parentJointIndex >= 0
                ? localBindMatrix * bindModelTransforms[parentJointIndex]
                : localBindMatrix;

            var inverseBindMatrix = node.IsThisARealBone
                ? node.OffsetMatrixMg
                : Matrix.Invert(bindModelTransforms[jointIndex]);

            joints[jointIndex] = new SkeletonJointDefinition(
                node.Name,
                parentJointIndex,
                bindLocalTransform,
                inverseBindMatrix,
                node.IsThisARealBone ? node.BoneShaderFinalTransformIndex : -1)
            {
                IsDeclaredAttachPoint = node.IsDeclaredAttachPoint,
            };
        }

        return new SkeletonDefinition(joints);
    }

    private AnimationClip BuildAnimationClip(RiggedAnimation sourceAnimation, SkeletonDefinition skeletonDefinition)
    {
        var jointTracks = new List<JointAnimationTrack>(sourceAnimation.AnimatedNodes.Count);

        for (var nodeIndex = 0; nodeIndex < sourceAnimation.AnimatedNodes.Count; nodeIndex++)
        {
            var sourceNode = sourceAnimation.AnimatedNodes[nodeIndex];
            if (sourceNode.NodeRef == null || sourceNode.NodeRef.SkeletonJointIndex < 0)
            {
                continue;
            }

            var translationTrack = CreateVector3Track(sourceNode.PositionTime, sourceNode.Position, sourceNode.PositionInterpolation);
            var rotationTrack = CreateQuaternionTrack(sourceNode.RotationTime, sourceNode.Rotation, sourceNode.RotationInterpolation);
            var scaleTrack = CreateVector3Track(sourceNode.ScaleTime, sourceNode.Scale, sourceNode.ScaleInterpolation);

            if (translationTrack == null && rotationTrack == null && scaleTrack == null)
            {
                continue;
            }

            jointTracks.Add(new JointAnimationTrack(
                sourceNode.NodeRef.SkeletonJointIndex,
                translationTrack,
                rotationTrack,
                scaleTrack));
        }

        return new AnimationClip(
            sourceAnimation.AnimationName,
            skeletonDefinition,
            jointTracks,
            (float)Math.Max(sourceAnimation.DurationInSeconds, 0d));
    }

    private static Vector3AnimationTrack CreateVector3Track(List<double> times, List<Vector3> values, AnimationInterpolationMode interpolationMode)
    {
        if (times.Count == 0 || values.Count == 0)
        {
            return null;
        }

        var keyframeCount = Math.Min(times.Count, values.Count);
        var keyframes = new AnimationKeyframe<Vector3>[keyframeCount];

        for (var keyframeIndex = 0; keyframeIndex < keyframeCount; keyframeIndex++)
        {
            keyframes[keyframeIndex] = new AnimationKeyframe<Vector3>((float)times[keyframeIndex], values[keyframeIndex]);
        }

        return new Vector3AnimationTrack(keyframes, interpolationMode);
    }

    private static QuaternionAnimationTrack CreateQuaternionTrack(List<double> times, List<Quaternion> values, AnimationInterpolationMode interpolationMode)
    {
        if (times.Count == 0 || values.Count == 0)
        {
            return null;
        }

        var keyframeCount = Math.Min(times.Count, values.Count);
        var keyframes = new AnimationKeyframe<Quaternion>[keyframeCount];

        for (var keyframeIndex = 0; keyframeIndex < keyframeCount; keyframeIndex++)
        {
            keyframes[keyframeIndex] = new AnimationKeyframe<Quaternion>((float)times[keyframeIndex], values[keyframeIndex]);
        }

        return new QuaternionAnimationTrack(keyframes, interpolationMode);
    }

    /// <summary>
    /// The skinning boxes of the mesh at <paramref name="meshIndex"/> (<see cref="SkinnedMeshBounds"/>), built once for the
    /// current meshes and morph targets; null when the mesh has no vertices.
    /// </summary>
    internal SkinnedMeshBounds.JointBox[] GetSkinnedJointBoxes(int meshIndex)
    {
        if (Meshes == null || (uint)meshIndex >= (uint)Meshes.Length)
        {
            return null;
        }

        if (_skinnedJointBoxes == null || !ReferenceEquals(_skinnedJointBoxesMeshes, Meshes))
        {
            _skinnedJointBoxes = SkinnedMeshBounds.Build(Meshes, _morphTargets, GlobalShaderMatrixs.Length);
            _skinnedJointBoxesMeshes = Meshes;
        }

        return _skinnedJointBoxes[meshIndex];
    }

    /// <summary>
    /// The largest dimension of the box around the bind positions of every vertex of the model (the positions the skinning shader
    /// reads, without the morph targets), computed once for the current meshes; 0 when the model has no vertex. The dissolve noise is
    /// sized on it (ADR-0386).
    /// </summary>
    internal float GetBindLargestDimension()
    {
        if (ReferenceEquals(_bindLargestDimensionMeshes, Meshes))
        {
            return _bindLargestDimension;
        }

        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        if (Meshes != null)
        {
            for (var meshIndex = 0; meshIndex < Meshes.Length; meshIndex++)
            {
                var vertices = Meshes[meshIndex]?.Vertices;
                if (vertices == null)
                {
                    continue;
                }

                for (var vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
                {
                    min = Vector3.Min(min, vertices[vertexIndex].Position);
                    max = Vector3.Max(max, vertices[vertexIndex].Position);
                }
            }
        }

        var size = max - min;
        _bindLargestDimension = min.X <= max.X ? MathF.Max(size.X, MathF.Max(size.Y, size.Z)) : 0.0f;
        _bindLargestDimensionMeshes = Meshes;
        return _bindLargestDimension;
    }

    public Matrix GetMeshNodeTransform(RiggedModelMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        // The skinned palette already produces vertices in model space.
        // Reapplying the importing node transform on top of the animated palette
        // offsets the whole rig and can move it fully out of frame.
        if (SkeletonDefinition != null)
        {
            return Matrix.Identity;
        }

        return mesh.NodeRefContainingAnimatedTransform?.CombinedTransformMg ?? Matrix.Identity;
    }

    private void ApplyModernPoseToNodes(SkeletonPoseLocal localPose, SkeletonPoseModel modelPose)
    {
        GlobalShaderMatrixs[0] = Matrix.Identity;

        for (var nodeIndex = 0; nodeIndex < FlatListToAllNodes.Count; nodeIndex++)
        {
            var node = FlatListToAllNodes[nodeIndex];
            if (node.SkeletonJointIndex < 0)
            {
                continue;
            }

            node.LocalTransformMg = localPose.GetTransformMatrix(node.SkeletonJointIndex);
            node.CombinedTransformMg = modelPose.GetTransform(node.SkeletonJointIndex);

            if (node.IsThisARealBone)
            {
                GlobalShaderMatrixs[node.BoneShaderFinalTransformIndex] = node.OffsetMatrixMg * node.CombinedTransformMg;
            }
        }
    }


    /// <summary>
    /// Models are composed of meshes each with there own textures and sets of vertices associated to them.
    /// </summary>
    public class RiggedModelMesh
    {
        public RiggedModelNode NodeRefContainingAnimatedTransform;
        public string TextureName;
        public string TextureNormalMapName;
        public string TextureHeightMapName;
        public string TextureReflectionMapName;
        public Texture2D Texture;
        public Texture2D TextureNormalMap;
        public Texture2D TextureHeightMap;
        public Texture2D TextureReflectionMap;
        public VertexPositionTextureNormalTangentWeights[] Vertices;
        public int[] Indices;
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public bool HasVertexColors { get; set; }

        /// <summary>glTF material data retained for this submesh, independently of material overrides.</summary>
        public RiggedModelMaterial ImportedMaterial { get; internal set; }

        /// <summary>
        /// The morph targets of the source primitive, read only when the reader is asked to
        /// (<see cref="Assets.Animations.GltfRiggedModelReader.ReadMorphTargets"/>, ADR-0410); empty otherwise.
        /// </summary>
        public IReadOnlyList<StaticMorphTarget> MorphTargets { get; internal set; } = Array.Empty<StaticMorphTarget>();

        /// <summary>
        /// glTF <c>material.doubleSided</c>: the renderer must disable back-face culling for this mesh.
        /// </summary>
        public bool IsDoubleSided { get; set; }

        /// <summary>
        /// glTF <c>alphaMode = MASK</c> cutoff in [0,1]; negative when the material is opaque/blended
        /// (no alpha test). Default -1.
        /// </summary>
        public float AlphaCutoff { get; set; } = -1f;

        /// <summary>
        /// True when the glTF base-color sampler requests NEAREST filtering (pixel-art / PSX textures);
        /// the renderer should then sample with a point filter instead of its default anisotropic one.
        /// </summary>
        public bool UseNearestFiltering { get; set; }
        public string NameOfMesh = "";

        /// <summary>The index of the glTF mesh this mesh was read from, -1 when it was not read from a glTF file.</summary>
        public int SourceMeshIndex { get; internal set; } = -1;

        /// <summary>The index of the primitive, in its glTF mesh, this mesh was read from; -1 when it was not read from a glTF file.</summary>
        public int SourcePrimitiveIndex { get; internal set; } = -1;

        /// <summary>
        /// The glTF <c>TANGENT</c> values as read (xyz and the handedness sign w), or null when the primitive has no tangent
        /// for each of its vertices. The vertices keep only xyz.
        /// </summary>
        public Vector4[] SourceTangents { get; internal set; }

        public int NumberOfIndices => Indices.Length;

        public int NumberOfVertices => Vertices.Length;

        public int MaterialIndex { get; set; }
        public Matrix LinkedNodesOffsetMg { get; set; }
        public Matrix MeshInitialTransformFromNodeMg { get; set; }
        public Matrix MeshCombinedFinalTransformMg { get; set; }
        /// <summary>
        /// Defines the minimum vertices extent in each direction x y z in system coordinates.
        /// </summary>
        public Vector3 Min { get; set; }
        /// <summary>
        /// Defines the mximum vertices extent in each direction x y z in system coordinates.
        /// </summary>
        public Vector3 Max { get; set; }
        /// <summary>
        /// Defines the center mass point or average of all the vertices.
        /// </summary>
        public Vector3 Centroid { get; set; }

        public void Initialize(GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration)
        {
            ArgumentNullException.ThrowIfNull(graphicsDevice);
            ArgumentNullException.ThrowIfNull(vertexDeclaration);

            bool vertexBufferValid = VertexBuffer != null
                && !VertexBuffer.IsDisposed
                && ReferenceEquals(VertexBuffer.GraphicsDevice, graphicsDevice);
            bool indexBufferValid = IndexBuffer != null
                && !IndexBuffer.IsDisposed
                && ReferenceEquals(IndexBuffer.GraphicsDevice, graphicsDevice);

            if (vertexBufferValid && indexBufferValid)
            {
                return;
            }

            ReleaseGraphicsResources();

            if (Vertices.Length == 0 || Indices.Length == 0)
            {
                return;
            }

            VertexBuffer = new VertexBuffer(graphicsDevice, vertexDeclaration, Vertices.Length, BufferUsage.None);
            VertexBuffer.SetData(Vertices);

            IndexBuffer = new IndexBuffer(graphicsDevice, typeof(int), Indices.Length, BufferUsage.None);
            IndexBuffer.SetData(Indices);
        }

        public void ReleaseGraphicsResources()
        {
            VertexBuffer?.Dispose();
            VertexBuffer = null;

            IndexBuffer?.Dispose();
            IndexBuffer = null;
        }
    }

    /// <summary>
    /// A node of the rigged model is really a transform joint some are bones some aren't. These form a heirarchial linked tree structure.
    /// </summary>
    public class RiggedModelNode
    {
        public string Name = "";

        /// <summary>The name of the node in the source file, empty when it has none (<see cref="Name"/> is then generated).</summary>
        public string SourceName { get; internal set; } = string.Empty;

        /// <summary>The local translation of the node as the source file gives it (a matrix node: its decomposition).</summary>
        public Vector3 SourceTranslation { get; internal set; }

        /// <summary>The local rotation of the node as the source file gives it (a matrix node: its decomposition).</summary>
        public Quaternion SourceRotation { get; internal set; } = Quaternion.Identity;

        /// <summary>The local scale of the node as the source file gives it (a matrix node: its decomposition).</summary>
        public Vector3 SourceScale { get; internal set; } = Vector3.One;

        /// <summary>
        /// False when the node's matrix has no translation, rotation and scale form (a skewed matrix): the source TRS are then left
        /// at their defaults and only <see cref="BindLocalTransformMg"/> holds the node transform.
        /// </summary>
        public bool HasSourceTransform { get; internal set; } = true;

        /// <summary>
        /// The weights of the morph targets of the node at rest, its own or those of its mesh, read with the targets (ADR-0410);
        /// empty when the file gives none, which means zero.
        /// </summary>
        public IReadOnlyList<float> MorphWeights { get; internal set; } = Array.Empty<float>();

        /// <summary>True when the source file declares the node an attach point (ADR-0395).</summary>
        public bool IsDeclaredAttachPoint { get; internal set; }

        public int BoneShaderFinalTransformIndex = -1;
        public int SkeletonJointIndex = -1;
        public RiggedModelNode Parent;
        public readonly List<RiggedModelNode> Children = new();

        // probably don't need most of these they are from the debug phase.
        public bool IsTheRootNode = false;
        public bool IsTheGlobalPreTransformNode = false; // marks the node prior to the first bone...   (which is a accumulated pre transform multiplier to other bones)?.
        public bool IsTheFirstBone = false; // marked as root bone.
        public bool IsThisARealBone = false; // a actual bone with a bone offset.
        public bool IsANodeAlongTheBoneRoute = false; // similar to is isThisNodeTransformNecessary but can include the nodes after bones.
        public bool IsThisNodeTransformNecessary = false; // has a requisite transformation in this node that a bone will need later.
        public bool IsThisAMeshNode = false; // is this actually a mesh node.
        public readonly bool IsThisTheFirstMeshNode = false;
        //public RiggedModelMesh meshRef; // no point in this as there can be many refs per node we link in the opposite direction.

        /// <summary>
        /// The inverse offset takes one from model space to bone space to say it will have a position were the bone is in the world.
        /// It is of the world space transform type from model space.
        /// </summary>
        public Matrix InvOffsetMatrixMg
        {
            get => Matrix.Invert(OffsetMatrixMg);
            set => OffsetMatrixMg = Matrix.Invert(value);
        }

        /// <summary>
        /// Typically a chain of local transforms from bone to bone allow one bone to build off the next. 
        /// This is the inverse bind pose position and orientation of a bone or the local inverted bind pose e.g. inverse bone position at a node.
        /// The multiplication of this value by a full transformation chain at that specific node reveals the difference of its current model space orientations to its bind pose orientations.
        /// This is a tranformation from world space towards model space.
        /// </summary>
        public Matrix OffsetMatrixMg { get; set; } = Matrix.Identity;
        /// <summary>
        /// The simplest one to understand this is a transformation of a specific bone in relation to the previous bone.
        /// This is a world transformation that has local properties.
        /// </summary>
        public Matrix BindLocalTransformMg { get; set; } = Matrix.Identity;
        /// <summary>
        /// Mutable local transform used by the runtime animation system.
        /// </summary>
        public Matrix LocalTransformMg { get; set; } = Matrix.Identity;
        /// <summary>
        /// The multiplication of transforms down the tree accumulate this value tracks those accumulations.
        /// While the local transforms affect the particular orientation of a specific bone.
        /// While blender or other apps my allow some scaling or other adjustments from special matrices can be combined with this.
        /// This is a world space transformation. Basically the final world space transform that can be uploaded to the shader after all nodes are processed.
        /// </summary>
        public Matrix CombinedTransformMg { get; set; } = Matrix.Identity;
    }

    /// <summary>
    /// Animations for the animation structure i have all the nodes in the rigged animation and the nodes have lists of frames of animations.
    /// </summary>
    public class RiggedAnimation
    {
        public string TargetNodeConsoleName = "_none_"; //"L_Hand";

        public string AnimationName = "";
        public double DurationInTicks = 0;
        public double DurationInSeconds = 0;
        public double DurationInSecondsLooping = 0;
        public double TicksPerSecond = 0;
        public double SecondsPerFrame = 0;
        public double TicksPerFramePerSecond = 0;
        public int TotalFrames = 0;

        private int _fps = 0;

        //public int MeshAnimationNodeCount;
        public bool HasMeshAnimations = false;
        public bool HasNodeAnimations = false;
        public List<RiggedAnimationNodes> AnimatedNodes;


        public void SetAnimationFpsCreateFrames(int animationFramesPerSecond, RiggedModel model, bool loopAnimation)
        {
            Logs.WriteTrace("________________________________________________________");
            Logs.WriteTrace("Animation name: " + AnimationName + "  DurationInSeconds: " + DurationInSeconds + "  DurationInSecondsLooping: " + DurationInSecondsLooping);
            _fps = animationFramesPerSecond;
            TotalFrames = (int)(DurationInSeconds * (double)(animationFramesPerSecond));
            TicksPerFramePerSecond = TicksPerSecond / (double)(animationFramesPerSecond);
            SecondsPerFrame = (1d / (animationFramesPerSecond));
            CalculateNewInterpolatedAnimationFrames(model, loopAnimation);
        }

        private void CalculateNewInterpolatedAnimationFrames(RiggedModel model, bool loopAnimation)
        {
            // Loop nodes.
            for (int i = 0; i < AnimatedNodes.Count; i++)
            {
                // Make sure we have enough frame orientations alloted for the number of frames.
                AnimatedNodes[i].FrameOrientations = new Matrix[TotalFrames];
                AnimatedNodes[i].FrameOrientationTimes = new double[TotalFrames];

                // print name of node as we loop
                Logs.WriteTrace("name " + AnimatedNodes[i].Name);

                // Loop destination frames.
                for (int j = 0; j < TotalFrames; j++)
                {
                    // Find and set the interpolated value from the s r t elements based on time.
                    var frameTime = j * SecondsPerFrame; // + .0001d;
                    AnimatedNodes[i].FrameOrientations[j] = Interpolate(frameTime, AnimatedNodes[i], loopAnimation);
                    AnimatedNodes[i].FrameOrientationTimes[j] = frameTime;
                }
            }
        }


        /// <summary>
        /// ToDo when we are looping back i think i need to artificially increase the duration in order to get a slightly smoother animation from back to front.
        /// </summary>
        public Matrix Interpolate(double animTime, RiggedAnimationNodes n, bool loopAnimation)
        {
            var durationSecs = DurationInSeconds;
            if (loopAnimation)
            {
                durationSecs = DurationInSecondsLooping;
            }

            while (animTime > durationSecs)
                animTime -= durationSecs;

            var nodeAnim = n;
            // 
            Quaternion q2 = nodeAnim.Rotation[0];
            Vector3 p2 = nodeAnim.Position[0];
            Vector3 s2 = nodeAnim.Scale[0];
            double tq2 = nodeAnim.RotationTime[0];
            double tp2 = nodeAnim.PositionTime[0];
            double ts2 = nodeAnim.ScaleTime[0];
            // 
            int i1 = 0;
            Quaternion q1 = nodeAnim.Rotation[i1];
            Vector3 p1 = nodeAnim.Position[i1];
            Vector3 s1 = nodeAnim.Scale[i1];
            double tq1 = nodeAnim.RotationTime[i1];
            double tp1 = nodeAnim.PositionTime[i1];
            double ts1 = nodeAnim.ScaleTime[i1];
            // 
            int qindex2 = 0; int qindex1 = 0;
            int pindex2 = 0; int pindex1 = 0;
            int sindex2 = 0; int sindex1 = 0;
            //
            var qiat = nodeAnim.RotationTime[^1];
            if (animTime > qiat)
            {
                tq1 = nodeAnim.RotationTime[^1];
                q1 = nodeAnim.Rotation[^1];
                tq2 = nodeAnim.RotationTime[0] + durationSecs;
                q2 = nodeAnim.Rotation[0];
                qindex1 = nodeAnim.Rotation.Count - 1;
                qindex2 = 0;
            }
            else
            {
                //
                for (int frame2 = nodeAnim.Rotation.Count - 1; frame2 > -1; frame2--)
                {
                    var t = nodeAnim.RotationTime[frame2];
                    if (animTime <= t)
                    {
                        //1___
                        q2 = nodeAnim.Rotation[frame2];
                        tq2 = nodeAnim.RotationTime[frame2];
                        qindex2 = frame2; // for output to console only
                                          //2___
                        var frame1 = frame2 - 1;
                        if (frame1 < 0)
                        {
                            frame1 = nodeAnim.Rotation.Count - 1;
                            tq1 = nodeAnim.RotationTime[frame1] - durationSecs;
                        }
                        else
                        {
                            tq1 = nodeAnim.RotationTime[frame1];
                        }
                        q1 = nodeAnim.Rotation[frame1];
                        qindex1 = frame1; // for output to console only
                    }
                }
            }
            //
            var piat = nodeAnim.PositionTime[^1];
            if (animTime > piat)
            {
                tp1 = nodeAnim.PositionTime[^1];
                p1 = nodeAnim.Position[^1];
                tp2 = nodeAnim.PositionTime[0] + durationSecs;
                p2 = nodeAnim.Position[0];
                pindex1 = nodeAnim.Position.Count - 1;
                pindex2 = 0;
            }
            else
            {
                for (int frame2 = nodeAnim.Position.Count - 1; frame2 > -1; frame2--)
                {
                    var t = nodeAnim.PositionTime[frame2];
                    if (animTime <= t)
                    {
                        //1___
                        p2 = nodeAnim.Position[frame2];
                        tp2 = nodeAnim.PositionTime[frame2];
                        pindex2 = frame2; // for output to console only
                                          //2___
                        var frame1 = frame2 - 1;
                        if (frame1 < 0)
                        {
                            frame1 = nodeAnim.Position.Count - 1;
                            tp1 = nodeAnim.PositionTime[frame1] - durationSecs;
                        }
                        else
                        {
                            tp1 = nodeAnim.PositionTime[frame1];
                        }
                        p1 = nodeAnim.Position[frame1];
                        pindex1 = frame1; // for output to console only
                    }
                }
            }
            // scale
            var siat = nodeAnim.ScaleTime[^1];
            if (animTime > siat)
            {
                ts1 = nodeAnim.ScaleTime[^1];
                s1 = nodeAnim.Scale[^1];
                ts2 = nodeAnim.ScaleTime[0] + durationSecs;
                s2 = nodeAnim.Scale[0];
                sindex1 = nodeAnim.Scale.Count - 1;
                sindex2 = 0;
            }
            else
            {
                for (int frame2 = nodeAnim.Scale.Count - 1; frame2 > -1; frame2--)
                {
                    var t = nodeAnim.ScaleTime[frame2];
                    if (animTime <= t)
                    {
                        //1___
                        s2 = nodeAnim.Scale[frame2];
                        ts2 = nodeAnim.ScaleTime[frame2];
                        sindex2 = frame2; // for output to console only
                                          //2___
                        var frame1 = frame2 - 1;
                        if (frame1 < 0)
                        {
                            frame1 = nodeAnim.Scale.Count - 1;
                            ts1 = nodeAnim.ScaleTime[frame1] - durationSecs;
                        }
                        else
                        {
                            ts1 = nodeAnim.ScaleTime[frame1];
                        }
                        s1 = nodeAnim.Scale[frame1];
                        sindex1 = frame1; // for output to console only
                    }
                }
            }


            float tqi;
            float tpi;
            float tsi;

            Quaternion q;
            if (qindex1 != qindex2)
            {
                tqi = (float)GetInterpolationTimeRatio(tq1, tq2, animTime);
                q = Quaternion.Slerp(q1, q2, tqi);
            }
            else
            {
                tqi = (float)tq2;
                q = q2;
            }

            Vector3 p;
            if (pindex1 != pindex2)
            {
                tpi = (float)GetInterpolationTimeRatio(tp1, tp2, animTime);
                p = Vector3.Lerp(p1, p2, tpi);
            }
            else
            {
                tpi = (float)tp2;
                p = p2;
            }

            Vector3 s;
            if (sindex1 != sindex2)
            {
                tsi = (float)GetInterpolationTimeRatio(ts1, ts2, animTime);
                s = Vector3.Lerp(s1, s2, tsi);
            }
            else
            {
                tsi = (float)ts2;
                s = s2;
            }

            ////if (targetNodeConsoleName == n.nodeName || targetNodeConsoleName == "")
            ////{
            //    Logs.WriteTrace("" + "AnimationTime: " + animTime.ToStringTrimed());
            //    Logs.WriteTrace(" q : " + " index1: " + qindex1 + " index2: " + qindex2 + " time1: " + tq1.ToStringTrimed() + "  time2: " + tq2.ToStringTrimed() + "  interpolationTime: " + tqi.ToStringTrimed() + "  quaternion: " + q.ToStringTrimed());
            //    Logs.WriteTrace(" p : " + " index1: " + pindex1 + " index2: " + pindex2 + " time1: " + tp1.ToStringTrimed() + "  time2: " + tp2.ToStringTrimed() + "  interpolationTime: " + tpi.ToStringTrimed() + "  position: " + p.ToStringTrimed());
            //    Logs.WriteTrace(" s : " + " index1: " + sindex1 + " index2: " + sindex2 + " time1: " + ts1.ToStringTrimed() + "  time2: " + ts2.ToStringTrimed() + "  interpolationTime: " + tsi.ToStringTrimed() + "  scale: " + s.ToStringTrimed());
            ////}

            //s *= .01f;

            var ms = Matrix.CreateScale(s);
            var mr = Matrix.CreateFromQuaternion(q);
            var mt = Matrix.CreateTranslation(p);
            var m = mr * ms * mt;
            //var m = mr  * mt;
            return m;
        }

        public double GetInterpolationTimeRatio(double s, double e, double val)
        {
            if (val < s || val > e)
            {
                throw new Exception("RiggedModel.cs RiggedAnimation GetInterpolationTimeRatio the value " + val + " passed to the method must be within the start and end time. ");
            }

            return (val - s) / (e - s);
        }

    }

    /// <summary>
    /// Each node contains lists for Animation frame orientations. 
    /// The initial srt transforms are copied from assimp and a static interpolated orientation frame time set is built.
    /// This is done for the simple reason of efficiency and scalable computational look up speed. 
    /// The trade off is a larger memory footprint per model that however can be mitigated.
    /// </summary>
    public class RiggedAnimationNodes : ObjectBase
    {
        public RiggedModelNode NodeRef;

        // in model tick time
        public readonly List<double> PositionTime = new();
        public readonly List<double> ScaleTime = new();
        public readonly List<double> RotationTime = new();
        public readonly List<Vector3> Position = new();
        public readonly List<Vector3> Scale = new();
        public readonly List<Quaternion> Rotation = new();

        // How each channel is interpolated between its keys; Linear unless the source data says otherwise.
        public AnimationInterpolationMode PositionInterpolation = AnimationInterpolationMode.Linear;
        public AnimationInterpolationMode ScaleInterpolation = AnimationInterpolationMode.Linear;
        public AnimationInterpolationMode RotationInterpolation = AnimationInterpolationMode.Linear;

        // the actual calculated interpolation orientation matrice based on time.
        public double[] FrameOrientationTimes;
        public Matrix[] FrameOrientations;
    }

}