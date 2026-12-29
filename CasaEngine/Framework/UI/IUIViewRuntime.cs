using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Runtime UI hosted by one render view.
/// Implementations may wrap MGUI, XAML, or another UI runtime.
/// </summary>
public interface IUIViewRuntime : IDisposable
{
    /// <summary>Updates the runtime for the current frame.</summary>
    void Update(GameTime gameTime);

    /// <summary>Draws the runtime into the currently active surface.</summary>
    void Draw();

    /// <summary>
    /// Draws the runtime into the currently active surface, over the view <paramref name="frame"/> describes. What the runtime
    /// places on the world needs its camera (ADR-0435). By default the same as <see cref="Draw()"/>.
    /// </summary>
    void Draw(in RenderFrame frame) => Draw();

    /// <summary>True when the pointer currently targets an interactive UI element.</summary>
    bool IsPointerOverUI { get; }

    /// <summary>True when the UI runtime is actively holding a pointer interaction across frames.</summary>
    bool IsPointerCaptured { get; }

    /// <summary>True when keyboard input is currently captured by the UI runtime.</summary>
    bool IsKeyboardCaptured { get; }

    /// <summary>Aggregated UI routing state consumed by the engine input router.</summary>
    UIViewInputState InputState { get; }

    /// <summary>
    /// True when the hosted UI is modal and should block lower-priority engine consumers.
    /// The engine input router gives this state priority over capture, pointer hover and keyboard focus.
    /// </summary>
    bool HasModalInput { get; }

    /// <summary>
    /// True while the hosted UI keeps the player of this view from reading the devices, without taking them from the rest of the
    /// engine (ADR-0569). Read by <see cref="CasaEngine.Framework.Input.PlayerInput"/>. False by default.
    /// </summary>
    bool BlocksPlayer => false;

    /// <summary>Latest per-view UI metrics computed by the host runtime.</summary>
    UIViewMetrics Metrics { get; }

    /// <summary>Refreshes per-view UI metrics such as scale and safe area.</summary>
    void UpdateMetrics(UIViewMetrics metrics);

    /// <summary>Pushes a screen into the hosted UI stack when supported.</summary>
    void PushScreen(IUIScreen screen);

    /// <summary>Pops the topmost screen from the hosted UI stack when supported.</summary>
    IUIScreen PopScreen();

    /// <summary>Removes the given screen from the hosted UI stack when supported.</summary>
    void RemoveScreen(IUIScreen screen);
}