using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Draws a catalogued MDEC video (ADR-0128) as a sprite of the world (ADR-0130): its position is the centre of the
/// picture and its Z orders it against the other sprites, the sprites of a smaller Z being drawn over it.
/// <para/>
/// The film does not test nor write the depth buffer (<c>ignoresDepth</c>), so a sprite of a smaller Z, drawn after it,
/// blends with it instead of being rejected by the depth test. Sprites that must blend with each other keep a same Z.
/// <para/>
/// The entity is made invisible by <see cref="InitializeWithWorld"/>, whatever its <c>is_visible</c> says: the film is
/// shown by a cutscene action (<see cref="Entity.IsVisible"/>) and started by <see cref="Play"/>. It advances with the
/// time received by <see cref="Update"/> (the scaled game time) only while it plays. When it ends, the last picture
/// stays drawn as long as the entity is visible.
/// <para/>
/// The playback follows the activity of the component (ADR-0257): <see cref="EntityComponent.OnDisable"/> (the entity or a
/// parent entity is disabled, the entity leaves the world) stops the film, and <see cref="EntityComponent.OnEnable"/>
/// starts it again from its first picture when it was playing at the moment of the <c>OnDisable</c> (with the same
/// hide-at-the-end rule); the <c>OnDisable</c> also stops the sound of a video that has one. A film that was not playing stays stopped, and an entity that enters the world never plays by
/// itself. The player and the asset hold are tied to the existence of the component: they are taken in
/// <see cref="InitializeWithWorld"/> and given back in <see cref="Detach"/>.
/// <para/>
/// JSON: <c>video</c> (required), the name or the id of a catalogued <c>mdecvideo</c> asset; <c>color</c> (optional), an
/// object <c>{ "r", "g", "b", "a" }</c> of integers from 0 to 255, white when absent; <c>sound_bus</c> (optional), the name of
/// the audio bus that plays the sound of the container, <see cref="AudioBusNames.Music"/> when absent; <c>placement</c>
/// (optional), <c>sprite</c> (the default) or <c>view_background</c> (see <see cref="Placement"/>); <c>draw_order</c>
/// (optional), an integer, 0 when absent (see <see cref="DrawOrder"/>).
/// <para/>
/// The sound of the film is played by the audio service of the game, with the world as the owner of the voice, so clearing the
/// world stops it. It starts with the film, not with the world: <see cref="Play"/> creates it and the first update that
/// advances the film starts it. <see cref="Stop"/> and the release of the component stop it, and an update of a zero time
/// (the game time scaled to nothing) pauses it until the first update of a positive time.
/// </summary>
[DisplayName("Video Sprite")]
public class VideoSpriteComponent : SceneComponent, IDisposable
{
    private static readonly string MdecVideoAssetType = Constants.FileNameExtensions.MdecVideo.TrimStart('.');

    private AssetHandle<MdecVideoAsset> _assetHandle;
    private MdecVideoPlayer _player;

    /// <summary>True for a film with a picture drawn as a sprite of the world, not behind the view.</summary>
    internal bool DrawsSprite => Placement == VideoPlacement.Sprite && _player?.Texture != null;
    private SpriteRendererComponent _spriteRendererComponent;
    private bool _isPlaying;
    private bool _hideWhenEnded;
    private bool _isSoundPausedByTime;
    private string _soundBus = AudioBusNames.Music;
    // ADR-0257: set by OnDisable when the film was playing, consumed by OnEnable; cleared by an explicit Stop() (a cutscene
    // that gave up on the film while it was off must not see it come back) and by the release of the player.
    private bool _resumeOnEnable;
    private bool _resumeHidesWhenEnded;
    private int _width;
    private int _height;
    private int _notifiedFrame = -1;
    private CasaEngine.Framework.Scene.World.World _backgroundWorld;

    /// <summary>Tint passed to the renderer, as is. White (no tint) by default.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Order among sprites of the same z (ADR-0131): at equal z the smaller value is drawn first, so the larger one is drawn
    /// over it. 0 by default, which keeps the plain draw calls. No effect on a sprite sorted by a sort key.
    /// </summary>
    public int DrawOrder { get; set; }

