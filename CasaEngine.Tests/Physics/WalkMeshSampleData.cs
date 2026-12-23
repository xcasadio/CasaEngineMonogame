using System.Globalization;
using System.Text;
using CasaEngine.EditorServices.Physics;
using CasaEngine.Tests.Audio;
using CasaEngine.Engine.Physics;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The generator of the data of Projects/WalkMeshSample (plan T6.2): a Z-up collision mesh of two levels joined by a ramp, with a pit,
/// a balcony above the lower level, a gate that can be locked and a handful of segments and points; the world that places the
/// camera and the characters on it; the small textures, materials and the catalogue. Everything is written with fixed
/// formats, so the bytes are the same on every machine: <see cref="WalkMeshSampleDataTests"/> compares each file with the
/// committed one. To write the files again after a change, run that test class with the environment variable
/// <c>WALKMESH_SAMPLE_WRITE</c> set to the folder of the project.
/// <para/>
/// The surface, seen from above (x to the right, y up, units are metres; the heights are in brackets):
/// <code>
///  y=4   |B B . . .|         . . . .   balcony B (z 3) over the lower level, x -8..-4, y 2..4
///        |         |
///  y=0   | lower   |P P| ramp |   plateau          pit P: x -4..-2, y -2..2 (no floor)
///        | level   |   | 0..2 |   (z 2)  | gate |  ramp: x 0..4, y -2..2 (z 0 to 2)
///  y=-4  | (z 0)   |   |      |          | x 8..10, entry locked at load
///        x=-8     x=-4 x=0    x=4        x=8      x=10
/// </code>
/// </summary>
internal static class WalkMeshSampleData
{
    // The walk mesh.

    public const string CollisionMeshName = "field-collision-mesh";

    /// <summary>The triangles of the gate carry this flag; the sample script locks their entry.</summary>
    public const uint GateFlag = 1;

    public const double BalconyHeight = 3.0;

    public static readonly double[] GridX = [-8, -6, -4, -2, 0, 2, 4, 6, 8, 10];
    public static readonly double[] GridY = [-4, -2, 0, 2, 4];

    /// <summary>Height of the lower level (x up to 0), of the ramp (x 0 to 4) and of the plateau (x from 4).</summary>
    public static double FloorHeight(double x) => x <= 0 ? 0 : x >= 4 ? 2 : x / 2;

    // The characters. The root of a character is the centre of its box, GroundOffset above the plane it stands on.

    public const double GroundOffset = 0.4;
    public const double CharacterRadius = 0.3;
    public const double FixedStep = 1.0 / 30.0;

    /// <summary>The path of the patrol on the plateau, in order. The points of the walk mesh carry these positions.</summary>
    public static readonly (double X, double Y, double Z)[] Waypoints =
    [
        (5, -3, 2), (7, -3, 2), (7, 3, 2), (5, 3, 2),
    ];

    public static readonly (double X, double Y, double Z) PlayerStart = (-6.5, -3.0, FloorHeight(-6.5) + GroundOffset);
    public static readonly (double X, double Y, double Z) FollowerStart = (-3.5, -3.0, FloorHeight(-3.5) + GroundOffset);
    public static readonly (double X, double Y, double Z) PatrolStart = (Waypoints[0].X, Waypoints[0].Y, Waypoints[0].Z + GroundOffset);
    public static readonly (double X, double Y, double Z) PillarPosition = (-1.0, 1.2, 1.0);
    public static readonly (double X, double Y, double Z) LadderPolePosition = (-7.0, 2.05, 1.5);

    public static readonly (double X, double Y, double Z) LadderBottom = (-7.0, 1.8, 0.0);
    public static readonly (double X, double Y, double Z) LadderTop = (-7.0, 2.3, BalconyHeight);

    public static readonly (int Id, (double X, double Y, double Z) Start, (double X, double Y, double Z) End, string Kind, bool NoSlide, string Property, string Value)[] Segments =
    [
        (1, (2, -2, 1), (2, 2, 1), "checkpoint", false, "label", "middle of the ramp"),
        (2, (-4, -2, 0), (-4, 2, 0), "pit-edge", true, "label", "west edge of the pit"),
        (3, (8, -4, 2), (8, 4, 2), "gate", false, "to", "east room"),
    ];

    public const int FirstWaypointPointId = 11;
    public const int LadderBottomPointId = 21;
    public const int LadderTopPointId = 22;

