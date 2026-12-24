namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The rules of the roles of a cutscene (ADR-0302): an asset declares role names, and an action targets one with
/// <c>$name</c> in its <c>entity</c> field. A name without the prefix stays an entity name.
/// </summary>
public static class CutsceneRoles
{
    /// <summary>The first character of an <c>entity</c> value that targets a role.</summary>
    public const char ReferencePrefix = '$';

    /// <summary>True when the <c>entity</c> value targets a role, whether or not the role is declared.</summary>
    public static bool IsRoleReference(string entity)
        => !string.IsNullOrEmpty(entity) && entity[0] == ReferencePrefix;

    /// <summary>The role name of a <c>$name</c> reference: everything after the prefix.</summary>
    public static string GetRoleName(string roleReference)
    {
        ArgumentNullException.ThrowIfNull(roleReference);
        if (!IsRoleReference(roleReference))
        {
            throw new ArgumentException($"'{roleReference}' is not a role reference: it does not start with '{ReferencePrefix}'.", nameof(roleReference));
        }

        return roleReference.Substring(1);
    }

    /// <summary>The <c>entity</c> value that targets the role.</summary>
    public static string ToReference(string roleName)
    {
        ArgumentNullException.ThrowIfNull(roleName);
        return ReferencePrefix + roleName;
    }

    /// <summary>A role name is not empty and made of ASCII letters, digits, <c>-</c> and <c>_</c>.</summary>
    public static bool IsValidName(string roleName)
    {
        if (string.IsNullOrEmpty(roleName))
        {
            return false;
        }

        for (int index = 0; index < roleName.Length; index++)
        {
            char character = roleName[index];
            if (!char.IsAsciiLetterOrDigit(character) && character != '-' && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The <c>entity</c> value of the action, or null when the action has no such field (or when the file left it out).
    /// </summary>
    public static string GetEntityReference(CutsceneActionData action)
    {
        return action switch
        {
            MoveToCutsceneActionData moveTo => moveTo.EntityName,
            NavigateToCutsceneActionData navigateTo => navigateTo.EntityName,
            ShowSpriteCutsceneActionData showSprite => showSprite.EntityName,
            HideSpriteCutsceneActionData hideSprite => hideSprite.EntityName,
            PlayVideoSpriteCutsceneActionData playVideoSprite => playVideoSprite.EntityName,
            StartVideoSpriteCutsceneActionData startVideoSprite => startVideoSprite.EntityName,
            PlayCameraTrackCutsceneActionData playCameraTrack => playCameraTrack.EntityName,
            StartCameraTrackCutsceneActionData startCameraTrack => startCameraTrack.EntityName,
            MoveSpriteCutsceneActionData moveSprite => moveSprite.EntityName,
            TintSpriteCutsceneActionData tintSprite => tintSprite.EntityName,
            PlayClipCutsceneActionData playClip => playClip.EntityName,
            PlaySpriteAnimationCutsceneActionData playSpriteAnimation => playSpriteAnimation.EntityName,
            FaceEntityCutsceneActionData faceEntity => faceEntity.EntityName,
            MoveRelativeCutsceneActionData moveRelative => moveRelative.EntityName,
            MoveByCutsceneActionData moveBy => moveBy.EntityName,
            PlayTransformTrackCutsceneActionData playTransformTrack => playTransformTrack.EntityName,
            RestoreTransformCutsceneActionData restoreTransform => restoreTransform.EntityName,
            SetVisibleCutsceneActionData setVisible => setVisible.EntityName,
            FadeEntityCutsceneActionData fadeEntity => fadeEntity.EntityName,
            AnimateTransformCutsceneActionData animateTransform => animateTransform.EntityName,
            CameraShakeCutsceneActionData cameraShake => cameraShake.EntityName,
            CameraShotCutsceneActionData cameraShot => cameraShot.EntityName,
            PlayEffectCutsceneActionData playEffect => playEffect.EntityName,
            PlaySoundCutsceneActionData playSound => playSound.EntityName,
            _ => null,
        };
    }

    /// <summary>
    /// The <c>toward</c> value of the action, a second entity field that targets a role the same way, or null when the action
    /// has no such field (or when the file left it out).
    /// </summary>
    public static string GetTowardReference(CutsceneActionData action)
    {
        return action switch
        {
            FaceEntityCutsceneActionData faceEntity => faceEntity.TowardName,
            MoveRelativeCutsceneActionData moveRelative => moveRelative.TowardName,
            _ => null,
        };
    }

    /// <summary>
    /// The <c>follow</c> value of the action, a third entity field that targets a role the same way (ADR-0347), or null when the
    /// action has no such field (or when the file left it out).
    /// </summary>
    public static string GetFollowReference(CutsceneActionData action)
    {
        return action switch
        {
            PlayCameraTrackCutsceneActionData playCameraTrack => playCameraTrack.FollowName,
            _ => null,
        };
    }

    /// <summary>
    /// The <c>relative_to</c> value of the action, an entity field that targets a role the same way (ADR-0478), or null when the
    /// action has no such field (or when the file left it out).
    /// </summary>
    public static string GetRelativeToReference(CutsceneActionData action)
        => (action as PlayTransformTrackCutsceneActionData)?.RelativeToName;
}
