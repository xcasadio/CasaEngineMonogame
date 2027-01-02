namespace CasaEngine.Framework.Configuration;

public static class Constants
{
    public static class FileNameExtensions
    {
        //world
        public const string Entity = ".entity";
        public const string World = ".world";
        public const string PlayerStartupSettings = ".gameMode";
        public const string GameplayMode = ".gameplayMode";
        public const string ButtonsMapping = ".buttonsMapping";

        //asset
        public const string Texture = ".texture";
        public const string Sprite = ".sprite";
        public const string Animation2d = ".anim2d";
        public const string TileMap = ".tileMap";
        public const string TileSet = ".tileset";
        /// <summary>A UI screen: a JSON envelope naming the XAML file that declares its control tree.
        /// See ADR-0035.</summary>
        public const string UIScreen = ".uiscreen";

        /// <summary>Legacy screen format from an older widget toolkit -- an entity envelope plus a flat list
        /// of absolutely positioned widgets. Nothing reads it; a UI screen is <see cref="UIScreen"/>.</summary>
        public const string Screen = ".screen";
        public const string Model = ".model";
        public const string StaticModel = ".staticModel";
        public const string Skeleton = ".skeleton";
        public const string SkeletonAnimation = ".skeletonAnim";
        public const string RetargetProfile = ".retargetProfile";
        public const string Material = ".material";
        public const string MaterialDefinition = ".matdef";
        public const string MaterialGraph = ".materialgraph";
        public const string Environment = ".environment";
        public const string Shader = ".shader";
        public const string Particle = ".particle";
        /// <summary>A visual effect: timed elements (meshes, particles, bound meshes) with keyed property tracks. See ADR-0351.</summary>
        public const string VisualEffect = ".vfx";
        /// <summary>The texture flipbooks shared by skinned meshes. See ADR-0649.</summary>
        public const string TextureFlipbooks = ".textureFlipbooks";
        public const string Cutscene = ".cutscene";
        public const string Dialogue = ".dialogue";
        public const string Sound = ".sound";
        public const string AudioMixer = ".audioMixer";
        /// <summary>A video container of MDEC frames. See ADR-0128.</summary>
        public const string MdecVideo = ".mdecvideo";
        /// <summary>A track of camera poses, one per frame of a video. See ADR-0266.</summary>
        public const string CameraTrack = ".cameratrack";
        /// <summary>A collision triangle mesh, binary: the walking surface of a field. See ADR-0166 and ADR-0282.</summary>
        public const string CollisionMesh = ".collisionMesh";
        /// <summary>A 3D curve through control points, with its free data. See ADR-0404.</summary>
        public const string Spline = ".spline";

        //project
        public const string Project = ".json";
        /// <summary>The manifest of a project plugin. See ADR-0406.</summary>
        public const string Plugin = ".casaplugin";
    }
}