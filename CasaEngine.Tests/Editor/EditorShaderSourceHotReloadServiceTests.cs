using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Audit S12-D5: the editor runs on OpenGL, so a hot reload compiles for DesktopGL, whatever Content.mgcb says.
/// </summary>
public sealed class EditorShaderSourceHotReloadServiceTests
{
    [Fact]
    public void Reconfigure_CompilesForDesktopGl()
    {
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        using var service = new EditorShaderSourceHotReloadService(runtime);

        service.Reconfigure();

        var platform = typeof(EditorShaderSourceHotReloadService)
            .GetField("_targetPlatform", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(service);
        Assert.Equal("DesktopGL", platform!.ToString());
    }
}
