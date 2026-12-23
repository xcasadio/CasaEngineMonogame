using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A closed curve read from <c>Content/Splines/demo.spline</c> and placed by a <see cref="SplineComponent"/> (ADR-0391,
/// ADR-0392). The demo draws the curve as lines, one named range in another colour and the markers as crosses. A cube follows
/// the curve at a steady speed, in units per second, and takes its size from a channel.
/// <para/>
/// While the action is held, a point moves inside an edit session. The demo reads <see cref="SplineComponent.Revision"/> once
/// per update: a preview only draws the line again, and the posts along the curve wait for the end of the gesture.
/// </summary>
public sealed class SplineDemo : Demo
{
    private const string SplineFileName = "Splines/demo.spline";
    private const string SizeChannel = "size";

    // World units per second.
    private const float CubeSpeed = 5f;

    private const int StepsPerSegment = 24;
    private const int PostCount = 40;
    private const float PostHeight = 0.5f;

    // The point the player moves, and how: up and down around its place, this far and at this rate.
    private const int MovedPoint = 4;
    private const float MoveHeight = 3f;
    private const float MoveRate = 2.5f;

    // "hold" keeps the gesture going, "commit" and "cancel" end it that way after a while: for a capture without a player.
    private const string SampleVariable = "CASAENGINE_SPLINE_DEMO_SAMPLE";
    private const float SampleSeconds = 1f;

    private static readonly Color CurveColor = Color.White;
    private static readonly Color RangeColor = Color.Orange;
    private static readonly Color MarkerColor = Color.Cyan;
    private static readonly Color PointColor = Color.LimeGreen;

    private readonly StaticModelComponent[] _posts = new StaticModelComponent[PostCount];
    private CasaEngineGame _game;
    private SplineComponent _spline;
    private StaticModelComponent _cube;
    private Vector3[] _linePoints = [];
    private Color[] _lineColors = [];
    private int _lineCount;
    private int _builtRevision;
    private bool _builtAsPreview;
    private int _sizeChannel;
    private float _distance;
    private SplineEditSession _session;
    private Vector3 _movedFrom;
    private float _heldTime;
    private bool _waitForRelease;
    private string _sample;

    public override string Title => "Spline demo";

    public override string Description =>
        "A closed curve from a .spline asset. A cube follows it at a steady speed and takes its size from a channel; a " +
        "named range has its own colour. Hold the action to move a point: the line follows at once, the posts are placed " +
        "again when the edit is committed.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("move the green point while held, commit on release", "Spline.MovePoint"),
        DemoControl.ForActions("cancel the edit while the point moves", "Spline.CancelEdit"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The cube keeps its speed where the points are far apart and where they are close.",
        "The orange part is the range \"covered\" of the file; the two cyan crosses are its markers, off the curve.",
        "While the point moves, only the line changes. On release the posts join the new curve; after a cancel, everything is as before.",
    };

    public override string DocumentationPath => "docs/engine/splines.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _sample = Environment.GetEnvironmentVariable(SampleVariable) ?? string.Empty;
        var world = game.GameManager.CurrentWorld;

        // The curve of an asset is shared by everyone who holds it: a game that changes its curve works on a copy.
        var asset = game.AssetContentManager.LoadFromFile<SplineAsset>(SplineFileName);
        _spline = new SplineComponent { RuntimeSpline = asset.Spline.Clone() };
        world.AddEntity(new Entity { Name = "spline", RootComponent = _spline });
        _sizeChannel = _spline.Spline.FindChannel(SizeChannel);

        var postModel = CreateBox(game, new Vector3(0.12f, PostHeight, 0.12f), new Color(120, 135, 160));
        for (int i = 0; i < _posts.Length; i++)
        {
            _posts[i] = new StaticModelComponent { StaticModel = postModel };
            world.AddEntity(new Entity { Name = $"spline post {i}", RootComponent = _posts[i] });
        }

        _cube = new StaticModelComponent { StaticModel = CreateBox(game, Vector3.One, new Color(220, 70, 60)) };
        world.AddEntity(new Entity { Name = "spline follower", RootComponent = _cube });

        BuildLine();
        PlacePosts();
        _builtRevision = _spline.Revision;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 13f, 18f), new Vector3(0f, 1f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null)
        {
            return;
        }

        float elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        UpdateGesture(elapsedSeconds);

        // Once per update, whatever the number of changes since the last one. A session that ends without a change does not move
        // the revision: a preview is followed by the whole build in any case.
        if (_spline.Revision != _builtRevision || (_builtAsPreview && !_spline.IsEditing))
        {
            _builtRevision = _spline.Revision;
            _builtAsPreview = _spline.IsEditing;
            BuildLine();
            if (!_builtAsPreview)
            {
                PlacePosts();
            }
        }

        MoveCube(elapsedSeconds);
        DrawLines();
    }

    public override void Clean()
    {
        _session?.Dispose();
        _session = null;
        _waitForRelease = false;
        _heldTime = 0f;
        _builtAsPreview = false;
        _distance = 0f;
        Array.Clear(_posts);
        _cube = null;
        _spline = null;
        _game = null;
    }

    private void UpdateGesture(float elapsedSeconds)
    {
        var spline = _spline.Spline;
        bool isHeld = DemoInput.IsDown(_game, "Spline.MovePoint") || IsSampleHeld();
        if (_session == null)
        {
            if (isHeld && !_waitForRelease)
            {
                _session = spline.BeginEdit();
                _movedFrom = spline.GetPoint(MovedPoint).Position;
                _heldTime = 0f;
            }

            _waitForRelease &= isHeld;
            return;
        }

        if (DemoInput.WasPressed(_game, "Spline.CancelEdit") || (_sample == "cancel" && _heldTime > SampleSeconds))
        {
            // The action must be released before another gesture starts.
            _waitForRelease = true;
            EndGesture(commit: false);
        }
        else if (!isHeld)
        {
            EndGesture(commit: true);
        }
        else
        {
            _heldTime += elapsedSeconds;
            float height = MoveHeight * MathF.Sin(_heldTime * MoveRate);
            spline.SetPointPosition(MovedPoint, _movedFrom + new Vector3(0f, height, 0f));
        }
    }

    private bool IsSampleHeld()
        => _sample is "hold" or "cancel" || (_sample == "commit" && _heldTime <= SampleSeconds);

    private void EndGesture(bool commit)
    {
        if (commit)
        {
            _session.Commit();
        }
        else
        {
            _session.Cancel();
        }

        _session = null;
        _sample = string.Empty;
        Logs.WriteInfo($"[SplineDemo] {(commit ? "committed" : "cancelled")}, point at {_spline.Spline.GetPoint(MovedPoint).Position}, moved from {_movedFrom}");
    }

    private void MoveCube(float elapsedSeconds)
    {
        var spline = _spline.Spline;

        // A distance along the curve, not a parameter: the speed does not depend on how far apart the points are.
        _distance = (_distance + CubeSpeed * elapsedSeconds) % spline.Length;
        var location = spline.GetLocationAtDistance(_distance);
        _cube.LocalPosition = _spline.EvaluateWorldPosition(location);
        _cube.LocalScale = new Vector3(spline.EvaluateChannel(_sizeChannel, location));
        if (_spline.TryEvaluateWorldDirection(location, out var direction))
        {
            _cube.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathF.Atan2(-direction.X, -direction.Z));
        }
    }

    // The light part: enough to show the gesture.
    private void BuildLine()
    {
        var spline = _spline.Spline;
        _lineCount = spline.SegmentCount * StepsPerSegment;
        if (_linePoints.Length <= _lineCount)
        {
            _linePoints = new Vector3[_lineCount + 1];
            _lineColors = new Color[_lineCount];
        }

        for (int i = 0; i < _lineCount; i++)
        {
            int segment = i / StepsPerSegment;
            int step = i % StepsPerSegment;
            _linePoints[i] = _spline.EvaluateWorldPosition(new SplineLocation(segment, step / (float)StepsPerSegment));
            bool isCovered = spline.IsInRange(0, new SplineLocation(segment, (step + 0.5f) / StepsPerSegment));
            _lineColors[i] = isCovered ? RangeColor : CurveColor;
        }

        _linePoints[_lineCount] = _linePoints[0];
    }

    // The heavy part, stood in for by the posts: once per gesture.
    private void PlacePosts()
    {
        var spline = _spline.Spline;
        for (int i = 0; i < _posts.Length; i++)
        {
            var location = spline.GetLocationAtDistance(spline.Length * i / _posts.Length);
            _posts[i].LocalPosition = _spline.EvaluateWorldPosition(location) - new Vector3(0f, PostHeight * 0.5f, 0f);
        }
    }

    private void DrawLines()
    {
        var lines = _game.Line3dRendererComponent;
        for (int i = 0; i < _lineCount; i++)
        {
            lines.AddLine(_linePoints[i], _linePoints[i + 1], _lineColors[i]);
        }

        var spline = _spline.Spline;
        for (int i = 0; i < spline.MarkerCount; i++)
        {
            var marker = spline.GetMarker(i);
            DrawCross(lines, Vector3.Transform(marker.Position, _spline.WorldMatrixWithScale), marker.Value, MarkerColor);
        }

        DrawCross(lines, _spline.EvaluateWorldPosition(new SplineLocation(MovedPoint, 0f)), 0.6f, PointColor);
    }

    private static void DrawCross(Line3dRendererComponent lines, Vector3 center, float halfSize, Color color)
    {
        lines.AddLine(center - Vector3.UnitX * halfSize, center + Vector3.UnitX * halfSize, color);
        lines.AddLine(center - Vector3.UnitY * halfSize, center + Vector3.UnitY * halfSize, color);
        lines.AddLine(center - Vector3.UnitZ * halfSize, center + Vector3.UnitZ * halfSize, color);
    }

    private static StaticModel CreateBox(CasaEngineGame game, Vector3 size, Color color)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        model.Meshes[0].Initialize(game.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color, AmbientColor = new Vector3(0.25f) };
        return model;
    }
}
