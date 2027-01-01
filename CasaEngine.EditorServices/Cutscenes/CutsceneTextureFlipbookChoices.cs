#nullable enable

using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// What the <see cref="CutsceneActionPropertySemantic.TextureFlipbook"/> and
/// <see cref="CutsceneActionPropertySemantic.TextureFlipbookImage"/> properties can name in the preview world (ADR-0648): the
/// flipbooks of the mesh <c>PlayClip</c> would use on the entity of the action, and the images of the flipbook it names.
/// </summary>
public static class CutsceneTextureFlipbookChoices
{
    /// <summary>Adds the names <paramref name="property"/> of <paramref name="action"/> can take; nothing without a preview target.</summary>
    public static void Collect(
        World? world,
        CutscenePreviewBinding binding,
        CutsceneActionData action,
        CutsceneActionProperty property,
        List<string> names)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(names);
        if (world == null || action is not SetTextureFlipbookCutsceneActionData flipbookAction)
        {
            return;
        }

        Entity? entity = CutsceneJointChoices.ResolveEntity(world, binding, flipbookAction.EntityName);
        SkinnedMeshComponent? mesh = entity?.RootComponent as SkinnedMeshComponent ?? entity?.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            return;
        }

        if (property.Semantic == CutsceneActionPropertySemantic.TextureFlipbook)
        {
            for (int index = 0; index < mesh.TextureFlipbooks.Count; index++)
            {
                names.Add(mesh.TextureFlipbooks[index].TextureName);
            }
        }
        else if (property.Semantic == CutsceneActionPropertySemantic.TextureFlipbookImage)
        {
            int flipbook = mesh.FindTextureFlipbook(flipbookAction.Texture);
            if (flipbook >= 0)
            {
                foreach (TextureFlipbookImage image in mesh.TextureFlipbooks[flipbook].Images)
                {
                    names.Add(image.Name);
                }
            }
        }
    }
}