    // The walk of the startup cutscene (ADR-0355): a FollowPath that takes the player from its start round the pit, up the ramp and
    // onto the plateau, a point a metre apart every half second. Each point after the first raises the step event, which the
    // script answers with the step sound. The root of the player is GroundOffset above the floor at each point.

    public const string WalkCutsceneFile = "Cutscenes/walk.cutscene";
    public const string WalkCutsceneName = "walk-cutscene";
    public const string StepEventName = "step";
    public const double WalkPointInterval = 0.5;

    /// <summary>The floor positions of the walk, in order; the first is the start of the player.</summary>
    public static readonly (double X, double Y)[] WalkFloorPoints =
    [
        (-6.5, -3), (-5.5, -3), (-4.5, -3), (-3.5, -3), (-2.5, -3), (-1.5, -3), (-0.5, -3),
        (-0.5, -2), (-0.5, -1), (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0),
    ];

    /// <summary>The root positions of the walk: <see cref="WalkFloorPoints"/> at the floor height plus <see cref="GroundOffset"/>.</summary>
    public static (double X, double Y, double Z) WalkPoint(int index)
        => (WalkFloorPoints[index].X, WalkFloorPoints[index].Y, FloorHeight(WalkFloorPoints[index].X) + GroundOffset);

    // The textures of the boxes.

    public const int TextureSize = 8;

    public static readonly (string Name, Color Fill, Color Edge)[] Colors =
    [
        ("player", new Color(240, 200, 40), new Color(150, 110, 10)),
        ("patrol", new Color(70, 130, 235), new Color(30, 70, 150)),
        ("follower", new Color(80, 200, 100), new Color(30, 120, 50)),
        ("pillar", new Color(150, 150, 165), new Color(80, 80, 95)),
    ];

    // The camera.

    public static readonly (double X, double Y, double Z) CameraPosition = (1.5, -14.5, 11.5);
    public static readonly (double X, double Y, double Z) CameraTarget = (1.5, 0.5, 1.0);
    public const double CameraFieldOfView = 0.85;
    public const int WindowWidth = 960;
    public const int WindowHeight = 540;

    // Names and ids.

    public const string WorldFile = "WalkMeshWorld.world";
    public const string ProjectFile = "WalkMeshSample.json";
    public const string ScriptClassName = "CasaEngine.WalkMeshSample.WalkMeshSampleScript";

    public static readonly Guid WorldId = Id(1);
    public static readonly Guid BoxModelId = Guid.Parse("d44ad788-099a-44bd-ac40-12a5078b838c");
    public static readonly Guid CollisionMeshId = Id(2);
    public static readonly Guid WalkCutsceneId = Id(40);
    public static readonly Guid StepWavId = Id(41);
    public static readonly Guid StepSoundId = Id(42);

    public static Guid ImageId(int color) => Id(10 + color * 3);

    public static Guid TextureId(int color) => Id(11 + color * 3);

    public static Guid MaterialId(int color) => Id(12 + color * 3);

    private static Guid EntityId(int index) => Id(100 + index);

