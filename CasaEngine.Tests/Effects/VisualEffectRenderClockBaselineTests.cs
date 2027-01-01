using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// ADR-0378: the effects that resolve no render clock are drawn as before, bit for bit. The references were taken by running
/// these scenarios on the engine before the change, then frozen here: every float is compared by its bits.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectRenderClockBaselineTests(ITestOutputHelper output)
{
    internal const int Rate = 15;
    internal const float StepSeconds = 1f / Rate;

    [Fact]
    public void WithoutAClock_MeshAndParticleElements_KeepTheirPlacementVisibilityAndDrawValues()
    {
        var fixture = new BaselineFixture();
        SkinnedMeshComponent body = fixture.AddBody("Body", new Vector3(1f, 2f, 3f));
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        int id = director.PlayEffect(fixture.Scenario());
        Assert.True(id > 0, director.LastEffectFailure);
        Entity[] elements = fixture.Elements();
        var lines = new List<string>();
        Record(lines, 0, elements, clock: null);
        for (int step = 1; step <= 11; step++)
        {
            MoveBody(body, step);
            director.Step();
            Record(lines, step, elements, clock: null);
        }

        Emit(lines);
        Assert.Equal(WithoutClockReference, lines);
    }

    [Fact]
    public void AWorldDirector_OnABodyAttachedToAClock_KeepsItsPlacementVisibilityAndDrawValues()
    {
        var fixture = new BaselineFixture();
        SkinnedMeshComponent body = fixture.AddBody("Body", new Vector3(1f, 2f, 3f));
        RenderInterpolationClock clock = fixture.World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
        clock.AdvancesWithWorld = false;
        body.AttachRenderInterpolation(clock);
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector();
        int id = director.PlayEffect(fixture.Scenario());
        Assert.True(id > 0, director.LastEffectFailure);
        Entity[] elements = fixture.Elements();
        clock.Commit();
        var lines = new List<string>();
        Record(lines, 0, elements, clock);
        for (int step = 1; step <= 11; step++)
        {
            clock.Advance(StepSeconds / 2d);
            MoveBody(body, step);
            director.AdvanceEffects(StepSeconds);
            clock.Commit();
            clock.Advance(StepSeconds / 2d);
            Record(lines, step, elements, clock);
        }

        Emit(lines);
        Assert.Equal(WorldDirectorReference, lines);
    }

    internal static void MoveBody(SkinnedMeshComponent body, int step)
    {
        body.LocalPosition = new Vector3(1f + 0.5f * step, 2f, 3f - 0.25f * step);
        body.Update(StepSeconds);
    }

    private void Emit(List<string> lines)
    {
        for (int index = 0; index < lines.Count; index++)
        {
            output.WriteLine(lines[index]);
        }
    }

    // Outside any scope: the logic state; inside the scope of the clock (when there is one): the drawn root matrix.
    private static void Record(List<string> lines, int step, Entity[] elements, RenderInterpolationClock clock)
    {
        for (int index = 0; index < elements.Length; index++)
        {
            Entity element = elements[index];
            SceneComponent root = element.RootComponent!;
            var line = new StringBuilder();
            line.Append(CultureInfo.InvariantCulture, $"s{step} e{index} en={B(element.IsEnabled)} vis={B(element.IsVisible)} rm={B(element.ToBeRemoved)}");
            line.Append(" p=").Append(Bits(root.LocalPosition)).Append(" q=").Append(Bits(root.LocalOrientation)).Append(" sc=").Append(Bits(root.LocalScale));
            if (root is StaticModelComponent { EffectDraw: { } draw })
            {
                line.Append(" op=").Append(Bits(draw.Opacity)).Append(" col=").Append(Bits(draw.ColorMultiplier))
                    .Append(" tc=").Append(Bits(draw.BaseTintColor)).Append(" ta=").Append(Bits(draw.BaseTintAmount))
                    .Append(CultureInfo.InvariantCulture, $" bl={(int)draw.BlendMode}");
            }

            if (root is ParticleSystemComponent particles)
            {
                line.Append(CultureInfo.InvariantCulture, $" emit={particles.LastEmittedCount} alive={particles.RuntimeInstance!.Emitters[0].AliveCount}");
            }

            if (clock != null)
            {
                clock.OpenRenderScope();
                try
                {
                    line.Append(" drawn=").Append(Bits(root.WorldMatrixWithScale.Translation));
                }
                finally
                {
                    clock.CloseRenderScope();
                }
            }

            lines.Add(line.ToString());
        }
    }

    private static string B(bool value) => value ? "1" : "0";

    internal static string Bits(float value) => BitConverter.SingleToInt32Bits(value).ToString("X8", CultureInfo.InvariantCulture);

    internal static string Bits(Vector3 value) => $"{Bits(value.X)},{Bits(value.Y)},{Bits(value.Z)}";

    internal static string Bits(Quaternion value) => $"{Bits(value.X)},{Bits(value.Y)},{Bits(value.Z)},{Bits(value.W)}";

    // Taken on the engine before ADR-0378 (commit d5288dd3c).
    private static readonly string[] WithoutClockReference =
    [
        "s0 e0 en=1 vis=1 rm=0 p=3FA00000,40200000,40100000 q=00000000,00000000,00000000,3F800000 sc=3F000000,3F000000,3F000000 op=3DCCCCCD col=3F800000,3F000000,3E800000 tc=00000000,3F800000,00000000 ta=00000000 bl=0",
        "s0 e1 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s0 e2 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0",
        "s1 e0 en=1 vis=1 rm=0 p=40011111,40200000,40000000 q=00000000,00000000,00000000,3F800000 sc=3F2AAAAB,3F2AAAAB,3F2AAAAB op=3E4CCCCD col=3F5DDDDE,3EF77778,3EAEEEEF tc=00000000,3F800000,00000000 ta=3DCCCCCD bl=0",
        "s1 e1 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s1 e2 en=1 vis=1 rm=0 p=3FC00000,40000000,40300000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=2",
        "s2 e0 en=1 vis=1 rm=0 p=40322222,40200000,3FE00000 q=00000000,00000000,00000000,3F800000 sc=3F555556,3F555556,3F555556 op=3E99999A col=3F3BBBBC,3EEEEEEF,3EDDDDDE tc=00000000,3F800000,00000000 ta=3E4CCCCD bl=0",
        "s2 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s2 e2 en=1 vis=1 rm=0 p=40000000,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=4",
        "s3 e0 en=1 vis=0 rm=0 p=40633334,40200000,3FC00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3ECCCCCD col=3F19999A,3EE66666,3F066666 tc=00000000,3F800000,00000000 ta=3E99999A bl=0",
        "s3 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s3 e2 en=1 vis=1 rm=0 p=40200000,40000000,40100000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=6",
        "s4 e0 en=1 vis=0 rm=0 p=408A2222,40200000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F955556,3F955556,3F955556 op=3F000000 col=3EEEEEEE,3EDDDDDE,3F1DDDDE tc=00000000,3F800000,00000000 ta=3ECCCCCD bl=1",
        "s4 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s4 e2 en=1 vis=0 rm=0 p=40400000,40000000,40000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=8",
        "s5 e0 en=1 vis=1 rm=0 p=40A2AAAB,40200000,3F800000 q=00000000,00000000,00000000,3F800000 sc=3FAAAAAB,3FAAAAAB,3FAAAAAB op=3F19999A col=3EAAAAAA,3ED55556,3F355556 tc=00000000,3F800000,00000000 ta=3F000000 bl=1",
        "s5 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s5 e2 en=1 vis=0 rm=0 p=40600000,40000000,3FE00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=10",
        "s6 e0 en=1 vis=1 rm=0 p=40BB3333,40200000,3F400000 q=00000000,00000000,00000000,3F800000 sc=3FC00000,3FC00000,3FC00000 op=3F333334 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F19999A bl=1",
        "s6 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s6 e2 en=1 vis=1 rm=0 p=40800000,40000000,3FC00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=12",
        "s7 e0 en=1 vis=1 rm=0 p=40D3BBBC,40200000,3F000000 q=00000000,00000000,00000000,3F800000 sc=3FD55556,3FD55556,3FD55556 op=3F4CCCCD col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F333333 bl=1",
        "s7 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s7 e2 en=1 vis=1 rm=0 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=12",
        "s8 e0 en=1 vis=1 rm=0 p=40EC4444,40200000,3E800000 q=00000000,00000000,00000000,3F800000 sc=3FEAAAAB,3FEAAAAB,3FEAAAAB op=3F666667 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F4CCCCD bl=1",
        "s8 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s8 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0",
        "s9 e0 en=1 vis=1 rm=0 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1",
        "s9 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s9 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0",
        "s10 e0 en=0 vis=0 rm=1 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1",
        "s10 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s10 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0",
        "s11 e0 en=0 vis=0 rm=1 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1",
        "s11 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0",
        "s11 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0",
    ];

    // Taken on the engine before ADR-0378 (commit d5288dd3c).
    private static readonly string[] WorldDirectorReference =
    [
        "s0 e0 en=1 vis=1 rm=0 p=3FA00000,40200000,40100000 q=00000000,00000000,00000000,3F800000 sc=3F000000,3F000000,3F000000 op=3DCCCCCD col=3F800000,3F000000,3E800000 tc=00000000,3F800000,00000000 ta=00000000 bl=0 drawn=3FA00000,40200000,40100000",
        "s0 e1 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=00000000,00000000,00000000",
        "s0 e2 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0 drawn=00000000,00000000,00000000",
        "s1 e0 en=1 vis=1 rm=0 p=40011111,40200000,40000000 q=00000000,00000000,00000000,3F800000 sc=3F2AAAAB,3F2AAAAB,3F2AAAAB op=3E4CCCCD col=3F5DDDDE,3EF77778,3EAEEEEF tc=00000000,3F800000,00000000 ta=3DCCCCCD bl=0 drawn=40011111,40200000,40000000",
        "s1 e1 en=0 vis=0 rm=0 p=00000000,00000000,00000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=00000000,00000000,00000000",
        "s1 e2 en=1 vis=1 rm=0 p=3FC00000,40000000,40300000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=2 drawn=3FC00000,40000000,40300000",
        "s2 e0 en=1 vis=1 rm=0 p=40322222,40200000,3FE00000 q=00000000,00000000,00000000,3F800000 sc=3F555556,3F555556,3F555556 op=3E99999A col=3F3BBBBC,3EEEEEEF,3EDDDDDE tc=00000000,3F800000,00000000 ta=3E4CCCCD bl=0 drawn=40322222,40200000,3FE00000",
        "s2 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s2 e2 en=1 vis=1 rm=0 p=40000000,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=4 drawn=40000000,40000000,40200000",
        "s3 e0 en=1 vis=0 rm=0 p=40633334,40200000,3FC00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3ECCCCCD col=3F19999A,3EE66666,3F066666 tc=00000000,3F800000,00000000 ta=3E99999A bl=0 drawn=40633334,40200000,3FC00000",
        "s3 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s3 e2 en=1 vis=1 rm=0 p=40200000,40000000,40100000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=6 drawn=40200000,40000000,40100000",
        "s4 e0 en=1 vis=0 rm=0 p=408A2222,40200000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F955556,3F955556,3F955556 op=3F000000 col=3EEEEEEE,3EDDDDDE,3F1DDDDE tc=00000000,3F800000,00000000 ta=3ECCCCCD bl=1 drawn=408A2222,40200000,3FA00000",
        "s4 e1 en=1 vis=1 rm=0 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s4 e2 en=1 vis=0 rm=0 p=40400000,40000000,40000000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=8 drawn=40400000,40000000,40000000",
        "s5 e0 en=1 vis=1 rm=0 p=40A2AAAB,40200000,3F800000 q=00000000,00000000,00000000,3F800000 sc=3FAAAAAB,3FAAAAAB,3FAAAAAB op=3F19999A col=3EAAAAAA,3ED55555,3F355556 tc=00000000,3F800000,00000000 ta=3F000000 bl=1 drawn=40A2AAAB,40200000,3F800000",
        "s5 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s5 e2 en=1 vis=0 rm=0 p=40600000,40000000,3FE00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=1 alive=9 drawn=40600000,40000000,3FE00000",
        "s6 e0 en=1 vis=1 rm=0 p=40BB3333,40200000,3F400000 q=00000000,00000000,00000000,3F800000 sc=3FC00000,3FC00000,3FC00000 op=3F333334 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F19999A bl=1 drawn=40BB3333,40200000,3F400000",
        "s6 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s6 e2 en=1 vis=1 rm=0 p=40800000,40000000,3FC00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=11 drawn=40800000,40000000,3FC00000",
        "s7 e0 en=1 vis=1 rm=0 p=40D3BBBC,40200000,3F000000 q=00000000,00000000,00000000,3F800000 sc=3FD55556,3FD55556,3FD55556 op=3F4CCCCD col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F333333 bl=1 drawn=40D3BBBC,40200000,3F000000",
        "s7 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s7 e2 en=1 vis=1 rm=0 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=2 alive=11 drawn=40900000,40000000,3FA00000",
        "s8 e0 en=1 vis=1 rm=0 p=40EC4444,40200000,3E800000 q=00000000,00000000,00000000,3F800000 sc=3FEAAAAC,3FEAAAAC,3FEAAAAC op=3F666667 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F4CCCCD bl=1 drawn=40EC4444,40200000,3E800000",
        "s8 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s8 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0 drawn=40900000,40000000,3FA00000",
        "s9 e0 en=1 vis=1 rm=0 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1 drawn=41026666,40200000,00000000",
        "s9 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s9 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0 drawn=40900000,40000000,3FA00000",
        "s10 e0 en=0 vis=0 rm=1 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1 drawn=41026666,40200000,00000000",
        "s10 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s10 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0 drawn=40900000,40000000,3FA00000",
        "s11 e0 en=0 vis=0 rm=1 p=41026666,40200000,00000000 q=00000000,00000000,00000000,3F800000 sc=40000000,40000000,40000000 op=3F800000 col=3E4CCCCD,3ECCCCCD,3F4CCCCD tc=00000000,3F800000,00000000 ta=3F666666 bl=1 drawn=41026666,40200000,00000000",
        "s11 e1 en=0 vis=0 rm=1 p=40222222,40000000,40200000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 op=3F800000 col=3F800000,3F800000,3F800000 tc=3F800000,3F800000,3F800000 ta=00000000 bl=0 drawn=40222222,40000000,40200000",
        "s11 e2 en=0 vis=0 rm=1 p=40900000,40000000,3FA00000 q=00000000,00000000,00000000,3F800000 sc=3F800000,3F800000,3F800000 emit=0 alive=0 drawn=40900000,40000000,3FA00000",
    ];

    /// <summary>A world whose game serves the assets of the scenario by id.</summary>
    internal sealed class BaselineFixture
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly Dictionary<Type, Dictionary<string, object>> _assets = new();

        public BaselineFixture()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            Manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id)),
            };
            typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, Manager);
            Game = game;
            World = new World();
            typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World, game);
            ModelId = Add(new StaticModel(), "model");
        }

        public CasaEngineGame Game { get; }

        public World World { get; }

        public AssetContentManager Manager { get; }

        public Guid ModelId { get; }

        public Guid Add<T>(T asset, string name)
            where T : class
        {
            Guid id = Guid.NewGuid();
            string fileName = $"{name}-{id:N}.asset";
            _infos[id] = new AssetInfo(id) { Name = name, FileName = fileName };
            if (!_assets.TryGetValue(typeof(T), out Dictionary<string, object> map))
            {
                map = new Dictionary<string, object>();
                _assets[typeof(T)] = map;
                Manager.RegisterAssetLoader(typeof(T), new MapLoader(map));
            }

            map[fileName] = asset;
            return id;
        }

        public SkinnedMeshComponent AddBody(string name, Vector3 position)
        {
            SkinnedMeshComponent body = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, name, position);
            Assert.True(body.PlayAnimation("Reach", false));
            return body;
        }

        /// <summary>The entities of the elements of the effects, in the order they entered the world.</summary>
        public Entity[] Elements()
            => World.Entities.Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToArray();

        /// <summary>
        /// Two mesh elements on the hand of the body, one following it with every track, one fixed at its start for three steps,
        /// and a particle element on the root of the body, hidden for two steps by its visible track.
        /// </summary>
        public VisualEffectAsset Scenario()
        {
            var effect = new VisualEffectAsset { Name = "baseline", DurationSeconds = 10.0 / Rate };

            var followed = new VisualEffectMeshElement
            {
                Name = "Followed",
                ModelAssetId = ModelId,
                Anchor = new EffectAnchorData { Target = "Body", Bone = "Hand", Offset = new Vector3(0.25f, 0.5f, -0.75f) },
            };
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Linear, (0.0, 0.1f), (9.0 / Rate, 1f))));
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, Number(EffectTrackInterpolation.Linear, (0.0, 0.5f), (9.0 / Rate, 2f))));
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, Vector(EffectTrackKind.Color, (0.0, new Vector4(1f, 0.5f, 0.25f, 1f)), (6.0 / Rate, new Vector4(0.2f, 0.4f, 0.8f, 1f)))));
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, Vector(EffectTrackKind.Color, (0.0, new Vector4(0f, 1f, 0f, 1f)))));
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (9.0 / Rate, 0.9f))));
            var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
            blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Alpha);
            blend.AddEnumKey(4.0 / Rate, (int)RiggedMaterialBlendMode.Additive);
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
            followed.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, Boolean((0.0, true), (3.0 / Rate, false), (5.0 / Rate, true))));
            effect.Elements.Add(followed);

            effect.Elements.Add(new VisualEffectMeshElement
            {
                Name = "Fixed",
                ModelAssetId = ModelId,
                StartSeconds = 2.0 / Rate,
                EndSeconds = 5.0 / Rate,
                Anchor = new EffectAnchorData { Target = "Body", Bone = "Hand", Follow = false },
            });

            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(Emitter());
            var particles = new VisualEffectParticlesElement
            {
                Name = "Puffs",
                ParticleAssetId = Add(asset, "puffs"),
                StartSeconds = 1.0 / Rate,
                EndSeconds = 8.0 / Rate,
                Anchor = new EffectAnchorData { Target = "Body" },
            };
            particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, Boolean((0.0, true), (4.0 / Rate, false), (6.0 / Rate, true))));
            effect.Elements.Add(particles);
            return effect;
        }

        internal static ParticleEmitterDefinition Emitter()
        {
            var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 10f, MaxParticles = 64 };
            emitter.GetOrAddModule<RateModule>().Rate = 30f;
            emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
            emitter.GetOrAddModule<ShapeModule>().Radius = 0.5f;
            emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.3f, 0.6f);
            emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.5f, 1.5f);
            emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
            emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Microsoft.Xna.Framework.Color.White);
            emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0f, -1f, 0f);
            return emitter;
        }

        internal static EffectTrack Number(EffectTrackInterpolation interpolation, params (double Time, float Value)[] keys)
        {
            var track = new EffectTrack(EffectTrackKind.Number, interpolation);
            foreach ((double time, float value) in keys)
            {
                track.AddNumberKey(time, value);
            }

            return track;
        }

        internal static EffectTrack Vector(EffectTrackKind kind, params (double Time, Vector4 Value)[] keys)
        {
            var track = new EffectTrack(kind, EffectTrackInterpolation.Linear);
            foreach ((double time, Vector4 value) in keys)
            {
                track.AddKey(time, value);
            }

            return track;
        }

        internal static EffectTrack Boolean(params (double Time, bool Value)[] keys)
        {
            var track = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
            foreach ((double time, bool value) in keys)
            {
                track.AddBooleanKey(time, value);
            }

            return track;
        }
    }

    private sealed class MapLoader : IAssetLoader
    {
        private readonly Dictionary<string, object> _map;

        public MapLoader(Dictionary<string, object> map) => _map = map;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }
}