    /// <summary>
    /// Where the film is drawn, read when <see cref="InitializeWithWorld"/> runs. <see cref="VideoPlacement.Sprite"/> (the default)
    /// draws a sprite of the world. <see cref="VideoPlacement.ViewBackground"/> draws nothing here: the component registers itself
    /// in its world while it is active (<see cref="EntityComponent.OnEnable"/> to <see cref="EntityComponent.OnDisable"/>), and the world submits the current picture to the view background renderer at the start of the draw of every view, so
    /// the film stays on screen wherever the camera looks, even paused, as long as the entity is visible in the hierarchy. It is drawn before the
    /// meshes, fitted without distortion to the viewport; the position, scale and z of the entity play no part. A world draws one
    /// background per view: the first visible one registered. Meshes are drawn over it, and the sky of the environment is not drawn.
    /// </summary>
    public VideoPlacement Placement { get; set; } = VideoPlacement.Sprite;

    /// <summary>Name or id of the catalogued <c>mdecvideo</c> asset. Resolved in <see cref="InitializeWithWorld"/>.</summary>
    public string VideoName { get; set; }

    /// <summary>
    /// Name of the audio bus that plays the sound of the container (ignored by a container without sound).
    /// <see cref="AudioBusNames.Music"/> by default; null or empty gives the default. Read when the player is created, in
    /// <see cref="InitializeWithWorld"/>.
    /// </summary>
    public string SoundBus
    {
        get => _soundBus;
        set => _soundBus = string.IsNullOrEmpty(value) ? AudioBusNames.Music : value;
    }

    /// <summary>True between <see cref="Play"/> and the end of the film or <see cref="Stop"/>.</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>True once the film reached its end or failed. False while there is no player.</summary>
    public bool IsEnded => _player != null && _player.IsEnded;

    /// <summary>True once <see cref="InitializeWithWorld"/> created the player, until <see cref="Detach"/> or <see cref="Dispose"/>.</summary>
    internal bool HasPlayer => _player != null;

    /// <summary>
    /// Incremented by each <see cref="Play"/>. A caller that started the film keeps the value it read: when it differs,
    /// a later play owns the film and the earlier caller must leave it alone.
    /// </summary>
    internal int PlayGeneration { get; private set; }

    /// <summary>True while the current play hides the entity at the end of the film (<see cref="Play(bool)"/>).</summary>
    internal bool HidesWhenEnded => _hideWhenEnded;

    /// <summary>The texture the film is drawn from, null without a player.</summary>
    internal Texture2D Texture => _player?.Texture;

    /// <summary>Index of the picture in the texture (0 is the first picture), -1 without a player.</summary>
    public int CurrentFrameIndex => _player?.CurrentFrameIndex ?? -1;

    /// <summary>
    /// Played time of the film, in seconds, between two pictures included (paced by its sound when it plays); 0 without a
    /// player.
    /// </summary>
    public double PositionSeconds => _player?.PositionSeconds ?? 0.0;

    /// <summary>
    /// Played time of the film in pictures: while it plays, its whole part is <see cref="CurrentFrameIndex"/> and its fraction
    /// how far the time is through that picture. 0 without a player.
    /// </summary>
    internal double PositionFrames => _player?.PositionFrames ?? 0.0;

    /// <summary>Number of pictures of the film; 0 without a player.</summary>
    internal int FrameCount => _player?.FrameCount ?? 0;

    /// <summary>The time of picture <paramref name="frame"/> from the start of the film, in seconds; 0 without a player.</summary>
    internal double FrameTimeSeconds(int frame) => _player?.FrameTimeSeconds(frame) ?? 0.0;

    /// <summary>
    /// Raised by each <see cref="Update"/> that advances the time of the film, after <see cref="FrameChanged"/> when the
    /// picture changes, so a subscriber reads the time a frame is drawn with in the same update.
    /// </summary>
    internal event Action Advanced;

    /// <summary>
    /// Raised with the new <see cref="CurrentFrameIndex"/> when the picture changes in <see cref="Update"/>, and by each
    /// <see cref="Play()"/> once the film is back to its first picture (whatever picture it showed before), so a subscriber sees
    /// the picture a frame is drawn with in the same update. Not raised by <see cref="Stop"/>.
    /// </summary>
    public event Action<int> FrameChanged;

    public VideoSpriteComponent()
    {
    }

    public VideoSpriteComponent(VideoSpriteComponent other) : base(other)
    {
        VideoName = other.VideoName;
        Color = other.Color;
        DrawOrder = other.DrawOrder;
        SoundBus = other.SoundBus;
        Placement = other.Placement;
    }

    public override VideoSpriteComponent Clone()
    {
        return new VideoSpriteComponent(this);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        Owner.IsVisible = false;
        _spriteRendererComponent = Owner.World.Game.GetGameComponent<SpriteRendererComponent>();

        ReleaseVideo();
        CreatePlayer(Owner.World.Game.AssetContentManager, Owner.World.Game.AudioSystemComponent?.Service);
        IsBoundingBoxDirty = true;

        // A component that is already active when a game initializes it again gets no OnEnable: it registers again here.
        if (IsActiveInWorld)
        {
            RegisterBackground();
        }
    }

