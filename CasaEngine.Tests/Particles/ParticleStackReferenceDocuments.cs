using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The <c>.particle</c> documents whose playback is kept across the change of the emitter model (ADR-0656): one full profile per
/// family of settings, every field away from its default, then the same document with each field removed, each boolean flipped
/// and each closed list at each of its values, for every version the reader accepts. They are text only, so that the change of
/// the C# model does not change them.
/// </summary>
internal static class ParticleStackReferenceDocuments
{
    /// <summary>The last version written with fixed setting groups; the set does not grow with the versions that follow.</summary>
    public const int LastFixedVersion = 10;

    private const string Curve = """{"keys":[{"time":0,"value":0.4},{"time":0.5,"value":1.3},{"time":1,"value":0.2}]}""";

    private const string Gradient = """
        {"color_keys":[{"time":0,"color":{"r":250,"g":200,"b":120,"a":230},"intensity":2.5},{"time":1,"color":{"r":40,"g":90,"b":210,"a":180}}],
         "alpha_keys":[{"time":0,"alpha":0.9},{"time":1,"alpha":0.25}]}
        """;

    private const string Renderer = """
        {"render_mode":"Billboard","texture_asset_id":"2af8c1e7-8d4e-4a87-b146-8b84d888fff2",
         "flipbook":{"columns":4,"rows":3,"frame_count":10,"random_start_frame":true,"frames_per_second":12,"frame_over_lifetime":CURVE},
         "blend_mode":"Additive","sort_mode":"Distance","depth_test":false,"depth_write":true,"render_queue":3100,"layer":3,
         "always_visible":true,"camera_offset":0.4,"billboard_pivot":{"x":0.15,"y":-0.35}}
        """;

    private const string Base = """
        {"name":"Reference","enabled":true,"duration":1.2,"looping":true,"start_delay":0.07,"max_particles":64,
         "emission":{"rate_over_time":23.5,"bursts":[{"time":0.1,"count_min":2,"count_max":5},{"time":0.6,"count_min":3,"count_max":3}]},
         "shape":{"shape_type":"Cone","size":{"x":0.8,"y":1.4,"z":0.6},"radius":0.7,"angle_degrees":33,"emit_from_shell":true,
                  "arc_degrees":250,"rotation_degrees":{"x":10,"y":25,"z":40},"direction_from_angle":true},
         "initial":{"lifetime":{"min":0.35,"max":0.9},"speed":{"min":0.8,"max":2.6},"rotation":{"min":15,"max":200},
                    "angular_velocity":{"min":-140,"max":75},"size":{"min":{"x":0.1,"y":0.2},"max":{"x":0.3,"y":0.6}},"uniform_size":true,
                    "start_color":GRADIENT,"velocity_add":{"min":{"x":-0.4,"y":0.2,"z":-0.1},"max":{"x":0.5,"y":0.9,"z":0.3}},
                    "velocity_add_grid":{"x":{"origin":-0.5,"step":0.25,"count":5},"y":{"origin":0.1,"step":0.1,"count":3}}},
         "flip":{"x_probability":0.4,"y_probability":0.25},
         "simulation":{"simulation_space":"World","gravity":{"x":0.3,"y":-4.5,"z":-0.2},"gravity_scale":0.8,"drag":0.6,
                       "damping":{"x":0.9,"y":0.4,"z":1.3},"size_over_lifetime":CURVE,"alpha_over_lifetime":CURVE,
                       "velocity_over_lifetime":CURVE,"color_over_lifetime":GRADIENT},
         "renderer":RENDERER}
        """;

