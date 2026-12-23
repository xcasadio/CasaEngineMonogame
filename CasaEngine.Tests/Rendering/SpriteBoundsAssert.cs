using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

internal static class SpriteBoundsAssert
{
    /// <summary>
    /// Draws the sprite for cameras all around it and checks that its bounds, which do not depend on the camera, hold every
    /// corner queued. With <paramref name="tight"/>, also checks that a corner of some view comes near the sphere they surround.
    /// </summary>
    public static void HoldTheCornersOfEveryView(SceneComponent sprite, World world, SpriteRendererQueueProbe probe, Action submit, bool tight)
    {
        const float distance = 300f;
        //  A part is drawn a very small step nearer to the camera than its plane.
        const float tolerance = 1e-3f * distance;
        BoundingBox bounds = sprite.GetBoundingBox();
        Vector3 centre = (bounds.Min + bounds.Max) * 0.5f;
        float radius = (bounds.Max.X - bounds.Min.X) * 0.5f;
        float farthest = 0f;

        for (int yaw = 0; yaw < 24; yaw++)
        {
            for (int pitch = -4; pitch <= 4; pitch++)
            {
                Quaternion orientation = Quaternion.CreateFromYawPitchRoll(yaw * MathHelper.TwoPi / 24f, pitch * MathHelper.PiOver2 / 4f, yaw * 0.3f);
                Vector3 camera = centre + Vector3.Transform(Vector3.Backward, orientation) * distance;
                Matrix view = Matrix.Invert(Matrix.CreateFromQuaternion(orientation) * Matrix.CreateTranslation(camera));
                probe.Clear();
                world.SetCurrentRenderFrame(new RenderFrame(view, Matrix.CreatePerspectiveFieldOfView(0.8f, 1f, 1f, 5000f), camera, new Rectangle(0, 0, 64, 64)));
                submit();
                world.SetCurrentRenderFrame(null);

                Assert.NotEmpty(probe.Queue);
                Assert.Equal(bounds, sprite.GetBoundingBox());
                for (int entry = 0; entry < probe.Queue.Count; entry++)
                {
                    foreach (var (position, _) in probe[entry].Vertices())
                    {
                        Vector3 outside = Vector3.Max(position - bounds.Max, bounds.Min - position);
                        Assert.True(MathF.Max(outside.X, MathF.Max(outside.Y, outside.Z)) <= tolerance, $"yaw {yaw}, pitch {pitch}: {position} outside {bounds}");
                        farthest = MathF.Max(farthest, (position - centre).Length());
                    }
                }
            }
        }

        if (tight)
        {
            Assert.Equal(radius, farthest, tolerance);
        }
    }
}
