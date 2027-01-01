#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Cutscenes;

/// <summary>
/// The keys of one movement action as handles of the preview (ADR-0638): handle <c>index</c> is the key of that index and of
/// <see cref="KeyKind"/>.
/// </summary>
internal interface ICutsceneMovementContent : IViewportHandleContent
{
    CutsceneActionData Action { get; }

    CutsceneMovementKeyKind KeyKind { get; }

    /// <summary>Reads the action again after a change of the document.</summary>
    void Reload();

    /// <summary>The places of the entity at regular times.</summary>
    void CollectMarks(List<Vector3> marks);
}
