using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

internal static class AnimationAuthoringJsonSerialization
{
    public static BoneTransform LoadBoneTransform(JToken token, AnimationAssetWarnings warnings)
    {
        if (token is not JObject node)
        {
            warnings.Add("missing 'local_bind_transform' (default used)");
            return BoneTransform.Identity;
        }

        var translation = warnings.Read(node, "translation", "local_bind_transform.translation") is { } translationToken
            ? translationToken.GetVector3()
            : Vector3.Zero;
        var rotation = warnings.Read(node, "rotation", "local_bind_transform.rotation") is { } rotationToken
            ? rotationToken.GetQuaternion()
            : Quaternion.Identity;
        var scale = warnings.Read(node, "scale", "local_bind_transform.scale") is { } scaleToken
            ? scaleToken.GetVector3()
            : Vector3.One;

        return new BoneTransform(translation, rotation, scale);
    }

    public static Matrix LoadMatrix(JToken token, AnimationAssetWarnings warnings)
    {
        if (token is not JObject node)
        {
            warnings.Add("missing 'inverse_bind_matrix' (default used)");
            return Matrix.Identity;
        }

        if (node.Count < 16)
        {
            warnings.Add("missing elements of 'inverse_bind_matrix' (default used)");
        }

        var matrix = Matrix.Identity;
        matrix.M11 = node["m11"]?.GetSingle() ?? Matrix.Identity.M11;
        matrix.M12 = node["m12"]?.GetSingle() ?? Matrix.Identity.M12;
        matrix.M13 = node["m13"]?.GetSingle() ?? Matrix.Identity.M13;
        matrix.M14 = node["m14"]?.GetSingle() ?? Matrix.Identity.M14;
        matrix.M21 = node["m21"]?.GetSingle() ?? Matrix.Identity.M21;
        matrix.M22 = node["m22"]?.GetSingle() ?? Matrix.Identity.M22;
        matrix.M23 = node["m23"]?.GetSingle() ?? Matrix.Identity.M23;
        matrix.M24 = node["m24"]?.GetSingle() ?? Matrix.Identity.M24;
        matrix.M31 = node["m31"]?.GetSingle() ?? Matrix.Identity.M31;
        matrix.M32 = node["m32"]?.GetSingle() ?? Matrix.Identity.M32;
        matrix.M33 = node["m33"]?.GetSingle() ?? Matrix.Identity.M33;
        matrix.M34 = node["m34"]?.GetSingle() ?? Matrix.Identity.M34;
        matrix.M41 = node["m41"]?.GetSingle() ?? Matrix.Identity.M41;
        matrix.M42 = node["m42"]?.GetSingle() ?? Matrix.Identity.M42;
        matrix.M43 = node["m43"]?.GetSingle() ?? Matrix.Identity.M43;
        matrix.M44 = node["m44"]?.GetSingle() ?? Matrix.Identity.M44;
        return matrix;
    }
}