    private static Guid Id(int number) => Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"7a1f{number:x4}-5c3e-4b6d-9a20-0000000f7f00"));

    // The surface.

    /// <summary>A cell of the grid: the column, the row, and whether it belongs to the balcony.</summary>
    public readonly record struct Cell(int Column, int Row, bool Balcony);

    /// <summary>The cells of the surface, in the order of the triangles: the lower level, the ramp and the plateau by rows, then the balcony.</summary>
    public static IReadOnlyList<Cell> Cells()
    {
        var cells = new List<Cell>();
        for (var row = 0; row < GridY.Length - 1; row++)
        {
            for (var column = 0; column < GridX.Length - 1; column++)
            {
                var rampBeside = (column == 4 || column == 5) && (row == 0 || row == 3);
                var pit = column == 2 && (row == 1 || row == 2);
                if (!rampBeside && !pit)
                {
                    cells.Add(new Cell(column, row, false));
                }
            }
        }

        cells.Add(new Cell(0, 3, true));
        cells.Add(new Cell(1, 3, true));
        return cells;
    }

    /// <summary>
    /// The whole <c>.collisionMesh</c> file (version 2), written by <see cref="CollisionTriangleMeshWriter"/> from a
    /// <see cref="CollisionTriangleMesh"/> built here: Z up, the triangles counter-clockwise seen from above.
    /// </summary>
    public static byte[] BuildCollisionMesh()
    {
        var vertexIndexes = new Dictionary<(int, int, bool), int>();
        var vertices = new List<Vector3>();
        int Vertex(int column, int row, bool balcony)
        {
            if (!vertexIndexes.TryGetValue((column, row, balcony), out var index))
            {
                index = vertices.Count;
                vertexIndexes.Add((column, row, balcony), index);
                var x = GridX[column];
                vertices.Add(new Vector3((float)x, (float)GridY[row], (float)(balcony ? BalconyHeight : FloorHeight(x))));
            }

            return index;
        }

        var triangles = new List<(int V0, int V1, int V2, bool Gate)>();
        foreach (var cell in Cells())
        {
            var p00 = Vertex(cell.Column, cell.Row, cell.Balcony);
            var p10 = Vertex(cell.Column + 1, cell.Row, cell.Balcony);
            var p11 = Vertex(cell.Column + 1, cell.Row + 1, cell.Balcony);
            var p01 = Vertex(cell.Column, cell.Row + 1, cell.Balcony);
            var gate = !cell.Balcony && cell.Column == 8;
            triangles.Add((p00, p10, p11, gate));
            triangles.Add((p00, p11, p01, gate));
        }

        // The neighbour across the edge a to b is the triangle that has the edge b to a.
        var edgeOwners = new Dictionary<(int, int), int>();
        for (var index = 0; index < triangles.Count; index++)
        {
            var (v0, v1, v2, _) = triangles[index];
            edgeOwners[(v0, v1)] = index;
            edgeOwners[(v1, v2)] = index;
            edgeOwners[(v2, v0)] = index;
        }

        int Neighbor(int a, int b) => edgeOwners.TryGetValue((b, a), out var owner) ? owner : CollisionMeshTriangle.NoNeighbour;

        var meshTriangles = new List<CollisionMeshTriangle>();
        foreach (var (v0, v1, v2, gate) in triangles)
        {
            meshTriangles.Add(new CollisionMeshTriangle(
                v0, v1, v2, Neighbor(v0, v1), Neighbor(v1, v2), Neighbor(v2, v0), flags: gate ? GateFlag : 0u));
        }

        var segments = new List<CollisionMeshSegment>();
        foreach (var segment in Segments)
        {
            segments.Add(new CollisionMeshSegment(
                segment.Id, ToVector(segment.Start), ToVector(segment.End), segment.Kind, true, segment.NoSlide,
                new Dictionary<string, string> { [segment.Property] = segment.Value }));
        }

        var points = new List<CollisionMeshPoint>();
        for (var index = 0; index < Waypoints.Length; index++)
        {
            points.Add(new CollisionMeshPoint(FirstWaypointPointId + index, ToVector(Waypoints[index]), "waypoint"));
        }

        points.Add(new CollisionMeshPoint(LadderBottomPointId, ToVector(LadderBottom), "ladder-bottom"));
        points.Add(new CollisionMeshPoint(LadderTopPointId, ToVector(LadderTop), "ladder-top"));

        var mesh = new CollisionTriangleMesh(vertices, meshTriangles, Vector3.UnitZ, segments: segments, points: points);
        using var stream = new MemoryStream();
        CollisionTriangleMeshWriter.Write(mesh, stream);
        return stream.ToArray();
    }

    private static Vector3 ToVector((double X, double Y, double Z) value) => new((float)value.X, (float)value.Y, (float)value.Z);

    // The world.

    private static JObject Vec(double x, double y, double z) => new() { ["x"] = R(x), ["y"] = R(y), ["z"] = R(z) };

    private static double R(double value) => Math.Round(value, 5) + 0.0;

    private static JObject Coordinates((double X, double Y, double Z) position, (double X, double Y, double Z) scale, Quaternion rotation) => new()
    {
        ["position"] = Vec(position.X, position.Y, position.Z),
        ["scale"] = Vec(scale.X, scale.Y, scale.Z),
        ["rotation"] = new JObject { ["x"] = R(rotation.X), ["y"] = R(rotation.Y), ["z"] = R(rotation.Z), ["w"] = R(rotation.W) },
    };

    private static JObject Component(string type, JObject? coordinates = null)
    {
        var component = new JObject
        {
            ["id"] = Guid.Empty.ToString(),
            ["name"] = type,
            ["type"] = type,
        };
        if (coordinates != null)
        {
            component["coordinates"] = coordinates;
            component["children_component"] = new JArray();
        }

        return component;
    }

    private static JObject EntityReference(int index, string name, JObject root, params JObject[] components)
    {
        return new JObject
        {
            ["asset_id"] = Guid.Empty.ToString(),
            ["entity"] = new JObject
            {
                ["id"] = EntityId(index).ToString(),
                ["name"] = name,
                ["root_component"] = root,
                ["components"] = new JArray(components),
                ["script_class_name"] = null,
                ["flow_graph"] = new JObject
                {
                    ["type"] = "sequence",
                    ["id"] = 1,
                    ["name"] = "sequence",
                    ["description"] = null,
                    ["nodes"] = new JArray(),
                },
            },
        };
    }

    private static JObject BoxRoot((double X, double Y, double Z) position, (double X, double Y, double Z) scale, int color)
    {
        var root = Component("StaticModelComponent", Coordinates(position, scale, Quaternion.Identity));
        root["static_model_asset_id"] = BoxModelId.ToString();
        root["cast_shadows"] = false;
        root["receive_shadows"] = false;
        root["material_slot_overrides"] = new JArray
        {
            new JObject { ["slot_name"] = "Mesh", ["slot_index"] = 0, ["material_asset_id"] = MaterialId(color).ToString() },
        };
        return root;
    }

    private static JObject Controller(double maxSpeed, bool raisesPush, bool raisesSegments)
    {
        var component = Component("CharacterControllerComponent");
        component["settings"] = new JObject
        {
            ["radius"] = CharacterRadius,
            ["height"] = 0.8,
            ["skin_width"] = 0.02,
            ["max_horizontal_speed"] = maxSpeed,
            ["acceleration"] = 1000.0,
            ["deceleration"] = 1000.0,
            ["gravity"] = 0.0,
            ["field_move_mode"] = "HeadingDeflect",
            ["ground_offset"] = GroundOffset,
            ["slope_mode"] = "PerAxis",
            ["orient_to_heading"] = true,
            ["raises_push_on_contact"] = raisesPush,
            ["raises_segment_events"] = raisesSegments,
        };
        return component;
    }

    private static JObject Solid(double radius, double halfHeight, bool interactive)
    {
        var component = Component("SolidCylinderComponent");
        component["radius"] = radius;
        component["half_height"] = halfHeight;
        component["is_solid"] = true;
        component["is_interactive"] = interactive;
        return component;
    }

    /// <summary>The rotation of a camera at <see cref="CameraPosition"/> that looks at <see cref="CameraTarget"/> with +Z up.</summary>
    public static Quaternion CameraRotation()
    {
        var forward = Vector3.Normalize(new Vector3(
            (float)(CameraTarget.X - CameraPosition.X), (float)(CameraTarget.Y - CameraPosition.Y), (float)(CameraTarget.Z - CameraPosition.Z)));
        var matrix = Matrix.CreateWorld(Vector3.Zero, forward, Vector3.UnitZ);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix));
    }

    /// <summary>The names of the entities of the world, in order.</summary>
    public static readonly string[] EntityNames = ["camera", "field", "player", "follower", "patrol", "pillar", "ladder"];

    public static byte[] BuildWorld()
    {
        var camera = Component("PerspectiveCameraComponent", Coordinates(CameraPosition, (1, 1, 1), CameraRotation()));
        camera["view_distance"] = 199;
        camera["viewport"] = new JObject
        {
            ["x"] = 0, ["y"] = 0, ["w"] = WindowWidth, ["h"] = WindowHeight, ["min_depth"] = 0.1, ["max_depth"] = 200,
        };
        camera["fieldOfView"] = CameraFieldOfView;
        camera["picture_offset"] = new JObject { ["x"] = 0, ["y"] = 0 };

        var field = Component("TransformComponent", Coordinates((0, 0, 0), (1, 1, 1), Quaternion.Identity));
        var collisionMesh = Component("CollisionMeshComponent");
        collisionMesh["collision_mesh"] = CollisionMeshName;

        var references = new JArray
        {
            EntityReference(0, "camera", camera),
            EntityReference(1, "field", field, collisionMesh),
            EntityReference(2, "player", BoxRoot(PlayerStart, (0.6, 0.6, 0.8), 0), Controller(4.0, true, true), Solid(CharacterRadius, 0.5, false)),
            EntityReference(3, "follower", BoxRoot(FollowerStart, (0.6, 0.6, 0.8), 2), Controller(3.0, false, false), Solid(0.35, 0.5, true)),
            EntityReference(4, "patrol", BoxRoot(PatrolStart, (0.6, 0.6, 0.8), 1), Controller(2.5, false, true), Solid(0.35, 0.5, true)),
            EntityReference(5, "pillar", BoxRoot(PillarPosition, (0.8, 0.8, 2.0), 3), Solid(0.5, 1.2, true)),
            EntityReference(6, "ladder", BoxRoot(LadderPolePosition, (0.12, 0.12, 3.0), 3)),
        };

        var world = new JObject
        {
            ["id"] = WorldId.ToString(),
            ["name"] = "WalkMeshWorld",
            ["entity_references"] = references,
            ["script_class_name"] = ScriptClassName,
            ["game_mode_asset_id"] = Guid.Empty.ToString(),
            ["space_policy"] = "identity_3d_z_up",
            ["character_motion_fixed_step"] = R(FixedStep),
            ["startup_cutscene_asset_id"] = WalkCutsceneId.ToString(),
            ["environment"] = new JObject
            {
                ["type"] = "None",
                ["background_mode"] = "SolidColor",
                ["background_color"] = new JObject { ["r"] = 20, ["g"] = 20, ["b"] = 28, ["a"] = 255 },
            },
        };
        return Utf8(world.ToString(Formatting.Indented) + "\n");
    }

    // The cutscene and its sound.

    public static byte[] BuildWalkCutscene()
    {
        var points = new JArray();
        for (var index = 0; index < WalkFloorPoints.Length; index++)
        {
            var (x, y, z) = WalkPoint(index);
            var point = new JObject { ["time"] = R(index * WalkPointInterval), ["position"] = Vec(x, y, z) };
            if (index > 0)
            {
                point["event"] = new JObject { ["name"] = StepEventName, ["payload"] = index % 2 == 1 ? "left" : "right" };
            }

            points.Add(point);
        }

        var cutscene = new JObject
        {
            ["id"] = WalkCutsceneId.ToString(),
            ["name"] = WalkCutsceneName,
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["schema_version"] = 1,
            ["root_action"] = new JObject { ["type"] = "FollowPath", ["entity"] = "player", ["points"] = points },
        };
        return Utf8(cutscene.ToString(Formatting.Indented) + "\n");
    }

    /// <summary>The step: a short 551 Hz triangle wave (60 ms) that fades out, integer samples so the bytes never change.</summary>
    public static byte[] BuildStepWav()
    {
        const int sampleRate = 22050;
        const int period = 40;
        const int count = 1320;
        const int amplitude = 7000;
        var quarter = period / 4;
        var data = new byte[count * 2];
        for (var i = 0; i < count; i++)
        {
            var phase = i % period;
            var level = phase < period / 2 ? phase - quarter : 3 * quarter - phase;
            var sample = (short)(level * amplitude / quarter * (count - i) / count);
            data[i * 2] = (byte)(sample & 0xFF);
            data[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
        }

        return WavBuilder.Create(WavBuilder.PcmFormatTag, sampleRate, 1, 16, data);
    }

    public static byte[] BuildStepSound()
    {
        var sound = new JObject
        {
            ["id"] = StepSoundId.ToString(),
            ["name"] = "step-sound",
            ["audio_file_asset_id"] = StepWavId.ToString(),
            ["volume"] = 0.6,
            ["pitch"] = 0.0,
            ["is_looped"] = false,
            ["bus_name"] = "Sfx",
            ["is_streaming"] = false,
        };
        return Utf8(sound.ToString(Formatting.Indented) + "\n");
    }

    // The textures, the materials, the catalogue and the project.

    public static byte[] BuildImage(int color)
    {
        var (_, fill, edge) = Colors[color];
        return SpriteCutsceneSampleImages.WritePng(TextureSize, TextureSize,
            (x, y) => x == 0 || y == 0 || x == TextureSize - 1 || y == TextureSize - 1 ? edge : fill);
    }

    public static byte[] BuildTexture(int color)
    {
        var name = Colors[color].Name;
        var texture = new JObject
        {
            ["id"] = TextureId(color).ToString(),
            ["name"] = $"{name}-texture",
            ["texture_asset_id"] = ImageId(color).ToString(),
            ["sampler_state"] = new JObject
            {
                ["texture_filter"] = "Point",
                ["address_u"] = "Clamp",
                ["address_v"] = "Clamp",
                ["address_w"] = "Clamp",
                ["border_color"] = new JObject { ["r"] = 255, ["g"] = 255, ["b"] = 255, ["a"] = 255 },
                ["max_anisotropy"] = 4,
                ["max_mip_level"] = 0,
                ["mip_map_level_of_detail_bias"] = 0.0,
                ["comparison_function"] = "Never",
                ["filter_mode"] = "Default",
            },
        };
        return Utf8(texture.ToString(Formatting.Indented) + "\n");
    }

    public static byte[] BuildMaterial(int color)
    {
        var name = Colors[color].Name;
        var material = new JObject
        {
            ["id"] = MaterialId(color).ToString(),
            ["name"] = $"{name}-material",
            ["definition_id"] = "unlit-texture",
            ["shader_asset_id"] = Guid.Empty.ToString(),
            ["is_transparent"] = false,
            ["queue"] = "Opaque",
            ["cast_shadows"] = false,
            ["receive_shadows"] = false,
            ["blend_state"] = "Opaque",
            ["depth_stencil_state"] = "Default",
            ["rasterizer_state"] = "CullCounterClockwise",
            ["sampler_state"] = "AnisotropicClamp",
            ["properties"] = new JObject { ["base_color_texture"] = TextureId(color).ToString() },
        };
        return Utf8(material.ToString(Formatting.Indented) + "\n");
    }

    public static byte[] BuildAssetInfos()
    {
        var infos = new JArray
        {
            Info(WorldId, "WalkMeshWorld", WorldFile, "world"),
            Info(CollisionMeshId, CollisionMeshName, "Meshes\\field.collisionMesh", "collisionmesh"),
            Info(BoxModelId, "box-model", "Models\\box.staticModel", "staticmodel"),
            Info(WalkCutsceneId, WalkCutsceneName, "Cutscenes\\walk.cutscene", "cutscene"),
            Info(StepWavId, "step-wav", "Audio\\step.wav", "wav"),
            Info(StepSoundId, "step-sound", "Audio\\step.sound", "sound"),
        };
        for (var color = 0; color < Colors.Length; color++)
        {
            var name = Colors[color].Name;
            infos.Add(Info(ImageId(color), $"{name}-image", $"Images\\{name}.png", "png"));
            infos.Add(Info(TextureId(color), $"{name}-texture", $"Images\\{name}.texture", "texture"));
            infos.Add(Info(MaterialId(color), $"{name}-material", $"Models\\{name}.material", "material"));
        }

        return Utf8(new JObject { ["asset_infos"] = infos }.ToString(Formatting.Indented) + "\n");
    }

    public static byte[] BuildProject()
    {
        var project = new JObject
        {
            ["WindowTitle"] = "Walk Mesh Sample",
            ["ProjectName"] = "WalkMeshSample",
            ["FirstScreenName"] = "",
            ["AllowUserResizing"] = true,
            ["IsFixedTimeStep"] = false,
            ["IsMouseVisible"] = true,
            ["FirstWorldLoaded"] = WorldFile,
            ["GameplayDllName"] = "CasaEngine.WalkMeshSample.dll",
            ["ExternalToolsDirectory"] = "ExternalTools",
            ["DebugIsFullScreen"] = false,
            ["DebugHeight"] = WindowHeight,
            ["DebugWidth"] = WindowWidth,
            ["VSyncEnabled"] = true,
        };
        return Utf8(project.ToString(Formatting.Indented) + "\n");
    }

    /// <summary>Every generated file of the project, by its path relative to the project folder (with forward slashes).</summary>
    public static IReadOnlyDictionary<string, byte[]> Files()
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ProjectFile] = BuildProject(),
            ["AssetInfos.json"] = BuildAssetInfos(),
            [WorldFile] = BuildWorld(),
            ["Meshes/field.collisionMesh"] = BuildCollisionMesh(),
            [WalkCutsceneFile] = BuildWalkCutscene(),
            ["Audio/step.wav"] = BuildStepWav(),
            ["Audio/step.sound"] = BuildStepSound(),
        };
        for (var color = 0; color < Colors.Length; color++)
        {
            var name = Colors[color].Name;
            files[$"Images/{name}.png"] = BuildImage(color);
            files[$"Images/{name}.texture"] = BuildTexture(color);
            files[$"Models/{name}.material"] = BuildMaterial(color);
        }

        return files;
    }

    private static JObject Info(Guid id, string name, string fileName, string type) => new()
    {
        ["id"] = id.ToString(),
        ["name"] = name,
        ["file_name"] = fileName,
        ["asset_type"] = type,
    };

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text.Replace("\r\n", "\n"));
}