    private const string Forces = """
        [{"type":"attraction","center":{"x":0.2,"y":0.5,"z":-0.1},"axis":{"x":0.1,"y":1,"z":0.2},"from":"axis","strength":{"min":0.6,"max":1.8},"over_lifetime":CURVE},
         {"type":"vortex","center":{"x":-0.3,"y":0.1,"z":0.2},"axis":{"x":0.2,"y":1,"z":0},"strength":{"min":1,"max":3},"over_lifetime":CURVE},
         {"type":"directional","axis":{"x":1,"y":0.3,"z":-0.4},"space":"world","strength":{"min":0.5,"max":2},"over_lifetime":CURVE},
         {"type":"orbit","center":{"x":0.1,"y":0,"z":0.3},"axis":{"x":0,"y":1,"z":0.1},"strength":{"min":40,"max":120},"over_lifetime":CURVE},
         {"type":"radial","center":{"x":0,"y":0.4,"z":0},"axis":{"x":0.3,"y":1,"z":0},"from":"axis","strength":{"min":-0.9,"max":0.7},"over_lifetime":CURVE}]
        """;

    private const string Ground = """
        {"ground_height":-0.25,"restitution":0.6,"tangential_retention":0.75,"rest_speed":0.35,"contact_limit":2,
         "jitter":{"x":{"origin":-0.2,"step":0.1,"count":5},"y":{"origin":0,"step":0.15,"count":4},"z":{"origin":-0.1,"step":0.1,"count":3}}}
        """;

    private const string Trail = """
        {"lifetime_seconds":0.45,"width":0.2,"min_vertex_distance":0.04,"jitter":0.03,"jitter_interval_seconds":0.1,"max_points":12,
         "width_over_trail":CURVE,"color_over_trail":GRADIENT,"texture_asset_id":"6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7a0b",
         "texture_mode":"repeat_per_segment","alignment":"axis","width_axis":{"x":0.2,"y":1,"z":0.4},"inherit_particle_color":false,
         "die_with_particle":false,"draw_particle":true,"smoothing":{"max_segment_length":0.01,"max_subdivisions":4}}
        """;

    internal readonly record struct Profile(string Name, int MinVersion, JObject[] Emitters);

    internal readonly record struct Document(string Variant, string Json);

    public static IReadOnlyList<Profile> Profiles { get; } = CreateProfiles();

