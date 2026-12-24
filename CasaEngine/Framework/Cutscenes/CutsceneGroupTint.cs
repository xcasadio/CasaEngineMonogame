using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The tint a play gives to one render group (ADR-0404 D7), shared by its <c>TintGroup</c> actions: it lives until the play ends.
/// The colour and the amount each belong to the last action that gave them; an older action does not write them any more.
/// </summary>
internal sealed class CutsceneGroupTint
{
    private readonly RenderGroupSystem _groups;
    private int _lastOwner;
    private int _colorOwner;
    private int _amountOwner;

    public CutsceneGroupTint(RenderGroupSystem groups, string group, RenderGroupTintHandle handle, Vector3 color)
    {
        _groups = groups;
        Group = group;
        Handle = handle;
        Color = color;
    }

    public string Group { get; }

    /// <summary>The contribution of the play to the group.</summary>
    public RenderGroupTintHandle Handle { get; }

    /// <summary>The colour the play reached.</summary>
    public Vector3 Color { get; private set; }

    /// <summary>The amount the play reached.</summary>
    public float Amount { get; private set; }

    /// <summary>An action starts: it takes the properties it gives. Returns what names it in <see cref="Write"/>.</summary>
    public int Take(bool color, bool amount)
    {
        int owner = ++_lastOwner;
        if (color)
        {
            _colorOwner = owner;
        }

        if (amount)
        {
            _amountOwner = owner;
        }

        return owner;
    }

    /// <summary>Writes the properties that still belong to the action <paramref name="owner"/>.</summary>
    public void Write(int owner, Vector3 color, float amount)
    {
        if (_colorOwner == owner)
        {
            Color = color;
        }

        if (_amountOwner == owner)
        {
            Amount = amount;
        }

        _groups.SetTint(Handle, Color, Amount);
    }
}
