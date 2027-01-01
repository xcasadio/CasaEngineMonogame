using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Tests.Serialization;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public class ShadowPassAtlasCreationTests
{
    [Fact]
    public void ARefusedSize_IsWarnedOnce_AndNotTriedAgain()
    {
        using var warnings = WarningCapture.Start();
        var requested = new List<int>();
        var pass = new ShadowPass
        {
            CreateShadowMapAtlas = (_, resolution, _) =>
            {
                requested.Add(resolution);
                throw new InvalidOperationException("refused");
            }
        };
        int first = 700_001;
        int second = 700_003;

        for (int frame = 0; frame < 3; frame++)
        {
            pass.EnsureShadowMapAtlas(null!, first);
        }

        // Two surface formats are tried for the only attempt at a size.
        Assert.Equal([first, first], requested);
        Assert.Single(warnings.Containing(first.ToString()));

        pass.EnsureShadowMapAtlas(null!, second);
        pass.EnsureShadowMapAtlas(null!, first);

        Assert.Equal([first, first, second, second], requested);
        Assert.Single(warnings.Containing(second.ToString()));
    }
}