    // ADR-0257: a view background is registered with its world while the component is active, and only then.
    private void RegisterBackground()
    {
        if (Placement != VideoPlacement.ViewBackground || _player == null || Owner?.World == null)
        {
            return;
        }

        _backgroundWorld?.UnregisterViewBackground(this);
        _backgroundWorld = Owner.World;
        _backgroundWorld.RegisterViewBackground(this);
    }

    private void UnregisterBackground()
    {
        _backgroundWorld?.UnregisterViewBackground(this);
        _backgroundWorld = null;
    }

    /// <summary>
    /// Submits the current picture to <paramref name="renderer"/> when this film is a view background whose entity is visible in
    /// the hierarchy (ADR-0256: itself and its parents; at the drawn step for an entity drawn on a render clock, ADR-0378).
    /// Called by the world at the start of the draw of each view. Returns whether it submitted.
    /// </summary>
    internal bool TrySubmitBackground(ViewBackgroundRendererComponent renderer)
    {
        if (Owner is not { IsDrawnVisible: true })
        {
            return false;
        }

        var texture = _player?.Texture;
        if (texture == null)
        {
            return false;
        }

        renderer.Submit(texture, Color);
        return true;
    }

    /// <summary>
    /// Acquires the asset and creates the player. On a failure, whatever was acquired is released here (the loader does
    /// not detach an entity that failed) and an <see cref="InvalidDataException"/> naming the component, the field and
    /// the value is thrown.
    /// </summary>
    private void CreatePlayer(AssetContentManager assetContentManager, AudioService audio)
    {
        if (string.IsNullOrEmpty(VideoName))
        {
            throw CreateFailure("no video is named.", null);
        }

        var assetInfo = Guid.TryParse(VideoName, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Find(VideoName);
        if (assetInfo == null)
        {
            throw CreateFailure("it is not in the asset catalog.", null);
        }

        if (!string.Equals(assetInfo.AssetType, MdecVideoAssetType, StringComparison.OrdinalIgnoreCase))
        {
            throw CreateFailure($"asset '{assetInfo.Name}' ({assetInfo.Id}) is a '{assetInfo.AssetType}' asset, not a video.", null);
        }

        AssetHandle<MdecVideoAsset> handle;
        try
        {
            handle = assetContentManager.Acquire<MdecVideoAsset>(assetInfo.Id);
        }
        catch (Exception exception)
        {
            throw CreateFailure($"the asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be loaded: {exception.Message}", exception);
        }

        MdecVideoPlayer player;
        try
        {
            var graphicsDevice = assetContentManager.GraphicsDevice
                ?? throw new InvalidOperationException("the asset content manager has no graphics device.");
            // The world owns the voice of the sound, as it does the voices of its sound emitters. No audio service (a game
            // without audio) leaves the film silent.
            player = new MdecVideoPlayer(graphicsDevice, handle.Asset, audio: audio, soundBus: SoundBus, soundOwner: Owner.World);
        }
        catch (Exception exception)
        {
            handle.Dispose();
            throw CreateFailure($"the player of asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be created: {exception.Message}", exception);
        }

        if (player.IsEnded)
        {
            // The constructor does not throw when the first picture cannot be decoded: it ends the video and logs it.
            player.Dispose();
            handle.Dispose();
            throw CreateFailure($"the first picture of asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be decoded.", null);
        }

        _assetHandle = handle;
        _player = player;
        _width = handle.Asset.Width;
        _height = handle.Asset.Height;
    }

    private InvalidDataException CreateFailure(string reason, Exception innerException)
    {
        return new InvalidDataException(
            $"{nameof(VideoSpriteComponent)}: invalid 'video' '{VideoName}': {reason}", innerException);
    }

    /// <summary>Puts the film back to its first picture and starts it. Same as <c>Play(false)</c>.</summary>
    /// <exception cref="InvalidOperationException">There is no player: <see cref="InitializeWithWorld"/> did not run.</exception>
    public void Play()
    {
        Play(false);
    }

    /// <summary>
    /// Puts the film back to its first picture and starts it (ADR-0132). With <paramref name="hideWhenEnded"/>, the
    /// component hides its entity in the update where the film ends, a decode failure included, so the last picture is
    /// drawn exactly its duration. Each play sets the flag again; <see cref="Stop"/> clears it.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no player: <see cref="InitializeWithWorld"/> did not run.</exception>
    public void Play(bool hideWhenEnded)
    {
        if (_player == null)
        {
            throw new InvalidOperationException($"{nameof(VideoSpriteComponent)}: the video '{VideoName}' is not loaded; the component is not initialized in a world.");
        }

        _player.Restart();
        _isSoundPausedByTime = false;
        _isPlaying = true;
        _hideWhenEnded = hideWhenEnded;
        PlayGeneration++;

        _notifiedFrame = _player.CurrentFrameIndex;
        FrameChanged?.Invoke(_notifiedFrame);
    }

    /// <summary>
    /// Stops the film where it is, and its sound for good. The current picture stays drawn, and the entity is no longer hidden
    /// at the end. A film that a disable stopped is not started again by the next enable after this call.
    /// </summary>
    public void Stop()
    {
        _player?.StopSound();
        _isPlaying = false;
        _hideWhenEnded = false;
        _isSoundPausedByTime = false;
        _resumeOnEnable = false;
        _resumeHidesWhenEnded = false;
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        RegisterBackground();

        if (!_resumeOnEnable)
        {
            return;
        }

        var hideWhenEnded = _resumeHidesWhenEnded;
        _resumeOnEnable = false;
        _resumeHidesWhenEnded = false;
        if (_player == null)
        {
            return;
        }

        // The film starts again from its first picture. It is the same play, not a new one: PlayGeneration does not change,
        // so a cutscene action that still waits for the film (a disable and an enable within one frame) keeps its claim.
        _player.Restart();
        _isPlaying = true;
        _hideWhenEnded = hideWhenEnded;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        UnregisterBackground();

        // ADR-0257: the film stops where it is; whether it comes back is decided by what it was doing now. A cutscene action
        // that waits for the film (PlayVideoSprite) sees it stop and ends like it does at the end of the film.
        if (_isPlaying)
        {
            _resumeOnEnable = true;
            _resumeHidesWhenEnded = _hideWhenEnded;
            _isPlaying = false;
            _hideWhenEnded = false;
        }

        // The film's voice (a video with an audio section) is not paced any more once Update stops advancing the player:
        // stop it now, whether the film was playing or not, instead of letting the queued second play out. OnEnable's
        // Restart starts it again with the picture.
        _player?.StopSound();
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (!_isPlaying || _player == null)
        {
            return;
        }

        if (!(elapsedTime > 0.0f))
        {
            // A world paused by its time scale: the sound waits with the picture, and goes on at the first positive time.
            if (!_isSoundPausedByTime)
            {
                _isSoundPausedByTime = true;
                _player.PauseSound();
            }

            return;
        }

        if (_isSoundPausedByTime)
        {
            _isSoundPausedByTime = false;
            _player.ResumeSound();
        }

        _player.Advance(new TimeSpan((long)Math.Round(elapsedTime * (double)TimeSpan.TicksPerSecond)));

        var frameIndex = _player.CurrentFrameIndex;
        if (frameIndex != _notifiedFrame)
        {
            _notifiedFrame = frameIndex;
            FrameChanged?.Invoke(frameIndex);
        }

        Advanced?.Invoke();

        if (_player.IsEnded)
        {
            _isPlaying = false;
            if (_hideWhenEnded)
            {
                _hideWhenEnded = false;
                Owner.IsVisible = false;
            }
        }
    }

    // Draw does not draw the children, so the shadow walk does not visit them either.
    internal override void SubmitShadowCasters()
    {
    }

    public override void Draw(float elapsedTime)
    {
        if (Placement == VideoPlacement.ViewBackground || _player == null || _spriteRendererComponent == null)
        {
            return;
        }

        var texture = _player.Texture;
        if (texture == null)
        {
            return;
        }

        var position = Position;
        var scale = Scale;
        // A scale negative on one axis reverses the winding of the quad (ADR-0457).
        _spriteRendererComponent.SubmissionTwoSided = scale.X * scale.Y < 0f;
        try
        {
            if (DrawOrder != 0)
            {
                _spriteRendererComponent.DrawSprite(texture, texture.Bounds, new Point(texture.Width / 2, texture.Height / 2),
                    new Vector2(position.X, position.Y), 0.0f, new Vector2(scale.X, scale.Y), Color, position.Z,
                    SpriteEffects.None, ignoresDepth: true, DrawOrder);
                return;
            }

            _spriteRendererComponent.DrawSprite(texture, texture.Bounds, new Point(texture.Width / 2, texture.Height / 2),
                new Vector2(position.X, position.Y), 0.0f, new Vector2(scale.X, scale.Y), Color, position.Z,
                SpriteEffects.None, ignoresDepth: true);
        }
        finally
        {
            _spriteRendererComponent.SubmissionTwoSided = false;
        }
    }

    public override BoundingBox GetBoundingBox()
    {
        if (_player == null)
        {
            return base.GetBoundingBox();
        }

        return new BoundingBox(new Vector3(-_width / 2f, -_height / 2f, 0f), new Vector3(_width / 2f, _height / 2f, 0.1f))
            .Transform(WorldMatrixWithScale);
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var videoToken = element["video"];
        if (videoToken == null || videoToken.Type != JTokenType.String || string.IsNullOrWhiteSpace(videoToken.Value<string>()))
        {
            throw new InvalidDataException(
                $"{nameof(VideoSpriteComponent)}: invalid 'video' {videoToken?.ToString(Newtonsoft.Json.Formatting.None) ?? "(missing)"}: expected the name or the id of a video asset.");
        }

        VideoName = videoToken.Value<string>();
        Color = element.ContainsKey("color") ? ReadColor(element["color"]) : Color.White;
        DrawOrder = element.ContainsKey("draw_order") ? ReadDrawOrder(element["draw_order"]) : 0;
        SoundBus = element.ContainsKey("sound_bus") ? ReadSoundBus(element["sound_bus"]) : AudioBusNames.Music;
        Placement = element.ContainsKey("placement") ? ReadPlacement(element["placement"]) : VideoPlacement.Sprite;
    }

    internal const string SpritePlacementName = "sprite";
    internal const string ViewBackgroundPlacementName = "view_background";

    /// <summary>The JSON name of <paramref name="placement"/>.</summary>
    internal static string GetPlacementName(VideoPlacement placement)
    {
        return placement == VideoPlacement.ViewBackground ? ViewBackgroundPlacementName : SpritePlacementName;
    }

    private static VideoPlacement ReadPlacement(JToken token)
    {
        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            if (name == SpritePlacementName)
            {
                return VideoPlacement.Sprite;
            }

            if (name == ViewBackgroundPlacementName)
            {
                return VideoPlacement.ViewBackground;
            }
        }

        throw new InvalidDataException(
            $"{nameof(VideoSpriteComponent)}: invalid 'placement' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected \"{SpritePlacementName}\" or \"{ViewBackgroundPlacementName}\".");
    }

