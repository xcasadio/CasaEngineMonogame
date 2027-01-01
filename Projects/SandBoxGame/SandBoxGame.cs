using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace SandBoxGame
{
    public class SandBoxGame : CasaEngineGame
    {
        private Entity _boxEntity;

        protected override void Initialize()
        {
            base.Initialize();

            //IsMouseVisible = true;

            //GameManager.SpriteRendererComponent.IsDrawCollisionsEnabled = true;
            //GameManager.SpriteRendererComponent.IsDrawSpriteOriginEnabled = true;

            //PhysicsDebugViewRendererComponent.DisplayPhysics = false;
        }

        protected override void LoadContent()
        {
            var world = new World();
            GameManager.SetWorldToLoad(world);

            //============ Camera ===============
            var entity = new Entity(); // { Name = "camera" };
            var camera = new PerspectiveCameraComponent();
            entity.AddComponent(camera);
            var orbit = new OrbitCameraComponent();
            entity.AddComponent(orbit);
            entity.SetGameplayProxy(new ScriptArcBallCamera());
            world.AddEntity(entity);

            //============ Box ===============
            _boxEntity = new Entity(); // { Name = "box" };
            var meshComponent = new StaticModelComponent();
            _boxEntity.RootComponent = meshComponent;
            _boxEntity.RootComponent.Position = Vector3.Up * 0.5f;
            meshComponent.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive());
            meshComponent.StaticModel.Meshes[0].Initialize(GraphicsDevice);
            meshComponent.StaticModel.Meshes[0].Texture = new Texture(Texture2D.FromFile(GraphicsDevice, @"Content\checkboard.png"));

            world.AddEntity(_boxEntity);

            base.LoadContent();

            // The engine loads the content of the world it was asked to load, at its first update.
            orbit.SetCamera(Vector3.Backward * 10 + Vector3.Up * 10, Vector3.Zero);
        }

        protected override void Update(GameTime gameTime)
        {
            if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || Keyboard.GetState().IsKeyDown(Keys.Escape))
            {
                Exit();
            }

            base.Update(gameTime);
        }
    }
}
