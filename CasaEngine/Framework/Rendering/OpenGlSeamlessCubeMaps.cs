using System.Runtime.InteropServices;
using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Turns on seamless cube map filtering (GL_TEXTURE_CUBE_MAP_SEAMLESS, core since OpenGL 3.2) in the OpenGL context of
/// MonoGame DesktopGL, which never enables it (ADR-0157). Without it each cube face is filtered as a separate 2D texture and
/// its edge texels follow the wrap mode of the texture: with Wrap they blend with the opposite edge of the same face, which
/// draws a line of wrong pixels along the edges of a sky cube and of the reflections.
/// </summary>
/// <remarks>
/// A Clamp sampler state on the draw is not enough: under OpenGL, MonoGame writes the sampler state into the texture object,
/// one slot after the other, so a cube also left bound to another slot (a sky cube that is also a reflection cube) takes the
/// state of the last slot. Seamless filtering ignores the wrap mode at the face edges and filters across the faces, as
/// Direct3D 10 and later always do. It is a state of the context: one call, on the thread that owns it.
/// </remarks>
internal static class OpenGlSeamlessCubeMaps
{
    private const string Library = "opengl32.dll";
    private const uint TextureCubeMapSeamless = 0x884F;

    public static void Enable()
    {
        try
        {
            GlEnable(TextureCubeMapSeamless);
            if (!GlIsEnabled(TextureCubeMapSeamless))
            {
                Logs.WriteWarning("Seamless cube map filtering is not supported by the OpenGL context: cube maps may show lines along the edges of their faces.");
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            Logs.WriteWarning($"Seamless cube map filtering cannot be enabled: {exception.Message}");
        }
    }

    /// <summary>True when seamless cube map filtering is on in the OpenGL context current on this thread.</summary>
    public static bool IsEnabled() => GlIsEnabled(TextureCubeMapSeamless);

    [DllImport(Library, EntryPoint = "glEnable")]
    private static extern void GlEnable(uint capability);

    [DllImport(Library, EntryPoint = "glIsEnabled")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool GlIsEnabled(uint capability);
}