    private static Profile[] CreateProfiles()
    {
        JObject billboard = Parse(Base);

        JObject rows = Parse(Base);
        JObject rowFlipbook = (JObject)rows["renderer"]["flipbook"];
        rowFlipbook["frame_count"] = 4;
        rowFlipbook["frames_per_second"] = 0;
        rowFlipbook["animation"] = "single_row";
        rowFlipbook["row_mode"] = "random";

        JObject fixedRow = (JObject)rows.DeepClone();
        fixedRow["renderer"]["flipbook"]["row_mode"] = "fixed";
        fixedRow["renderer"]["flipbook"]["row"] = 2;
        fixedRow["simulation"]["simulation_space"] = "Local";

        JObject stretched = Parse(Base);
        JObject stretchedRenderer = (JObject)stretched["renderer"];
        stretchedRenderer["render_mode"] = "StretchedBillboard";
        stretchedRenderer["blend_mode"] = "Subtractive";
        stretchedRenderer["length_scale"] = 1.7;
        stretchedRenderer["speed_scale"] = 0.35;
        stretchedRenderer["stretch_front_color"] = JObject.Parse("""{"r":250,"g":128,"b":64,"a":200}""");
        stretchedRenderer["stretch_back_color"] = JObject.Parse("""{"r":20,"g":60,"b":230,"a":90}""");
        stretched["simulation"]["forces"] = Forces_();

        JObject mesh = Parse(Base);
        mesh.Remove("flip");
        JObject meshRenderer = (JObject)mesh["renderer"];
        foreach (string key in new[] { "texture_asset_id", "flipbook", "billboard_pivot" })
        {
            meshRenderer.Remove(key);
        }

        meshRenderer["render_mode"] = "Mesh";
        meshRenderer["model_asset_id"] = ParticleStackReference.ModelId.ToString();
        meshRenderer["blend_mode"] = "Alpha";
        meshRenderer["depth_test"] = true;
        meshRenderer["depth_write"] = false;
        meshRenderer["mesh_alignment"] = "velocity";
        mesh["initial"]["mesh_yaw_degrees"] = JObject.Parse("""{"origin":15,"step":45,"count":6}""");
        mesh["initial"]["mesh_rotation_degrees"] = JObject.Parse("""{"min":{"x":-30,"y":0,"z":10},"max":{"x":45,"y":90,"z":60}}""");
        mesh["initial"]["mesh_angular_velocity"] = JObject.Parse("""{"min":{"x":-90,"y":20,"z":-40},"max":{"x":120,"y":200,"z":40}}""");
        mesh["simulation"]["mesh_angular_damping"] = 0.8;
        mesh["simulation"]["mesh_angular_velocity_over_lifetime"] = JObject.Parse(Curve);
        mesh["collision"] = Parse(Ground);
        mesh["collision"]["angular_retention"] = 0.5;

        // The yaw of a mesh is drawn before the strengths of the forces, its rotation after them.
        JObject meshForces = (JObject)mesh.DeepClone();
        meshForces["simulation"]["forces"] = Forces_();

        JObject ground = Parse(Base);
        ground["collision"] = Parse(Ground);
        ground["emission"]["rate_over_time"] = 60;
        ground["shape"]["shape_type"] = "Circle";
        ground["initial"]["velocity_add_grid"]["z"] = JObject.Parse("""{"origin":-0.2,"step":0.2,"count":4}""");
        ground["initial"]["lifetime"] = JObject.Parse("""{"min":0.15,"max":1.1}""");

        JObject forces = Parse(Base);
        forces["simulation"]["forces"] = Forces_();
        forces["shape"]["shape_type"] = "Box";

        JObject localForces = (JObject)forces.DeepClone();
        localForces["simulation"]["simulation_space"] = "Local";

        JObject groundForces = (JObject)forces.DeepClone();
        groundForces["collision"] = Parse(Ground);

        JObject trail = Parse(Base);
        trail["trail"] = Parse(Trail);
        trail["shape"]["shape_type"] = "Sphere";
        trail["simulation"]["forces"] = Forces_();

        JObject source = Parse(Base);
        source["emitter_id"] = "11111111-1111-1111-1111-111111111111";
        source["collision"] = Parse(Ground);
        source["max_particles"] = 24;
        source["subemitters"] = JArray.Parse("""
            [{"event":"Birth","target_emitter_id":"22222222-2222-2222-2222-222222222222","count":1},
             {"event":"Contact","target_emitter_id":"22222222-2222-2222-2222-222222222222","count":2},
             {"event":"Death","target_emitter_id":"22222222-2222-2222-2222-222222222222","count":3}]
            """);
        JObject child = Parse(Base);
        child["emitter_id"] = "22222222-2222-2222-2222-222222222222";
        child["max_particles"] = 48;
        child["trail"] = Parse(Trail);

        return
        [
            new Profile("billboard", 1, [billboard]),
            new Profile("flipbook_random_row", 6, [rows]),
            new Profile("flipbook_fixed_row_local", 6, [fixedRow]),
            new Profile("stretched", 8, [stretched]),
            new Profile("mesh", 3, [mesh]),
            new Profile("mesh_forces", 8, [meshForces]),
            new Profile("ground", 3, [ground]),
            new Profile("forces", 8, [forces]),
            new Profile("forces_local", 8, [localForces]),
            new Profile("forces_ground", 8, [groundForces]),
            new Profile("trail", 8, [trail]),
            new Profile("sub_emitters", 3, [source, child]),
        ];
    }

    private static JArray Forces_() => JArray.Parse(Forces.Replace("CURVE", Curve));

    private static JObject Parse(string text)
        => JObject.Parse(text.Replace("RENDERER", Renderer).Replace("GRADIENT", Gradient).Replace("CURVE", Curve));

