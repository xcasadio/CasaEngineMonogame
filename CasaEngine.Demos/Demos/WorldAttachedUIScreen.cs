using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Easing;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The screen of <see cref="WorldAttachedUIDemo"/>, pushed once on each view: its tree is in <c>Content/Screens/world-attached-ui.xaml</c>
/// and the placement of its attached elements in <c>world-attached-ui.uiscreen</c> (ADR-0399). What stays here is what each element
/// follows, and the texts used in turn.
/// </summary>
internal sealed class WorldAttachedUIScreen : XamlUIScreenBase
{
    private const string AssetName = "world-attached-ui";
    private const int RisingTextCount = 3;
    private const double RiseSeconds = 1.2;
    private const float RisePixels = 60f;

    private readonly RisingText[] _risingTexts = new RisingText[RisingTextCount];

    public override UILayer Layer => UILayer.HUD;
    public override bool IsModal => false;

    public WorldAttachedUIScreen(AssetContentManager assetContentManager)
        : base(assetContentManager, AssetName)
    {
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        // An attached element shows inside its window only, so the window takes the whole view. fill_view of the envelope does it
        // for a DataDrivenScreen and for the preview of the editor; a screen with its own class does it here.
        window.MinWidth = null;
        window.MinHeight = null;
        window.MaxWidth = null;
        window.MaxHeight = null;
        OnScreenBoundsChanged(window.Desktop.ValidScreenBounds);

        for (int i = 0; i < _risingTexts.Length; i++)
        {
            _risingTexts[i] = new RisingText(this, "rise" + i, FindControl<MGTextBlock>("riseText" + i));
        }
    }

    protected override void OnScreenBoundsChanged(Rectangle bounds)
    {
        Window.Left = bounds.X;
        Window.Top = bounds.Y;
        Window.WindowWidth = bounds.Width;
        Window.WindowHeight = bounds.Height;
        Window.ValidateWindowSizeAndPosition();
    }

    public void ShowPost(Vector3 position) => AttachToWorld("post", UIWorldAnchor.AtPoint(position));

    public void ShowBox(Entity box, Vector3 offset) => AttachToWorld("box", UIWorldAnchor.Follow(box, offset));

    public void ShowBone(Entity character, string boneName) => AttachToWorld("head", UIWorldAnchor.FollowBone(character, boneName));

    /// <summary>Shows a value that rises from a point, with the first text that is free; none is shown when they are all in use.</summary>
    public void ShowRisingText(string text, Vector3 position)
    {
        foreach (var risingText in _risingTexts)
        {
            if (!risingText.IsInUse)
            {
                risingText.Show(text, position);
                return;
            }
        }
    }

    /// <summary>
    /// One of the texts used in turn: the attachment places <c>elementName</c>, and an animation of MGUI, in seconds, moves the text
    /// inside it. The animation is built once and started again.
    /// </summary>
    private sealed class RisingText
    {
        private readonly WorldAttachedUIScreen _screen;
        private readonly string _elementName;
        private readonly MGTextBlock _text;
        private readonly UIAnimation _rise;
        private UIWorldAttachment _attachment;

        public RisingText(WorldAttachedUIScreen screen, string elementName, MGTextBlock text)
        {
            _screen = screen;
            _elementName = elementName;
            _text = text;
            _rise = text.Animate("RenderTransform.Translation", Vector2.Zero, new Vector2(0f, -RisePixels), RiseSeconds)
                .Ease(UIEasing.QuadOut)
                .Build();
            _rise.Completed += (_, _) => _attachment.Detach();
        }

        public bool IsInUse => _attachment.IsAttached;

        public void Show(string text, Vector3 position)
        {
            _text.Text = text;
            _attachment = _screen.AttachToWorld(_elementName, UIWorldAnchor.AtPoint(position));
            _text.Animations.Start(_rise);
        }
    }
}
