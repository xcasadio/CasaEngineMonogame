using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

internal static class AnimationAuthoringJsonWriter
{
    public static JObject SaveVector3(Vector3 value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };
    }

    public static JObject SaveQuaternion(Quaternion value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
            ["w"] = value.W,
        };
    }

    public static JObject SaveBoneTransform(BoneTransform value)
    {
        return new JObject
        {
            ["translation"] = SaveVector3(value.Translation),
            ["rotation"] = SaveQuaternion(value.Rotation),
            ["scale"] = SaveVector3(value.Scale),
        };
    }

    public static JObject SaveMatrix(Matrix value)
    {
        return new JObject
        {
            ["m11"] = value.M11,
            ["m12"] = value.M12,
            ["m13"] = value.M13,
            ["m14"] = value.M14,
            ["m21"] = value.M21,
            ["m22"] = value.M22,
            ["m23"] = value.M23,
            ["m24"] = value.M24,
            ["m31"] = value.M31,
            ["m32"] = value.M32,
            ["m33"] = value.M33,
            ["m34"] = value.M34,
            ["m41"] = value.M41,
            ["m42"] = value.M42,
            ["m43"] = value.M43,
            ["m44"] = value.M44,
        };
    }
}