    /// <summary>The first version that accepts a property; the others are read by every version.</summary>
    private static int MinVersionOf(JProperty property)
        => property.Name switch
        {
            "collision" or "emitter_id" or "subemitters" or "mesh_yaw_degrees" or "velocity_add_grid" => 3,
            "rest_speed" => 4,
            "billboard_pivot" => 5,
            "animation" or "row_mode" or "row" => 6,
            "intensity" => 7,
            "forces" or "mesh_rotation_degrees" or "mesh_angular_velocity" or "mesh_angular_damping"
                or "mesh_angular_velocity_over_lifetime" or "angular_retention" or "mesh_alignment" or "length_scale" or "speed_scale"
                or "stretch_front_color" or "stretch_back_color" or "trail" => 8,
            _ => 1,
        };

    /// <summary>The documents of a profile at a version, or at no version at all (read as 2).</summary>
    public static IEnumerable<Document> Create(Profile profile, int? version)
    {
        int read = version ?? 2;
        if (read < profile.MinVersion)
        {
            yield break;
        }

        var asset = new JObject { ["id"] = "6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7a0c", ["name"] = "Reference", ["seed"] = 20270101, ["emitters"] = new JArray(profile.Emitters.Select(e => e.DeepClone())) };
        if (version is { } written)
        {
            asset["version"] = written;
            asset["schema_version"] = written;
        }

        foreach (JProperty property in asset.Descendants().OfType<JProperty>().ToArray())
        {
            if (read < MinVersionOf(property))
            {
                property.Remove();
            }
        }

        // The directional force has a version of its own.
        foreach (JObject force in asset.Descendants().OfType<JObject>().Where(o => (string)(o["type"] as JValue) == "directional").ToArray())
        {
            if (read < 10)
            {
                force.Remove();
            }
        }

        yield return new Document("full", asset.ToString());

        JProperty[] properties = asset.Descendants().OfType<JProperty>().Where(p => p.Path.StartsWith("emitters[", StringComparison.Ordinal)).ToArray();
        for (int index = 0; index < properties.Length; index++)
        {
            var copy = (JObject)asset.DeepClone();
            JProperty property = Find(copy, properties[index].Path);
            property.Remove();
            yield return new Document("without " + properties[index].Path, copy.ToString());

            if (properties[index].Value.Type == JTokenType.Boolean)
            {
                copy = (JObject)asset.DeepClone();
                Find(copy, properties[index].Path).Value = !properties[index].Value.Value<bool>();
                yield return new Document("flipped " + properties[index].Path, copy.ToString());
            }

            foreach (string value in ListOf(properties[index]))
            {
                copy = (JObject)asset.DeepClone();
                Find(copy, properties[index].Path).Value = value;
                yield return new Document($"{properties[index].Path}={value}", copy.ToString());
            }
        }

        var bare = (JObject)asset.DeepClone();
        bare["emitters"] = new JArray(new JObject());
        yield return new Document("empty emitter", bare.ToString());
    }

    private static JProperty Find(JObject root, string path)
        => root.Descendants().OfType<JProperty>().Single(p => p.Path == path);

    private static string[] ListOf(JProperty property)
        => property.Name switch
        {
            "shape_type" => ["Point", "Circle", "Box", "Sphere", "Cone"],
            "simulation_space" => ["Local", "World"],
            "render_mode" => ["Billboard", "Sprite", "Mesh", "StretchedBillboard"],
            "blend_mode" => ["Alpha", "Additive", "Multiply", "Subtractive"],
            "sort_mode" => ["None", "Distance", "Layer"],
            "texture_mode" => ["stretch", "repeat_per_segment"],
            "alignment" => ["camera", "axis"],
            "mesh_alignment" => ["emitter", "velocity", "camera_plane"],
            "type" => ["attraction", "vortex", "orbit", "radial", "directional"],
            "from" => ["point", "axis"],
            "space" => ["local", "world"],
            "animation" => ["whole_sheet", "single_row"],
            "row_mode" => ["fixed", "random"],
            "event" => ["Birth", "Contact", "Death"],
            _ => [],
        };
}
