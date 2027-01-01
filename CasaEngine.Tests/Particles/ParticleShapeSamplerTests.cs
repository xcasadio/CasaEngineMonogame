using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleShapeSamplerTests
{
    [Fact]
    public void Point_ReturnsOriginAndUpDirection()
    {
        var random = new ParticleRandom(1u);
        ParticleShapeSampler.Sample(new ShapeModule
        {
            ShapeType = ParticleShapeType.Point,
        }, ref random, out Vector3 position, out Vector3 direction);

        Assert.Equal(Vector3.Zero, position);
        Assert.Equal(Vector3.UnitY, direction);
    }

    [Fact]
    public void CircleVolume_StaysInsideRadiusWithNormalizedDirection()
    {
        var random = new ParticleRandom(2u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Circle,
            Radius = 3.0f,
        };

        for (int index = 0; index < 64; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.InRange(position.Length(), 0.0f, shape.Radius + 0.0001f);
            Assert.Equal(0.0f, position.Z);
            AssertNormalized(direction);
        }
    }

    [Fact]
    public void CircleShell_StaysOnRadius()
    {
        var random = new ParticleRandom(3u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Circle,
            Radius = 2.0f,
            EmitFromShell = true,
        };

        ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

        Assert.Equal(shape.Radius, position.Length(), 4);
        AssertNormalized(direction);
    }

    [Fact]
    public void BoxVolume_StaysInsideHalfExtents()
    {
        var random = new ParticleRandom(4u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Box,
            Size = new Vector3(2.0f, 4.0f, 6.0f),
        };

        for (int index = 0; index < 64; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.InRange(position.X, -1.0f, 1.0f);
            Assert.InRange(position.Y, -2.0f, 2.0f);
            Assert.InRange(position.Z, -3.0f, 3.0f);
            AssertNormalized(direction);
        }
    }

    [Fact]
    public void BoxShell_PlacesParticleOnOneFace()
    {
        var random = new ParticleRandom(5u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Box,
            Size = new Vector3(2.0f, 4.0f, 6.0f),
            EmitFromShell = true,
        };

        ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

        bool onShell = MathF.Abs(MathF.Abs(position.X) - 1.0f) < 0.0001f
            || MathF.Abs(MathF.Abs(position.Y) - 2.0f) < 0.0001f
            || MathF.Abs(MathF.Abs(position.Z) - 3.0f) < 0.0001f;

        Assert.True(onShell);
        AssertNormalized(direction);
    }

    [Fact]
    public void SphereVolume_StaysInsideRadiusWithNormalizedDirection()
    {
        var random = new ParticleRandom(6u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Sphere,
            Radius = 5.0f,
        };

        for (int index = 0; index < 64; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.InRange(position.Length(), 0.0f, shape.Radius + 0.0001f);
            AssertNormalized(direction);
        }
    }

    [Fact]
    public void SphereShell_StaysOnRadius()
    {
        var random = new ParticleRandom(7u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Sphere,
            Radius = 4.0f,
            EmitFromShell = true,
        };

        ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

        Assert.Equal(shape.Radius, position.Length(), 4);
        AssertNormalized(direction);
    }

    [Fact]
    public void ConeDirection_StaysInsideConfiguredAngle()
    {
        var random = new ParticleRandom(8u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Cone,
            AngleDegrees = 25.0f,
        };
        float cosMax = MathF.Cos(MathHelper.ToRadians(shape.AngleDegrees));

        for (int index = 0; index < 64; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.Equal(Vector3.Zero, position);
            Assert.True(Vector3.Dot(direction, Vector3.UnitY) >= cosMax - 0.0001f);
            AssertNormalized(direction);
        }
    }

    [Fact]
    public void ConeShell_UsesConfiguredAngle()
    {
        var random = new ParticleRandom(9u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Cone,
            AngleDegrees = 30.0f,
            EmitFromShell = true,
        };

        ParticleShapeSampler.Sample(shape, ref random, out _, out Vector3 direction);

        Assert.Equal(MathF.Cos(MathHelper.ToRadians(shape.AngleDegrees)), Vector3.Dot(direction, Vector3.UnitY), 4);
        AssertNormalized(direction);
    }

    [Fact]
    public void CircleArc_ZeroRadiusDirectionFromAngle_DrawsAnAngleInTheArcWhateverTheRadius()
    {
        var random = new ParticleRandom(21u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Circle,
            Radius = 0.0f,
            ArcDegrees = 180.0f,
            DirectionFromAngle = true,
        };
        int firstHalf = 0;
        int secondHalf = 0;
        int straightUp = 0;

        for (int index = 0; index < 10000; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.Equal(Vector3.Zero, position);
            AssertNormalized(direction);
            Assert.Equal(0.0f, direction.Z);
            float angle = MathF.Atan2(direction.Y, direction.X);
            Assert.InRange(angle, 0.0f, MathF.PI);
            Assert.NotEqual(MathF.PI, angle);
            straightUp += direction == Vector3.UnitY ? 1 : 0;
            if (angle < MathF.PI * 0.5f)
            {
                firstHalf++;
            }
            else
            {
                secondHalf++;
            }
        }

        Assert.Equal(0, straightUp);
        Assert.InRange(firstHalf, 4500, 5500);
        Assert.InRange(secondHalf, 4500, 5500);
    }

    [Fact]
    public void CircleArc_RotatedNinetyDegreesInPitch_LiesInTheHorizontalPlane()
    {
        var random = new ParticleRandom(22u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Circle,
            Radius = 0.5f,
            ArcDegrees = 180.0f,
            DirectionFromAngle = true,
            RotationDegrees = new Vector3(90.0f, 0.0f, 0.0f),
        };
        int towardPositiveX = 0;
        int towardNegativeX = 0;

        for (int index = 0; index < 10000; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);

            Assert.InRange(MathF.Abs(position.Y), 0.0f, 1e-5f);
            Assert.InRange(MathF.Abs(direction.Y), 0.0f, 1e-5f);
            AssertNormalized(direction);
            towardPositiveX += direction.X > 0.0f ? 1 : 0;
            towardNegativeX += direction.X < 0.0f ? 1 : 0;
        }

        Assert.InRange(towardPositiveX, 4500, 5500);
        Assert.InRange(towardNegativeX, 4500, 5500);
    }

    [Fact]
    public void CircleArc_SmallerArc_KeepsTheAnglesInsideIt()
    {
        var random = new ParticleRandom(23u);
        var shape = new ShapeModule
        {
            ShapeType = ParticleShapeType.Circle,
            Radius = 1.0f,
            EmitFromShell = true,
            ArcDegrees = 90.0f,
        };

        for (int index = 0; index < 2000; index++)
        {
            ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out _);

            Assert.True(position.X >= -1e-6f && position.Y >= -1e-6f, $"{position} is outside the first quarter.");
        }
    }

    [Fact]
    public void Rotation_TurnsThePositionAndTheDirectionOfEveryShape()
    {
        Quaternion orientation = Quaternion.CreateFromYawPitchRoll(MathHelper.ToRadians(30.0f), MathHelper.ToRadians(20.0f), MathHelper.ToRadians(10.0f));
        var rotationDegrees = new Vector3(20.0f, 30.0f, 10.0f);
        foreach (ParticleShapeType type in Enum.GetValues<ParticleShapeType>())
        {
            var plain = new ShapeModule { ShapeType = type, Radius = 2.0f, Size = new Vector3(1.0f, 2.0f, 3.0f) };
            var rotated = new ShapeModule { ShapeType = type, Radius = 2.0f, Size = new Vector3(1.0f, 2.0f, 3.0f), RotationDegrees = rotationDegrees };
            var randomPlain = new ParticleRandom(24u);
            var randomRotated = new ParticleRandom(24u);

            ParticleShapeSampler.Sample(plain, ref randomPlain, out Vector3 position, out Vector3 direction);
            ParticleShapeSampler.Sample(rotated, ref randomRotated, out Vector3 rotatedPosition, out Vector3 rotatedDirection);

            Assert.Equal(randomPlain.State, randomRotated.State);
            AssertClose(Vector3.Transform(position, orientation), rotatedPosition);
            AssertClose(Vector3.Transform(direction, orientation), rotatedDirection);
        }
    }

    [Fact]
    public void Circle_DefaultFields_DrawTheSamePositionsAndDirectionsAsBefore()
    {
        foreach (bool shell in new[] { false, true })
        {
            foreach (float radius in new[] { 0.0f, 0.0005f, 1.0f, 3.5f })
            {
                var shape = new ShapeModule { ShapeType = ParticleShapeType.Circle, Radius = radius, EmitFromShell = shell };
                var random = new ParticleRandom(25u);
                var legacy = new ParticleRandom(25u);

                for (int index = 0; index < 500; index++)
                {
                    ParticleShapeSampler.Sample(shape, ref random, out Vector3 position, out Vector3 direction);
                    LegacySampleCircle(shape, ref legacy, out Vector3 expectedPosition, out Vector3 expectedDirection);

                    AssertSameBits(expectedPosition, position);
                    AssertSameBits(expectedDirection, direction);
                    Assert.Equal(legacy.State, random.State);
                }
            }
        }
    }

    [Fact]
    public void Circle_ArcOf360_IsTheDefaultCircle()
    {
        var plain = new ShapeModule { ShapeType = ParticleShapeType.Circle, Radius = 2.0f };
        var full = new ShapeModule { ShapeType = ParticleShapeType.Circle, Radius = 2.0f, ArcDegrees = 360.0f };
        var randomPlain = new ParticleRandom(26u);
        var randomFull = new ParticleRandom(26u);

        for (int index = 0; index < 200; index++)
        {
            ParticleShapeSampler.Sample(plain, ref randomPlain, out Vector3 position, out Vector3 direction);
            ParticleShapeSampler.Sample(full, ref randomFull, out Vector3 fullPosition, out Vector3 fullDirection);

            AssertSameBits(position, fullPosition);
            AssertSameBits(direction, fullDirection);
        }
    }

    [Fact]
    public void Validate_ArcAndRotation_AreChecked()
    {
        foreach (float arc in new[] { 0.0f, -10.0f, 360.5f, float.NaN, float.PositiveInfinity })
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(new ParticleEmitterDefinition { Name = "E", Modules = { new RateModule(), new ShapeModule { ArcDegrees = arc } } });

            Assert.Contains("Emitter 'E' shape arc must be greater than 0 and at most 360 degrees.", asset.Validate());
        }

        var rotation = new ParticleEffectAsset();
        rotation.Emitters.Add(new ParticleEmitterDefinition { Name = "E", Modules = { new RateModule(), new ShapeModule { RotationDegrees = new Vector3(0.0f, float.NaN, 0.0f) } } });
        Assert.Contains("Emitter 'E' shape rotation must be finite.", rotation.Validate());

        var valid = new ParticleEffectAsset();
        valid.Emitters.Add(new ParticleEmitterDefinition { Name = "E", Modules = { new RateModule(), new ShapeModule { ArcDegrees = 360.0f, RotationDegrees = new Vector3(90.0f, -45.0f, 10.0f) } } });
        Assert.Empty(valid.Validate());
    }

    [Fact]
    public void Serialization_ShapeAdditions_AreWrittenOnlyWhenTheyDiffer_AndRoundTrip()
    {
        var plain = new ParticleEffectAsset();
        plain.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var plainNode = new JObject();
        ParticleEffectAssetJsonWriter.Save(plain, plainNode);
        var plainShape = (JObject)plainNode["emitters"]![0]!["shape"]!;
        Assert.Null(plainShape["arc_degrees"]);
        Assert.Null(plainShape["rotation_degrees"]);
        Assert.Null(plainShape["direction_from_angle"]);

        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 120.0f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90.0f, 15.0f, -5.0f);
        emitter.GetOrAddModule<ShapeModule>().DirectionFromAngle = true;
        asset.Emitters.Add(emitter);
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);
        Assert.Equal(120.0f, loaded.Emitters[0].GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(new Vector3(90.0f, 15.0f, -5.0f), loaded.Emitters[0].GetOrAddModule<ShapeModule>().RotationDegrees);
        Assert.True(loaded.Emitters[0].GetOrAddModule<ShapeModule>().DirectionFromAngle);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);
        Assert.True(JToken.DeepEquals(node, again));
    }

    /// <summary>The circle sampling as it was before the arc, the orientation and the direction flag were added.</summary>
    private static void LegacySampleCircle(ShapeModule shape, ref ParticleRandom random, out Vector3 position, out Vector3 direction)
    {
        const float twoPi = MathF.PI * 2.0f;
        float angle = random.NextFloat(0.0f, twoPi);
        float radius = MathF.Max(0.0f, shape.Radius);
        float distance = shape.EmitFromShell ? radius : MathF.Sqrt(random.NextFloat01()) * radius;
        position = new Vector3(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance, 0.0f);
        float lengthSquared = position.LengthSquared();
        direction = lengthSquared <= 0.000001f ? Vector3.UnitY : position / MathF.Sqrt(lengthSquared);
    }

    private static void AssertSameBits(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(BitConverter.SingleToUInt32Bits(expected.X), BitConverter.SingleToUInt32Bits(actual.X));
        Assert.Equal(BitConverter.SingleToUInt32Bits(expected.Y), BitConverter.SingleToUInt32Bits(actual.Y));
        Assert.Equal(BitConverter.SingleToUInt32Bits(expected.Z), BitConverter.SingleToUInt32Bits(actual.Z));
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 5);
        Assert.Equal(expected.Y, actual.Y, 5);
        Assert.Equal(expected.Z, actual.Z, 5);
    }

    private static void AssertNormalized(Vector3 value)
    {
        Assert.Equal(1.0f, value.Length(), 4);
    }
}