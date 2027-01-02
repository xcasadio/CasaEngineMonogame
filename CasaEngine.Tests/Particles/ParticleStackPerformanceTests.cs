using System.Diagnostics;
using System.Globalization;
using System.Text;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>A measurement, run only when <c>CASA_PARTICLE_MEASURE</c> names the file that receives the figures.</summary>
public sealed class ParticleMeasureFactAttribute : FactAttribute
{
    public const string Variable = "CASA_PARTICLE_MEASURE";

    public ParticleMeasureFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"A measurement: set {Variable} and run it in Release.";
        }
    }
}

/// <summary>
/// The time of one simulation step of six effects, as the median of several series, to compare the emitter model before and after
/// a change (ADR-0656). The effects are documents of the fixed setting groups, which every later version still reads.
/// </summary>
public sealed class ParticleStackPerformanceTests
{
    private const int Series = 15;
    private const int WarmUpSteps = 400;

    private const string Curves = """
        ,"size_over_lifetime":{"keys":[{"time":0,"value":0.4},{"time":0.5,"value":1.3},{"time":1,"value":0.2}]},
        "alpha_over_lifetime":{"keys":[{"time":0,"value":1},{"time":0.7,"value":0.8},{"time":1,"value":0}]},
        "velocity_over_lifetime":{"keys":[{"time":0,"value":1},{"time":1,"value":0.3}]},
        "color_over_lifetime":{"color_keys":[{"time":0,"color":{"r":255,"g":200,"b":100,"a":255}},{"time":1,"color":{"r":60,"g":80,"b":220,"a":255}}]}
        """;

    private const string Forces = """
        ,"forces":[{"type":"attraction","center":{"x":0,"y":1,"z":0},"strength":{"min":1,"max":2}},
                   {"type":"vortex","strength":{"min":1,"max":2}},
                   {"type":"orbit","strength":{"min":40,"max":90}},
                   {"type":"radial","strength":{"min":0.2,"max":0.6}}]
        """;

    private static readonly (string Name, int Particles, string Simulation, string Extra)[] Effects =
    [
        ("simple", 1000, "", ""),
        ("curves", 1000, Curves, ""),
        ("four forces", 1000, Forces, ""),
        ("ground", 1000, "", ""","collision":{"ground_height":0,"restitution":0.6,"rest_speed":0.2}"""),
        ("ribbons", 500, "", ""","trail":{"lifetime_seconds":0.4,"width":0.1,"min_vertex_distance":0.02,"max_points":16}"""),
        ("10000 particles", 10000, "", ""),
    ];

    [ParticleMeasureFact]
    public void MeasureOneStepOfSixEffects()
    {
        var report = new StringBuilder();
        foreach ((string name, int particles, string simulation, string extra) in Effects)
        {
            ParticleRuntimeInstance instance = Create(particles, simulation, extra);
            instance.Play();
            for (int step = 0; step < WarmUpSteps; step++)
            {
                instance.Update(1f / 60f);
            }

            int steps = particles >= 10000 ? 60 : 300;
            var times = new double[Series];
            for (int series = 0; series < Series; series++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int step = 0; step < steps; step++)
                {
                    instance.Update(1f / 60f);
                }

                times[series] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / steps;
            }

            Array.Sort(times);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int step = 0; step < 300; step++)
            {
                instance.Update(1f / 60f);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            report.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"{name}: {instance.AliveCount} alive, {times[Series / 2]:F2} us/step (min {times[0]:F2}, max {times[^1]:F2}), {allocated} bytes in 300 steps"));
        }

        File.AppendAllText(Environment.GetEnvironmentVariable(ParticleMeasureFactAttribute.Variable)!, report.ToString());
    }

    private static ParticleRuntimeInstance Create(int particles, string simulation, string extra)
    {
        int rate = particles * 2 / 3;
        string json = $$$"""
            {"id":"6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7a0d","name":"Measure","version":10,"seed":5,"emitters":[
              {"duration":2,"looping":true,"max_particles":{{{particles}}},
               "emission":{"rate_over_time":{{{rate}}}},
               "shape":{"shape_type":"Sphere","radius":1},
               "initial":{"lifetime":{"min":1,"max":2},"speed":{"min":1,"max":3}},
               "simulation":{"simulation_space":"World","gravity_scale":1,"drag":0.2{{{simulation}}}}
               {{{extra}}}}]}
            """;
        var asset = new ParticleEffectAsset();
        asset.Load(JObject.Parse(json));
        return new ParticleRuntimeInstance(asset, 5u);
    }
}
