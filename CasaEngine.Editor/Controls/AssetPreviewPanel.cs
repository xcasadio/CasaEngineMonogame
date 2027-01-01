using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.EditorServices.Audio;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Fonts;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Streaming;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Models;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.FontStashSharp;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Read-only document that previews a catalogued file which has no editing document (plan P6): the file name, the lines
/// read by <see cref="AssetPreviewReader"/>, and a preview area chosen by <see cref="AssetPreviewKind"/> (image, the six
/// faces of a cube map, play and stop for audio, the pages of a bitmap font, a 3D model, the first lines of a text
/// file, or a grayscale map for a binary file). Nothing is written to the file.
/// </summary>
/// <remarks>
/// A kind shown in the standard viewport (ADR-0307, <see cref="UsesStandardViewport"/>: a 3D model, and the pictures drawn as
/// flat quads in the front 2D viewport) puts the file name, the lines, the status and the extra details (the sample of a bitmap
/// font, the pages, the order of the cube faces) in <see cref="CreateInspectorContent"/>, as read-only properties of an
/// <see cref="MGInspector"/> (ADR-0315, D5), and only the viewport in <see cref="CreateContent"/>; the other kinds keep everything in the tab.
/// </remarks>
/// <remarks>
/// The GPU textures and the model of the preview are created when the content is built and released by
/// <see cref="Dispose"/>, which the editor calls when the tab closes. A preview that cannot be built (unsupported pixel
/// format, truncated file) leaves the information lines and says why in the status line.
/// </remarks>
internal sealed class AssetPreviewPanel : IDisposable
{
    private const int PageGap = 8;

    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "assetpreview";

    private static readonly string[] CubeFaceNames = { "+X", "-X", "+Y", "-Y", "+Z", "-Z" };

    private static readonly CubeMapFace[] CubeFaces =
    {
        CubeMapFace.PositiveX,
        CubeMapFace.NegativeX,
        CubeMapFace.PositiveY,
        CubeMapFace.NegativeY,
        CubeMapFace.PositiveZ,
        CubeMapFace.NegativeZ,
    };

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly List<Texture2D> _textures = new();
    private readonly FontStashSharpTextEngine _textEngine;
    private readonly IWindowInputSource _windowInputSource;

    private AssetPreviewInfo _info;
    private MGDockPanel _root;
    private MGTextBlock _statusText;
    private MGElement _header;
    private MGStackPanel _lines;
    private MGDockPanel _inspectorRoot;
    private MGInspector _inspector;
    private string _statusMessage = string.Empty;
    private readonly List<AssetPreviewLine> _extraLines = new();
    private MGTextBlock _sampleText;
    private ModelPreviewViewport _modelViewport;
    private TexturePreviewWorld _texturePreviewWorld;
    private WorldViewportPanel _viewportPanel;
    private RiggedModel _model;
    private BitmapFont _sampleFont;
    private string _sampleFontFamily;
    private Action _onPreviewReplaced;
    private readonly ExternalFileWatch _fileWatch = new();
    private bool _disposed;

