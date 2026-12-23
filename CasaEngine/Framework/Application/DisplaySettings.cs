namespace CasaEngine.Framework.Application;

public readonly struct DisplaySettings
{
    public int Width { get; }

    public int Height { get; }

    public bool IsFullScreen { get; }

    public bool IsVSyncEnabled { get; }

    /// <summary>
    /// The update and draw rate (ADR-0349); null when the settings were built without one, and then applying them leaves the
    /// rate of the game as it is. <c>CasaEngineGame.GetDisplaySettings</c> always gives it.
    /// </summary>
    public DisplayRateSettings? Rate { get; }

    public DisplaySettings(int width, int height, bool isFullScreen, bool isVSyncEnabled)
        : this(width, height, isFullScreen, isVSyncEnabled, null)
    {
    }

    public DisplaySettings(int width, int height, bool isFullScreen, bool isVSyncEnabled, DisplayRateSettings? rate)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Width = width;
        Height = height;
        IsFullScreen = isFullScreen;
        IsVSyncEnabled = isVSyncEnabled;
        Rate = rate;
    }

    /// <summary>The same settings with vertical sync on or off.</summary>
    public DisplaySettings WithVSync(bool isVSyncEnabled) => new(Width, Height, IsFullScreen, isVSyncEnabled, Rate);

    /// <summary>The same settings with another update and draw rate.</summary>
    public DisplaySettings WithRate(DisplayRateSettings rate) => new(Width, Height, IsFullScreen, IsVSyncEnabled, rate);
}