    private static string ReadSoundBus(JToken token)
    {
        if (token.Type == JTokenType.String && !string.IsNullOrWhiteSpace(token.Value<string>()))
        {
            return token.Value<string>();
        }

        throw new InvalidDataException(
            $"{nameof(VideoSpriteComponent)}: invalid 'sound_bus' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected the name of an audio bus.");
    }

    private static int ReadDrawOrder(JToken token)
    {
        // An integer outside the Int64 range is held as a BigInteger: it falls through to the error below.
        if (token is JValue { Type: JTokenType.Integer, Value: long value } && value is >= int.MinValue and <= int.MaxValue)
        {
            return (int)value;
        }

        throw new InvalidDataException(
            $"{nameof(VideoSpriteComponent)}: invalid 'draw_order' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON integer.");
    }

    private static Color ReadColor(JToken token)
    {
        if (token is not JObject node
            || !TryReadChannel(node, "r", out var r) || !TryReadChannel(node, "g", out var g)
            || !TryReadChannel(node, "b", out var b) || !TryReadChannel(node, "a", out var a))
        {
            throw new InvalidDataException(
                $"{nameof(VideoSpriteComponent)}: invalid 'color' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected an object with the integer keys r, g, b, a, each from 0 to 255.");
        }

        return new Color(r, g, b, a);
    }

    private static bool TryReadChannel(JObject node, string key, out byte value)
    {
        value = 0;
        if (!node.TryGetValue(key, out var token) || token.Type != JTokenType.Integer)
        {
            return false;
        }

        var channel = token.Value<long>();
        if (channel is < 0 or > 255)
        {
            return false;
        }

        value = (byte)channel;
        return true;
    }

    public override void Detach()
    {
        ReleaseVideo();
        base.Detach();
    }

    /// <summary>Releases the player and the asset hold. Safe to call more than once.</summary>
    public void Dispose()
    {
        ReleaseVideo();
    }

    private void ReleaseVideo()
    {
        UnregisterBackground();
        _notifiedFrame = -1;
        _isPlaying = false;
        _isSoundPausedByTime = false;
        _resumeOnEnable = false;
        _resumeHidesWhenEnded = false;
        _player?.Dispose();
        _player = null;
        _assetHandle?.Dispose();
        _assetHandle = null;
    }
}