    /// <summary>Creates the panel for <paramref name="info"/>; the content is built by <see cref="CreateContent"/>.</summary>
    /// <param name="textEngine">The text engine of the editor window, on which a bitmap font is registered for its sample text; null shows no sample.</param>
    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    public AssetPreviewPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, AssetPreviewInfo info, FontStashSharpTextEngine textEngine = null, IWindowInputSource windowInputSource = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(info);

        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _info = info;
        _textEngine = textEngine;
        _windowInputSource = windowInputSource;
        _fileWatch.Follow(info.FullPath);
    }

    /// <summary>What the panel shows.</summary>
    public AssetPreviewInfo Info => _info;

    /// <summary>Text of the status line (why a preview is missing, or what the audio preview does).</summary>
    public string StatusMessage => _statusMessage;

    /// <summary>
    /// True when the kind is shown in the standard viewport, with the file details in the Inspector (ADR-0307): a 3D model, an
    /// image, the faces of a cube map, the pages of a bitmap font and the grayscale view of a square binary map. The collision
    /// mesh view, audio, text and the other binary files keep their details in the tab.
    /// </summary>
    public bool UsesStandardViewport => _info.Kind switch
    {
        AssetPreviewKind.Model or AssetPreviewKind.Image or AssetPreviewKind.CubeMap or AssetPreviewKind.BitmapFont => true,
        AssetPreviewKind.Binary => _info.SquareMapSide > 0,
        _ => false,
    };

    /// <summary>
    /// True when the file name, the lines and the status are in the Inspector rather than in the tab: the kinds of
    /// <see cref="UsesStandardViewport"/>, and audio, whose tab keeps Play, Stop and the drawing of the file (plan D11).
    /// </summary>
    public bool ShowsDetailsInInspector => UsesStandardViewport || _info.Kind == AssetPreviewKind.Audio;

    /// <summary>Tag of the drawing of an audio file, for the tests.</summary>
    internal const string AudioWaveformTag = "audio-preview-waveform";

    /// <summary>The standard viewport of the tab, or null when the kind has none or the content is not built yet.</summary>
    internal WorldViewportPanel ViewportPanel => _viewportPanel;

    /// <summary>
    /// Builds the content on first call; returns the same element afterwards. A kind shown in the standard viewport gets only
    /// the viewport; the other kinds get the file name, the lines, the status and their preview area.
    /// </summary>
    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _root = new MGDockPanel(_window);
        FillContent();
        return _root;
    }

    private void FillContent()
    {
        EnsureInfoElements();
        if (!ShowsDetailsInInspector)
        {
            _root.TryAddChild(_header, Dock.Top);
            _root.TryAddChild(_lines, Dock.Top);
            _root.TryAddChild(_statusText, Dock.Top);
        }

        MGElement preview = BuildPreview();
        if (preview != null)
        {
            _root.TryAddChild(preview, Dock.Top);
        }

        // The preview builders added their details (font sample, pages, cube faces): the Inspector shows them.
        RefreshInspectorTree();
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>; null for a kind that keeps its details in the tab. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// The Inspector content of the tab: the file name above, then in an <see cref="MGInspector"/> the lines read from the file, the
    /// status and the extra details of the preview, as read-only properties. Shown by the editor's Inspector while the tab is the
    /// active document; built on first call and returned afterwards. A kind that keeps its details in the tab gets a short note instead.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _inspectorRoot = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        FillInspectorContent();
        return _inspectorRoot;
    }

    private void FillInspectorContent()
    {
        EnsureInfoElements();
        if (ShowsDetailsInInspector)
        {
            _inspector = new MGInspector(_window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                IsSearchBoxVisible = true,
                EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
                Margin = new Thickness(6, 0, 6, 6),
            };
            DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);
            _inspectorRoot.TryAddChild(_header, Dock.Top);
            _inspectorRoot.TryAddChild(_inspector, Dock.Top);
            RefreshInspectorTree();
        }
        else
        {
            _inspectorRoot.TryAddChild(new MGTextBlock(_window, "The details of this file are shown in its tab.")
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            }, Dock.Top);
        }
    }

    /// <summary>Builds the rows of the Inspector from the lines of the file, the status and the details added by the preview.</summary>
    private void RefreshInspectorTree()
    {
        if (_inspector == null)
        {
            return;
        }

        var builder = new InspectorBuilder();
        var file = builder.Category("file", "File");
        for (int index = 0; index < _info.Lines.Count; index++)
        {
            AssetPreviewLine line = _info.Lines[index];
            file.Property($"line{index}", new InspectorProperty<string>(() => line.Value), line.Label);
        }

        file.Property("status", new InspectorProperty<string>(() => _statusMessage), "Status");

        if (_extraLines.Count > 0 || _sampleText != null)
        {
            var details = builder.Category("details", "Details");
            if (_sampleText != null)
            {
                details.CustomRow("sample", _sampleText, "Sample");
            }

            for (int index = 0; index < _extraLines.Count; index++)
            {
                AssetPreviewLine line = _extraLines[index];
                details.Property($"detail{index}", new InspectorProperty<string>(() => line.Value), line.Label);
            }
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op for the other kinds.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        if (_fileWatch.TakeSignal())
        {
            FollowExternalChange();
        }

        _viewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>Reads the file again when another program changed it; true when it did. The elements the editor shows
    /// stay the same, only what they hold is built again.</summary>
    public bool FollowExternalChange()
    {
        byte[] content = _fileWatch.ReadChange();
        if (content == null || _disposed)
        {
            return false;
        }

        _fileWatch.Accept(content);
        AssetPreviewInfo info = AssetPreviewReader.Read(_info.FullPath);
        if (info.Kind == AssetPreviewKind.None)
        {
            return false;
        }

        ReleasePreview();
        _info = info;
        RemoveChildren(_root);
        RemoveChildren(_inspectorRoot);
        _header = null;
        _inspector = null;
        _extraLines.Clear();
        _sampleText = null;
        _statusMessage = string.Empty;
        if (_inspectorRoot != null)
        {
            FillInspectorContent();
        }

        if (_root != null)
        {
            FillContent();
        }

        return true;
    }

    /// <summary>Releases the input of the standard viewport when a press lands outside it; no-op for the other kinds.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _viewportPanel?.ReleaseInputIfOutside(position);
    }

    /// <summary>Binds the standard viewport before the hosted runtime draws; no-op for the other kinds.</summary>
    public void DrawViewport(GameTime gameTime)
    {
        _viewportPanel?.DrawViewport(gameTime);
    }

    private static void RemoveChildren(MGDockPanel panel)
    {
        if (panel == null)
        {
            return;
        }

        foreach (MGElement child in panel.Children.ToArray())
        {
            panel.TryRemoveChild(child);
        }
    }

    private void EnsureInfoElements()
    {
        if (_header != null)
        {
            return;
        }

        _header = new MGTextBlock(_window, "[b]" + FTTokenizer.EscapeMarkdown(_info.FileName) + "[/b]  [opacity=0.65]read-only preview[/opacity]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        // The lines and the status are drawn in the tab by the kinds that keep their details there; the others show them in the Inspector.
        _lines = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 1,
            Margin = new Thickness(8, 0, 8, 4),
        };
        foreach (AssetPreviewLine line in _info.Lines)
        {
            _lines.TryAddChild(new MGTextBlock(_window, "[opacity=0.65]" + FTTokenizer.EscapeMarkdown(line.Label) + ":[/opacity]  " + FTTokenizer.EscapeMarkdown(line.Value))
            {
                WrapText = true,
            });
        }

        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_statusMessage))
        {
            Margin = new Thickness(8, 0, 8, 6),
            Opacity = 0.75f,
            WrapText = true,
        };
    }

    /// <summary>
    /// Starts the audio preview on the Editor bus, replacing the preview of any other tab (plan D12). Does nothing for a file that is
    /// not audio.
    /// </summary>
    public void PlayPreview()
    {
        if (_info.Kind != AssetPreviewKind.Audio)
        {
            return;
        }

        EditorAudioPreviewPlayer player = _editorRuntime?.AudioPreview;
        if (player?.AudioService == null)
        {
            SetStatus("No audio service available for the preview.");
            return;
        }

        AssetInfo assetInfo = FindCatalogEntry(_info.FullPath);
        if (assetInfo == null)
        {
            SetStatus("The file is not declared in the asset catalog, so the engine cannot play it.");
            return;
        }

        // A raw wav or ogg is not a SoundAsset: a transient one, never saved, names the catalogued file. The Editor bus keeps
        // the game mix from silencing the preview, and priority 0 means it never steals a game voice.
        bool streamed = _info.Extension == ".ogg";
        var transient = new SoundAsset
        {
            Name = _info.FileName,
            AudioFileAssetId = assetInfo.Id,
            IsStreaming = streamed,
            BusName = AudioBusNames.Editor,
        };

        _onPreviewReplaced ??= OnPreviewReplaced;
        if (streamed)
        {
            bool streamStarted = player.PlayStream(this, transient, _onPreviewReplaced);
            SetStatus(streamStarted ? "Playing (streamed)" : "The stream could not be started.");
            return;
        }

        bool started = player.PlaySound(this, transient, _onPreviewReplaced);
        SetStatus(started ? "Playing" : "The sound could not be played.");
    }

    /// <summary>Stops the audio preview of this tab; one another tab started keeps playing.</summary>
    public void StopPreview()
    {
        _editorRuntime?.AudioPreview.Stop(this);
    }

    private void OnPreviewReplaced()
    {
        SetStatus("Stopped: another preview started.");
    }

    /// <summary>Stops the audio and releases the textures, the model and its view.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _fileWatch.Dispose();
        ReleasePreview();
    }

    // The sound, the viewport, the preview worlds, the model, the font and the textures.
    private void ReleasePreview()
    {
        StopPreview();

        // The viewport goes first: it stops showing the preview world before the world and the model are released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;
        _texturePreviewWorld?.Dispose();
        _texturePreviewWorld = null;
        _modelViewport?.Dispose();
        _modelViewport = null;
        ReleaseModel();
        ReleaseSampleFont();

        foreach (Texture2D texture in _textures)
        {
            texture.Dispose();
        }

        _textures.Clear();
    }

    private MGElement BuildPreview()
    {
        if (_info.Problem != null)
        {
            SetStatus(_info.Problem);
        }

        switch (_info.Kind)
        {
            case AssetPreviewKind.Image:
                return BuildImagePreview();
            case AssetPreviewKind.CubeMap:
                return BuildCubeMapPreview();
            case AssetPreviewKind.Audio:
                return BuildAudioPreview();
            case AssetPreviewKind.BitmapFont:
                return BuildBitmapFontPreview();
            case AssetPreviewKind.Model:
                return BuildModelPreview();
            case AssetPreviewKind.CollisionMesh:
                return BuildCollisionMeshPreview();
            case AssetPreviewKind.Text:
                return BuildTextPreview();
            case AssetPreviewKind.Binary:
                return BuildBinaryPreview();
            default:
                return null;
        }
    }

    // ------------------------------------------------------------------ image

    private MGElement BuildImagePreview()
    {
        Texture2D texture = TryLoadImage(_info.FullPath, out string error);
        if (texture == null)
        {
            SetStatus(error);
            return null;
        }

        return CreateTextureViewport(new[] { texture }, new[] { Point.Zero });
    }

    /// <summary>
    /// The standard front 2D viewport (ADR-0307) over a preview world that draws <paramref name="textures"/> as flat quads, texture
    /// <c>i</c> with its top-left corner at <paramref name="offsets"/><c>[i]</c> in pixels, and frames them when it opens. The
    /// panel keeps the ownership of the textures (<see cref="_textures"/>). Null, with the reason in the status line, when the
    /// editor runtime or the window input is missing.
    /// </summary>
    private MGElement CreateTextureViewport(IReadOnlyList<Texture2D> textures, IReadOnlyList<Point> offsets)
    {
        if (_editorRuntime == null || _windowInputSource == null)
        {
            SetStatus("The image preview needs the editor runtime and window input, which are not available.");
            return null;
        }

        _texturePreviewWorld = new TexturePreviewWorld(_editorRuntime, "AssetPreviewTextureWorld");
        // A click selects the picture, so F frames it again; it cannot be moved.
        _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
        {
            EnablePreviewSelection = true,
            EnablePreviewGizmo = false,
            ShowEditorOverlays = false,
            UseFront2dCamera = true,
        };
        MGElement content = _viewportPanel.CreateContent();
        _viewportPanel.SetWorldOverride(_texturePreviewWorld.GetOrCreatePreviewWorld());
        _texturePreviewWorld.SetTiles(textures, offsets);
        _viewportPanel.FocusEntity(_texturePreviewWorld.PreviewEntity);
        return content;
    }

    private Texture2D TryLoadImage(string fullPath, out string error)
    {
        error = null;
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Texture2D texture = Texture2D.FromStream(_graphicsDevice, stream);
            _textures.Add(texture);
            return texture;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            error = $"The image cannot be shown: '{fullPath}' could not be decoded ({exception.Message}).";
            Logs.WriteWarning(error);
            return null;
        }
    }

    private MGImage CreateFitImage(Texture2D texture, int minHeight)
    {
        return new MGImage(_window, new MGTextureData(EditorIcons.AsImage(texture)!), Stretch: Stretch.Uniform)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(8, 0, 8, 8),
            MinHeight = minHeight,
            IsHitTestVisible = false,
        };
    }

    // --------------------------------------------------------------- collision mesh

    private MGElement BuildCollisionMeshPreview()
    {
        CollisionMeshPreviewImage image = _info.CollisionMeshImage;
        if (image == null)
        {
            // The reader already put the reason in the information lines and in the status line.
            return null;
        }

        var pixels = new Color[image.Width * image.Height];
        for (int i = 0; i < pixels.Length; i++)
        {
            int offset = i * 4;
            pixels[i] = new Color(image.Rgba[offset], image.Rgba[offset + 1], image.Rgba[offset + 2], image.Rgba[offset + 3]);
        }

        var texture = new Texture2D(_graphicsDevice, image.Width, image.Height, false, SurfaceFormat.Color);
        texture.SetData(pixels);
        _textures.Add(texture);

        SetStatus("Seen from above: first horizontal axis to the right, second one up. Green: shared edges, red: walls, cyan: segments (magenta: without slide, gray: inactive), yellow: points. Lighter triangles are higher.");
        return CreateFitImage(texture, minHeight: 320);
    }

    // ---------------------------------------------------------------- cube map

    private MGElement BuildCubeMapPreview()
    {
        if (!_info.IsCubeMap)
        {
            SetStatus("The DDS file is not a cube map, so there are no six faces to show.");
            return null;
        }

        XnaTextureCube cube;
        try
        {
            cube = TextureCubeLoader.LoadTextureCube(_info.FullPath, _graphicsDevice);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            SetStatus($"The faces cannot be shown: {exception.Message}");
            Logs.WriteWarning($"Cube map preview of '{_info.FullPath}': {exception.Message}");
            return null;
        }

        // The six faces side by side, in the order of CubeFaces: three per row, two rows.
        var faceTextures = new List<Texture2D>(CubeFaces.Length);
        var faceOffsets = new List<Point>(CubeFaces.Length);
        try
        {
            int gap = Math.Max(4, cube.Size / 16);
            for (int faceIndex = 0; faceIndex < CubeFaces.Length; faceIndex++)
            {
                Texture2D faceTexture = CreateFaceTexture(cube, CubeFaces[faceIndex]);
                _textures.Add(faceTexture);
                faceTextures.Add(faceTexture);
                faceOffsets.Add(new Point(faceIndex % 3 * (cube.Size + gap), faceIndex / 3 * (cube.Size + gap)));
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            SetStatus($"The faces cannot be shown: {exception.Message}");
            Logs.WriteWarning($"Cube map preview of '{_info.FullPath}': {exception.Message}");
            return null;
        }
        finally
        {
            cube.Dispose();
        }

        _extraLines.Add(new AssetPreviewLine("Faces (left to right, then top to bottom)", string.Join(", ", CubeFaceNames)));
        return CreateTextureViewport(faceTextures, faceOffsets);
    }

    /// <summary>Copies one face into a 2D texture of the same surface format.</summary>
    private Texture2D CreateFaceTexture(XnaTextureCube cube, CubeMapFace face)
    {
        int size = cube.Size;
        int byteCount = GetSurfaceByteCount(cube.Format, size);
        var data = new byte[byteCount];
        cube.GetData(face, data);

        var texture = new Texture2D(_graphicsDevice, size, size, false, cube.Format);
        texture.SetData(data);
        return texture;
    }

    private static int GetSurfaceByteCount(SurfaceFormat format, int size)
    {
        if (format is SurfaceFormat.Dxt1 or SurfaceFormat.Dxt1SRgb or SurfaceFormat.Dxt1a)
        {
            int blocks = (size + 3) / 4;
            return blocks * blocks * 8;
        }

        if (format is SurfaceFormat.Dxt3 or SurfaceFormat.Dxt3SRgb or SurfaceFormat.Dxt5 or SurfaceFormat.Dxt5SRgb)
        {
            int blocks = (size + 3) / 4;
            return blocks * blocks * 16;
        }

        int bytesPerPixel = format switch
        {
            SurfaceFormat.Color or SurfaceFormat.ColorSRgb or SurfaceFormat.Bgra32 or SurfaceFormat.Bgr32
                or SurfaceFormat.Rgba1010102 or SurfaceFormat.Rg32 or SurfaceFormat.Single => 4,
            SurfaceFormat.Bgr565 or SurfaceFormat.Bgra5551 or SurfaceFormat.Bgra4444 or SurfaceFormat.NormalizedByte2
                or SurfaceFormat.HalfSingle => 2,
            SurfaceFormat.Alpha8 => 1,
            SurfaceFormat.HalfVector4 or SurfaceFormat.Rgba64 or SurfaceFormat.NormalizedByte4 or SurfaceFormat.HalfVector2 => 8,
            SurfaceFormat.Vector4 => 16,
            _ => throw new NotSupportedException($"the surface format {format} is not supported by the preview"),
        };
        return size * size * bytesPerPixel;
    }

    // ------------------------------------------------------------------- audio

    /// <summary>
    /// Play and Stop, then the drawing of the file decoded once, as the sound document draws it (plan D11). The header lines are in
    /// the Inspector.
    /// </summary>
    private MGElement BuildAudioPreview()
    {
        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(8, 6, 8, 8),
        };
        toolbar.TryAddChild(CreateButton("Play", PlayPreview));
        toolbar.TryAddChild(CreateButton("Stop", StopPreview));

        AudioWaveformResult waveformResult = AudioWaveformBuilder.BuildFromFile(_info.FullPath);
        var envelope = new AudioEnvelopeControl(_window, new WaveformEnvelopeSource { Waveform = waveformResult.Waveform })
        {
            ShowLevelMarks = false,
            Tag = AudioWaveformTag,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8, 0, 8, 2),
        };
        var waveformText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(SoundAssetInspectorPanel.DescribeWaveform(waveformResult)))
        {
            Margin = new Thickness(8, 0, 8, 8),
            VerticalAlignment = VerticalAlignment.Top,
            Opacity = 0.7f,
        };

        var panel = new MGDockPanel(_window);
        panel.TryAddChild(toolbar, Dock.Top);
        panel.TryAddChild(envelope, Dock.Top);
        panel.TryAddChild(waveformText, Dock.Top);
        return panel;
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 72,
            PreferredHeight = 26,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private static AssetInfo FindCatalogEntry(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return null;
        }

        string relativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        return AssetCatalog.GetByFileName(relativePath)
               ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }

    // ------------------------------------------------------------- bitmap font

    private MGElement BuildBitmapFontPreview()
    {
        if (_info.PageFiles.Count == 0)
        {
            return null;
        }

        MGTextBlock sample = TryCreateSampleText();

        string folder = Path.GetDirectoryName(_info.FullPath) ?? string.Empty;
        var pageTextures = new List<Texture2D>(_info.PageFiles.Count);
        var pageOffsets = new List<Point>(_info.PageFiles.Count);
        int nextPageTop = 0;

        var missing = new List<string>();
        foreach (string pageFile in _info.PageFiles)
        {
            string pagePath = Path.GetFullPath(Path.Combine(folder, pageFile));
            Texture2D texture = File.Exists(pagePath) ? TryLoadImage(pagePath, out _) : null;
            if (texture == null)
            {
                missing.Add(pageFile);
                continue;
            }

            _extraLines.Add(new AssetPreviewLine(
                "Page " + (_extraLines.Count + 1).ToString(CultureInfo.InvariantCulture),
                pageFile + "  " + texture.Width.ToString(CultureInfo.InvariantCulture) + " x " + texture.Height.ToString(CultureInfo.InvariantCulture)));

            // The pages are stacked, top to bottom, in the order of the descriptor.
            pageTextures.Add(texture);
            pageOffsets.Add(new Point(0, nextPageTop));
            nextPageTop += texture.Height + PageGap;
        }

        if (missing.Count > 0)
        {
            SetStatus("Page image not shown: " + string.Join(", ", missing) + " (missing or not decodable, looked up next to the descriptor).");
        }

        // The sample text is drawn by MGUI with the font, so it goes in the Inspector with the page list.
        _sampleText = sample;

        if (pageTextures.Count == 0)
        {
            return null;
        }

        return CreateTextureViewport(pageTextures, pageOffsets);
    }

    /// <summary>
    /// Loads the font with the engine loader (the panel owns it, outside the asset cache) and registers it on the editor text
    /// engine under a family no real font uses, then returns a text block drawn with it. On failure it says why in the status
    /// line and returns null, so the page images are still shown.
    /// </summary>
    private MGTextBlock TryCreateSampleText()
    {
        if (_textEngine == null || _editorRuntime == null)
        {
            SetStatus("No sample text: the editor text engine is not available.");
            return null;
        }

        try
        {
            _sampleFont = (BitmapFont)new BitmapFontLoader().LoadAsset(_info.FullPath, _editorRuntime.AssetContentManager);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or KeyNotFoundException
                                              or FormatException or ArgumentException or NotSupportedException)
        {
            SetStatus($"No sample text: the font cannot be loaded ({exception.Message})");
            Logs.WriteWarning($"Bitmap font preview of '{_info.FullPath}': {exception.Message}");
            return null;
        }

        _sampleFontFamily = "assetpreview-" + Guid.NewGuid().ToString("N");
        _textEngine.AddStaticFont(_sampleFontFamily, CustomFontStyles.Normal, _sampleFont.Font);

        var text = new MGTextBlock(_window, "The quick brown fox jumps over\nthe lazy dog 0123456789")
        {
            Margin = new Thickness(0, 0, 0, 4),
        };
        text.TrySetFont(_sampleFontFamily, 36);
        return text;
    }

    private void ReleaseSampleFont()
    {
        if (_sampleFontFamily != null)
        {
            _textEngine?.RemoveStaticFont(_sampleFontFamily, CustomFontStyles.Normal);
            _sampleFontFamily = null;
        }

        // Disposing gives back the page texture handles the loader acquired.
        _sampleFont?.Dispose();
        _sampleFont = null;
    }

    // ------------------------------------------------------------------- model

    private MGElement BuildModelPreview()
    {
        if (_editorRuntime == null)
        {
            SetStatus("The 3D preview needs the editor runtime, which is not available.");
            return null;
        }

        // ADR-0290: the file is read and drawn as the runtime does; a file the runtime loader refuses shows nothing.
        try
        {
            _model = GltfModelPreview.Load(_info.FullPath, _editorRuntime.AssetContentManager);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            SetStatus($"The model cannot be read: {exception.Message}");
            Logs.WriteWarning($"Model preview of '{_info.FullPath}': {exception.Message}");
            return null;
        }

        if (_model == null)
        {
            SetStatus("The runtime cannot load this model (see the logs).");
            return null;
        }

        if (_model.Meshes == null || _model.Meshes.Length == 0)
        {
            SetStatus("The model has no mesh to show.");
            ReleaseModel();
            return null;
        }

        if (_windowInputSource == null)
        {
            SetStatus("The 3D preview needs the editor window input, which is not available.");
            ReleaseModel();
            return null;
        }

        // ADR-0307: the preview world of the model is shown in the standard viewport, which frames the model when it opens.
        _modelViewport = new ModelPreviewViewport(_editorRuntime);
        _modelViewport.ShowSkinnedModel(_model, Path.GetFileNameWithoutExtension(_info.FullPath));
        // A click selects the model, so F frames it again as in the entity document; the model cannot be moved.
        _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
        {
            EnablePreviewSelection = true,
            EnablePreviewGizmo = false,
            PreviewSubject = () => _modelViewport?.ModelEntity,
        };
        MGElement content = _viewportPanel.CreateContent();
        _viewportPanel.SetWorldOverride(_modelViewport.GetOrCreatePreviewWorld());
        _viewportPanel.SetEnvironmentOverride(_modelViewport.EnvironmentOverride);
        _viewportPanel.FocusEntity(_modelViewport.ModelEntity);
        return content;
    }

    /// <summary>
    /// Reads the previewed model file again when it is one of <paramref name="assetIds"/> (ADR-0515). The old model stays
    /// shown when the file cannot be read.
    /// </summary>
    public void ReloadModel(IReadOnlyCollection<Guid> assetIds)
    {
        if (_model == null || _modelViewport == null
            || !assetIds.Contains(OpenAssetFile.CatalogIdOf(Path.GetRelativePath(EngineEnvironment.ProjectPath, _info.FullPath))))
        {
            return;
        }

        RiggedModel reloaded;
        try
        {
            reloaded = GltfModelPreview.Load(_info.FullPath, _editorRuntime.AssetContentManager);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            Logs.WriteWarning($"Model preview of '{_info.FullPath}': {exception.Message}");
            return;
        }

        if (reloaded?.Meshes == null || reloaded.Meshes.Length == 0)
        {
            reloaded?.Dispose();
            return;
        }

        // The viewport drops the entity of the previous model first; only then are its buffers released.
        _modelViewport.ShowSkinnedModel(reloaded, Path.GetFileNameWithoutExtension(_info.FullPath));
        _model.Dispose();
        _model = reloaded;
        _viewportPanel?.FocusEntity(_modelViewport.ModelEntity);
    }

    /// <summary>
    /// Reads the previewed image again when it is one of <paramref name="assetIds"/> (ADR-0515). The old picture stays shown
    /// when the file cannot be read.
    /// </summary>
    public void ReloadImage(IReadOnlyCollection<Guid> assetIds)
    {
        if (_info.Kind != AssetPreviewKind.Image || _textures.Count == 0
            || !assetIds.Contains(OpenAssetFile.CatalogIdOf(Path.GetRelativePath(EngineEnvironment.ProjectPath, _info.FullPath))))
        {
            return;
        }

        Texture2D previous = _textures[0];
        Texture2D reloaded = TryLoadImage(_info.FullPath, out string error);
        if (reloaded == null)
        {
            SetStatus(error);
            return;
        }

        // The world drops the previous quad first; only then is its texture released.
        _textures.Remove(reloaded);
        _textures[0] = reloaded;
        _texturePreviewWorld?.SetTiles(_textures, new[] { Point.Zero });
        _viewportPanel?.SetSelectedEntity(null);
        previous.Dispose();
        if (_texturePreviewWorld != null)
        {
            _viewportPanel?.FocusEntity(_texturePreviewWorld.PreviewEntity);
        }
    }

    private void ReleaseModel()
    {
        if (_model == null)
        {
            return;
        }

        // The preview owns the model: the SkinnedMesh of the view takes no handle on it (ADR-0290).
        _model.Dispose();
        _model = null;
    }

    // -------------------------------------------------------------------- text

    private MGElement BuildTextPreview()
    {
        // FTTokenizer.EscapeMarkdown keeps every '[' of the file text from being read as MGUI markup (as LogsPanel does).
        var text = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_info.TextPreview))
        {
            Margin = new Thickness(8, 0, 8, 8),
            WrapText = false,
        };

        var scroll = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        scroll.SetContent(text);
        return scroll;
    }

    // ------------------------------------------------------------------ binary

    private MGElement BuildBinaryPreview()
    {
        int side = _info.SquareMapSide;
        if (side == 0)
        {
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(_info.FullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus($"The map cannot be shown: {exception.Message}");
            return null;
        }

        if (bytes.Length != (long)side * side)
        {
            SetStatus("The map cannot be shown: the file changed size since it was read.");
            return null;
        }

        byte[] gray = AssetPreviewGrayscale.Downsample(bytes, side, AssetPreviewGrayscale.MaxPreviewSide, out int outputSide);
        var pixels = new Color[gray.Length];
        for (int i = 0; i < gray.Length; i++)
        {
            byte value = gray[i];
            pixels[i] = new Color(value, value, value, (byte)255);
        }

        var texture = new Texture2D(_graphicsDevice, outputSide, outputSide, false, SurfaceFormat.Color);
        texture.SetData(pixels);
        _textures.Add(texture);

        SetStatus(side > outputSide
            ? $"Grayscale preview of the {side} x {side} map, sampled down to {outputSide} x {outputSide}."
            : $"Grayscale preview of the {side} x {side} map.");
        return CreateTextureViewport(new[] { texture }, new[] { Point.Zero });
    }

    private void SetStatus(string message)
    {
        _statusMessage = message ?? string.Empty;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(message);
        }

        _inspector?.RefreshValues();
    }
}
