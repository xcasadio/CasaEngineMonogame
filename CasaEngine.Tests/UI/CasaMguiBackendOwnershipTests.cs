using System.Text.RegularExpressions;
using Xunit;

namespace CasaEngine.Tests.UI;

public class CasaMguiBackendOwnershipTests
{
    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    [Fact]
    public void CasaEngineProject_ReferencesTheDrawingCodeOfMgui_NotItsContractsProject()
    {
        string projectText = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine", "CasaEngine.csproj"));

        Assert.DoesNotContain("MGUI.MonoGame.Integration.csproj", projectText, StringComparison.Ordinal);
        //  The drawing code of MGUI lives there (ADR-0639); the contracts project comes with the MGUI projects that already reference it.
        Assert.Contains("MGUI.MonoGame.LegacyRenderer.csproj", projectText, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeAndEditorBootstrap_Use_CasaOwnedBackendTypes()
    {
        string uiRootText = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine", "Framework", "UI", "UIRoot.cs"));
        string editorGameText = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.Editor", "GameEditor.cs"));

        Assert.Contains("CasaMonoGameBackendBootstrap.Create", uiRootText, StringComparison.Ordinal);
        Assert.Contains("CasaMonoGameBackendBootstrap.Create", editorGameText, StringComparison.Ordinal);
        Assert.Contains("CasaGameRenderHost<GameEditor>", editorGameText, StringComparison.Ordinal);
    }

    [Fact]
    public void MguiSharedAndCore_DoNotReference_AposShapes_Or_NvgSharp()
    {
        string[] sourceRoots =
        {
            Path.Combine(RepoRoot, "MGUI", "MGUI.Shared"),
            Path.Combine(RepoRoot, "MGUI", "MGUI.Core"),
        };

        string[] forbiddenTokens =
        {
            "Apos.Shapes",
            "NvgSharp",
        };

        List<string> violations = CollectForbiddenTokenViolations(sourceRoots, forbiddenTokens);
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void NonEditorRuntimeSourcePaths_DoNotReference_NvgSharp()
    {
        string[] sourceRoots =
        {
            Path.Combine(RepoRoot, "CasaEngine"),
            Path.Combine(RepoRoot, "CasaEngine.Demos"),
            Path.Combine(RepoRoot, "CasaEngine.EditorServices"),
        };

        List<string> violations = CollectForbiddenTokenViolations(sourceRoots, new[] { "NvgSharp" });
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void CasaEngineCoreRuntimeSourcePaths_DoNotReference_AposShapes()
    {
        string[] sourceRoots =
        {
            Path.Combine(RepoRoot, "CasaEngine"),
        };

        List<string> violations = CollectForbiddenTokenViolations(sourceRoots, new[] { "Apos.Shapes" });
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void PrimitiveContext_Passes_ResolvedBlendState_To_PrimitiveBatch()
    {
        string transactionText = ReadMguiDrawingSource("DrawTransaction.cs");

        Assert.Matches(new Regex(@"PrimitiveBatch\.Begin\(\s*\w+\s*,\s*CurrentSettings\.Transform\s*,\s*CurrentBlendState\s*\)", RegexOptions.CultureInvariant), transactionText);

        // Without an explicit blend state, MonoGame.Extended's PrimitiveBatch draws with NonPremultiplied and paints the
        // ColorWriteDisable stencil clip geometry of rounded borders over their content.
        Regex twoArgumentBegin = new(@"PrimitiveBatch\w*\.Begin\(\s*ref\s+\w+\s*,\s*ref\s+\w+\s*\)", RegexOptions.CultureInvariant);
        string[] sourceRoots =
        {
            Path.Combine(RepoRoot, "CasaEngine"),
            Path.Combine(RepoRoot, "CasaEngine.AposShapes"),
            Path.Combine(RepoRoot, "CasaEngine.Editor"),
        };

        List<string> violations = new();
        foreach (string filePath in EnumerateSourceFiles(sourceRoots))
        {
            if (twoArgumentBegin.IsMatch(File.ReadAllText(filePath)))
            {
                violations.Add(Path.GetRelativePath(RepoRoot, filePath));
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void NominalSourcePaths_DoNotReference_UpstreamConcreteBackendTypes()
    {
        string[] sourceRoots =
        {
            Path.Combine(RepoRoot, "CasaEngine"),
            Path.Combine(RepoRoot, "CasaEngine.Editor"),
            Path.Combine(RepoRoot, "CasaEngine.EditorServices"),
            Path.Combine(RepoRoot, "CasaEngine.Demos"),
        };

        (Regex Pattern, string Label)[] forbiddenPatterns =
        {
            (new Regex(@"\bMainRenderer\b", RegexOptions.CultureInvariant), "MainRenderer"),
            (new Regex(@"\bDrawTransaction\b", RegexOptions.CultureInvariant), "DrawTransaction"),
            (new Regex(@"\bMonoGameBackendBootstrap\b", RegexOptions.CultureInvariant), "MonoGameBackendBootstrap"),
            (new Regex(@"\bGameRenderHost<", RegexOptions.CultureInvariant), "GameRenderHost<>"),
            (new Regex(@"Desktop\.Renderer\b", RegexOptions.CultureInvariant), "Desktop.Renderer"),
        };

        List<string> violations = new();

        foreach (string filePath in EnumerateSourceFiles(sourceRoots))
        {
            if (filePath.Contains(Path.Combine("Framework", "UI", "Backend", "MonoGame"), StringComparison.Ordinal))
            {
                continue;
            }

            string content = File.ReadAllText(filePath);
            foreach ((Regex pattern, string label) in forbiddenPatterns)
            {
                if (pattern.IsMatch(content))
                {
                    violations.Add($"{Path.GetRelativePath(RepoRoot, filePath)} -> {label}");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void BackendParityDocument_Lists_MainRendererResponsibilities()
    {
        string documentation = File.ReadAllText(Path.Combine(RepoRoot, "docs", "engine", "casaengine-mgui-backend.md"));
        string[] expectedRows =
        {
            "| Host / raw input / surface |",
            "| GraphicsDevice / SpriteBatch / PrimitiveBatch |",
            "| ContentManager / FontManager / AssetProvider / TextEngine |",
            "| RegisterView |",
            "| ScrollMarker / solid color cache / circle cache |",
            "| Draw transaction |",
            "| Rectangle / stencil / mask clipping |",
            "| Runtime bootstrap |",
            "| Editor bootstrap |",
            "| World-space / offscreen surface |",
        };

        foreach (string row in expectedRows)
        {
            Assert.Contains(row, documentation, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ExtensibilityArchitectureDocument_Lists_TargetLayers_And_ValidationMatrix()
    {
        string documentation = File.ReadAllText(Path.Combine(RepoRoot, "docs", "engine", "casaengine-mgui-backend-extensibility.md"));

        string[] expectedFragments =
        {
            "## Target layering",
            "`MainRenderer.CreateForDrawingOnly`",
            "`OverlayViewPipeline` still exposes a dedicated vector overlay stage that runs before MGUI composition.",
            "## Surface target model",
            "## Validation matrix",
            "`UIOverlayDemo`",
            "`WorldSpaceUIDemo`",
        };

        foreach (string fragment in expectedFragments)
        {
            Assert.Contains(fragment, documentation, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void PackageIsolation_UsesAposInOptionalBackend_AndNvgInEditorOnly()
    {
        string engineProject = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine", "CasaEngine.csproj"));
        string aposBackendProject = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.AposShapes", "CasaEngine.AposShapes.csproj"));
        string editorProject = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.Editor", "CasaEngine.Editor.csproj"));

        Assert.DoesNotContain("Apos.Shapes", engineProject, StringComparison.Ordinal);
        Assert.Contains("Apos.Shapes", aposBackendProject, StringComparison.Ordinal);
        Assert.DoesNotContain("NvgSharp", engineProject, StringComparison.Ordinal);
        Assert.Contains("NvgSharp", editorProject, StringComparison.Ordinal);
    }

    [Fact]
    public void DesktopRuntime_DrawsWithTheTransactionOfMgui_AndTheBackendHasNoDrawingCodeOfItsOwn()
    {
        string backend = Path.Combine(RepoRoot, "CasaEngine", "Framework", "UI", "Backend", "MonoGame");
        string runtime = File.ReadAllText(Path.Combine(backend, "CasaDesktopRuntime.cs"));

        Assert.Contains("MainRenderer.CreateForDrawingOnly", runtime, StringComparison.Ordinal);
        Assert.Contains("Renderer.BeginDrawTransaction", runtime, StringComparison.Ordinal);

        //  Every primitive entry point is the one of MGUI: no file of the backend opens a batch or implements the drawing context.
        Regex ownDrawing = new(@"IUIDrawContext|IMonoGameDrawContext\s*,|class\s+\w*(DrawTransaction|ShapeRenderer|ClipManager)|SpriteBatch\.Begin\(", RegexOptions.CultureInvariant);
        List<string> violations = EnumerateSourceFiles(new[] { backend })
            .Where(filePath => ownDrawing.IsMatch(File.ReadAllText(filePath)))
            .Select(filePath => Path.GetRelativePath(RepoRoot, filePath))
            .ToList();

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void OverlayPipeline_RendersVectorPass_BeforeUiComposition()
    {
        string pipeline = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.Editor", "Runtime", "Rendering", "OverlayViewPipeline.cs"));

        int vectorIndex = pipeline.IndexOf("RenderVectorOverlay(graphicsDevice, view, in frame);", StringComparison.Ordinal);
        int uiIndex = pipeline.IndexOf("RenderUIOverlay(graphicsDevice, view, in frame);", StringComparison.Ordinal);

        Assert.True(vectorIndex >= 0, "The vector overlay stage should be present in OverlayViewPipeline.");
        Assert.True(uiIndex >= 0, "The UI overlay stage should be present in OverlayViewPipeline.");
        Assert.True(vectorIndex < uiIndex, "The vector overlay stage must execute before UI composition.");
    }

    [Fact]
    public void ClipManager_Handles_Each_Strategy_Apart()
    {
        string clipManager = ReadMguiDrawingSource("Clipping", "ClipManager.cs");

        Assert.Contains("ClipStrategy.Scissor => PushScissor(resolution)", clipManager, StringComparison.Ordinal);
        Assert.Contains("ClipStrategy.Stencil => PushStencil(resolution)", clipManager, StringComparison.Ordinal);
        Assert.Contains("ClipStrategy.Mask => PushMask(resolution)", clipManager, StringComparison.Ordinal);
    }

    [Fact]
    public void SetRenderTarget_EndsCurrentContext_BeforeSwitchingTargets()
    {
        string transaction = ReadMguiDrawingSource("DrawTransaction.cs");
        int start = transaction.IndexOf("public void SetRenderTarget(RenderTarget2D New, Color? ClearColor)", StringComparison.Ordinal);
        Assert.True(start >= 0, "The transaction should switch render targets itself.");

        int endContextIndex = transaction.IndexOf("EndDraw(CurrentContext);", start, StringComparison.Ordinal);
        int setTargetIndex = transaction.IndexOf("GraphicsDevice.SetRenderTarget(New);", start, StringComparison.Ordinal);

        Assert.True(endContextIndex >= 0, "The active draw context should be ended before switching targets.");
        Assert.True(setTargetIndex >= 0, "The new render target should be set explicitly.");
        Assert.True(endContextIndex < setTargetIndex, "The active draw context must be ended before GraphicsDevice.SetRenderTarget is called.");
    }

    [Fact]
    public void MaskClip_UsesTemporaryRenderTargetPool_And_ReturnsTargets()
    {
        string clipManager = ReadMguiDrawingSource("Clipping", "ClipManager.cs");

        Assert.Contains("RentTemporaryRenderTarget(", clipManager, StringComparison.Ordinal);
        Assert.Contains("ReturnTemporaryRenderTarget(", clipManager, StringComparison.Ordinal);
    }

    private static string ReadMguiDrawingSource(params string[] relativePath)
        => File.ReadAllText(Path.Combine(RepoRoot, "MGUI", "MGUI.MonoGame.Integration", "Rendering", Path.Combine(relativePath)));

    private static List<string> CollectForbiddenTokenViolations(IEnumerable<string> sourceRoots, IEnumerable<string> forbiddenTokens)
    {
        List<string> violations = new();

        foreach (string filePath in EnumerateSourceFiles(sourceRoots))
        {
            string content = File.ReadAllText(filePath);
            foreach (string token in forbiddenTokens)
            {
                if (content.Contains(token, StringComparison.Ordinal))
                {
                    violations.Add($"{Path.GetRelativePath(RepoRoot, filePath)} -> {token}");
                }
            }
        }

        return violations;
    }

    private static IEnumerable<string> EnumerateSourceFiles(IEnumerable<string> roots)
    {
        foreach (string root in roots)
        {
            foreach (string filePath in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (IsIgnoredPath(filePath))
                {
                    continue;
                }

                yield return filePath;
            }
        }
    }

    private static bool IsIgnoredPath(string path)
        => path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || path.Contains(Path.DirectorySeparatorChar + "artifacts" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}