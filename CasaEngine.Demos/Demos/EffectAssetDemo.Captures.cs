using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

// The images of the scene an effect takes (ADR-0568): CASAENGINE_VFX_CAPTURE_SAMPLE names the project folder. Four cutscenes play at
// once, each on a director of its own: the same effect on two tiles of the ground, a soldier cut in two, and two running soldiers of
// one render group on a waving surface. Each cutscene plays its effect and hides what the effect shows at the same step (ADR-0463); on
// the render clock both appear in the same frame.
public sealed partial class EffectAssetDemo
{
    private const string CaptureSampleVariable = "CASAENGINE_VFX_CAPTURE_SAMPLE";
    private const string CaptureStandIn = "AnchorPoseRig";
    private const string CaptureGroup = "party";
    private static readonly string[] CapturePartyClips = ["Soldier_Run", "Soldier_Walk"];

    private readonly List<CaptureShow> _captureShows = [];
    private readonly List<(SkinnedMeshComponent Mesh, string Clip)> _captureActors = [];

    // The camera looks along +Z, so +X is on the left of the screen.
    private void SetUpCaptures(string directory)
    {
        AssetContentManager assets = _game.AssetContentManager;
        LoadSample(directory, "CaptureCut", CaptureStandIn);

        AddCaptureShow("Tile, blue", "CaptureGround", "ground", AddTile("BlueTile", new Vector3(3f, 0.1f, 2.6f), new Color(70, 110, 190), new Color(150, 180, 230)));
        AddCaptureShow("Tile, orange", "CaptureGround", "ground", AddTile("OrangeTile", new Vector3(3f, 0.1f, -0.8f), new Color(190, 100, 40), new Color(240, 190, 110)));

        _characterEntity.Name = "CutSoldier";
        _characterEntity.RootComponent.LocalPosition = new Vector3(0f, 0f, 0f);
        _captureActors.Add((_character, "Soldier_Idle"));
        AddCaptureShow("Entity cut in two", "CaptureCut", "target", _characterEntity);

        var centre = new Entity { Name = "PartyCentre", RootComponent = new TransformComponent { LocalPosition = new Vector3(-2.9f, 0f, 0f) } };
        _world.AddEntity(centre);
        for (int index = 0; index < CapturePartyClips.Length; index++)
        {
            Entity member = assets.LoadCopy<Entity>(_sampleStandInId);
            member.Name = $"PartyMember{index + 1}";
            member.RootComponent.LocalPosition = centre.RootComponent.LocalPosition + new Vector3(index == 0 ? 0.6f : -0.6f, 0f, 0f);
            member.AddComponent(new RenderGroupComponent { Group = CaptureGroup });
            _captureActors.Add(((SkinnedMeshComponent)member.RootComponent, CapturePartyClips[index]));
            _world.AddEntity(member);
        }

        AddCaptureShow("Group on a surface", "CaptureGroup", "centre", centre);

        _renderClock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        _renderClock.AdvancesWithWorld = false;
        foreach (CaptureShow show in _captureShows)
        {
            show.Director.RenderInterpolationClock = _renderClock;
        }

        void AddCaptureShow(string label, string cutscene, string role, Entity entity)
        {
            CutsceneAsset asset = assets.LoadCopy<CutsceneAsset>(FindSampleAsset(directory, cutscene + ".cutscene"));
            _captureShows.Add(new CaptureShow(label, asset, new Dictionary<string, Entity> { [role] = entity }, _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond)));
        }
    }

    private static Guid FindSampleAsset(string directory, string fileName)
    {
        var catalog = JsonHelper.ParseObject(File.ReadAllText(Path.Combine(directory, "AssetInfos.json")));
        return (Guid)catalog["asset_infos"].First(entry => ((string)entry["file_name"]).EndsWith("\\" + fileName, StringComparison.Ordinal))["id"];
    }

    private Entity AddTile(string name, Vector3 position, Color dark, Color light)
    {
        const int checks = 6;
        const int texelsPerCheck = 32;
        const int size = checks * texelsPerCheck;
        var texels = new Color[size * size];
        for (int index = 0; index < texels.Length; index++)
        {
            texels[index] = (index % size / texelsPerCheck + index / size / texelsPerCheck) % 2 == 0 ? dark : light;
        }

        var texture = new Texture2D(_game.GraphicsDevice, size, size);
        texture.SetData(texels);
        _holds.Add(texture);
        var tile = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(3f, 0.2f, 3f)) };
        tile.StaticModel.Meshes[0].Initialize(_game.GraphicsDevice);
        tile.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { BasColor = texture };
        tile.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = tile };
        _world.AddEntity(entity);
        return entity;
    }

    private void PlayCaptures()
    {
        foreach ((SkinnedMeshComponent mesh, string clip) in _captureActors)
        {
            if (!mesh.PlayAnimation(clip))
            {
                throw new InvalidOperationException($"The capture sample requires the {clip} clip.");
            }
        }

        foreach (CaptureShow show in _captureShows)
        {
            // Replayed before its end: what the last play hid is shown again.
            show.Director.Stop();
            show.Director.StopEffects();
            foreach (Entity entity in show.Roles.Values)
            {
                entity.IsVisible = true;
            }

            show.Director.Play(show.Cutscene, show.Roles);
            if (!show.Director.IsPlaying)
            {
                throw new InvalidOperationException($"Cannot play {show.Cutscene.Name}: "
                    + string.Join("; ", show.Director.GetDebugSnapshot().ValidationMessages.Select(message => message.Message)));
            }
        }

        LogCaptureStep();
    }

    private void StepCaptures()
    {
        _playStep++;
        bool playing = false;
        foreach (CaptureShow show in _captureShows)
        {
            show.Director.Step();
            playing |= show.Director.IsPlaying;
        }

        LogCaptureStep();
        if (_playCount == 1 && _playStep == _pauseAtStep)
        {
            _paused = true;
            _accumulatedSeconds = 0d;
        }

        if (!playing)
        {
            _firstPlayDone = true;
            Logs.WriteInfo($"[EffectAssetDemo] play {_playCount} of the captures ended at step {_playStep}.");
            _restartCountdown = RestartDelaySteps;
        }
    }

    private void LogCaptureStep()
    {
        _trace.Clear();
        foreach (CaptureShow show in _captureShows)
        {
            string shown = show.Director.EffectCount > 0 ? "its image" : show.Roles.Values.All(entity => entity.IsVisible) ? "the original" : "nothing";
            string line = $"{show.Label}: {shown}";
            _trace.Add(line);
            Logs.WriteInfo($"[SceneCaptures] step {_playStep} | {line}");
        }
    }

    private void CleanCaptures()
    {
        foreach (CaptureShow show in _captureShows)
        {
            _world.RuntimeSystems.ReleaseCutsceneDirector(show.Director);
        }

        _captureShows.Clear();
        _captureActors.Clear();
    }

    private sealed record CaptureShow(string Label, CutsceneAsset Cutscene, Dictionary<string, Entity> Roles, CutsceneDirector Director);
}
