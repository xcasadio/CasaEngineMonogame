using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The image each texture flipbook of a skinned mesh holds, kept at the two last committed steps of a render clock, so that a
/// change is drawn with its step like the pose and the material values (ADR-0610). The sequences keep their own rate. Allocates
/// only when the list of flipbooks of the mesh is replaced.
/// </summary>
internal sealed class SteppedFlipbookImages
{
    private int[] _previous = [];
    private int[] _current = [];
    private int _version = -1;

    /// <summary>Starts from the images the mesh holds now, for both steps.</summary>
    public void Reset(SkinnedMeshComponent mesh)
    {
        Capture(mesh);
        Cut();
    }

    /// <summary>The last captured step becomes the step before.</summary>
    public void Advance() => Array.Copy(_current, _previous, _current.Length);

    /// <summary>Takes the images of the step. A new list of flipbooks has no past: both steps take it.</summary>
    public void Capture(SkinnedMeshComponent mesh)
    {
        bool replaced = _version != mesh.TextureFlipbookListVersion;
        if (replaced)
        {
            _version = mesh.TextureFlipbookListVersion;
            _previous = new int[mesh.TextureFlipbooks.Count];
            _current = new int[mesh.TextureFlipbooks.Count];
        }

        mesh.CopyHeldTextureFlipbookImages(_current);
        if (replaced)
        {
            Cut();
        }
    }

    /// <summary>The step is drawn from its start: the step before takes the last one.</summary>
    public void Cut() => Array.Copy(_current, _previous, _current.Length);

    /// <summary>The images of the step before or of the last one; null when the list was replaced since the capture.</summary>
    public int[] Drawn(SkinnedMeshComponent mesh, bool lastStep)
        => _version != mesh.TextureFlipbookListVersion ? null : lastStep ? _current : _previous;
}
