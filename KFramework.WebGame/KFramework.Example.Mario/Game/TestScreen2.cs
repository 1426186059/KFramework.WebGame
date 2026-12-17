using KFramework.MonoGameExtend;

namespace KFramework.Example.Mario
{
    internal class TestScreen2 : KUIBase
    {
        private ContentManager contentManager;

        KTransform _root;
        KTransform _child;
        KCamera _camera;
        Texture2D _texture;

        KTransform playerTransform;
        KSpriteInfo _sprite;

        // 共享材质：与关卡一致，复用同一实例以触发 GraphicsDevice.ApplyMaterial 的跨帧短路，并避免每帧分配 Material。
        private static readonly Material s_screenMaterial = new Material
        {
            Blend = BlendState.NonPremultiplied,
            DepthStencil = DepthStencilState.None,
            Rasterizer = RasterizerState.CullNone,
        };

        private static readonly BatchParam s_screenBatchParam = new BatchParam
        {
            sortMode = SpriteSortMode.Deferred,
            Sampler = SamplerState.PointClamp,
        };

        public TestScreen2()
        {
            _root = new KTransform();
            _root.LocalPosition = new Vector2(0, 0);

            _child = new KTransform();
            _child.Parent = _root;
            _child.LocalPosition = new Vector2(100, 0);
            _child.LocalScale = new Vector2(2, 2);

            _camera = new KCamera();
            _camera.LocalScale = new Vector2(1f, 1f);  // 初始缩放
            //_camera.scr = new Vector2(
            //  Game2.Instance.graphicsDeviceManager.PreferredBackBufferWidth / 2f,
            //    Game2.Instance.graphicsDeviceManager.PreferredBackBufferHeight / 2f);

            playerTransform = new KTransform();
            playerTransform.LocalPosition = new Vector2(400, 300);
        }

        private SpriteSheet _spriteSheet;
        public override void Init()
        {
            if (contentManager == null)
            {
                contentManager = ContentManager.Default;
            }

            // 异步加载：先加载 atlas Bundle，再从其中取出 SpriteSheet（KUIBase.Init 为同步，这里 fire-and-forget）
            _ = LoadSheetAsync();
        }

        private async Task LoadSheetAsync()
        {
            try
            {
                await contentManager.LoadBundleAsync("MyRes/Atlas").ConfigureAwait(false);
                var atlasBundle = contentManager.GetBundle("MyRes/Atlas")!;
                SpriteSheetLoader mLoader = new SpriteSheetLoader(atlasBundle);
                _spriteSheet = await mLoader.LoadAsync("MyRes/Atlas/characters.atlas");
                _sprite = _spriteSheet.Sprite("characters_256");
                _texture = _sprite.Texture;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[TestScreen2] 图集加载失败：{ex}");
            }
        }

        public override void Update()
        {
            _camera.Follow(playerTransform);  // 跟随玩家

            // 鼠标滚轮缩放，增量由输入系统统一维护
            int scrollDelta = KInputMgr.ScrollDelta;

            // 用增量来缩放
            if (scrollDelta != 0)
            {
                float zoomSpeed = 0.001f;
                float newZoom = _camera.LocalScale.X + scrollDelta * zoomSpeed;

                // 限制缩放范围，防止缩到 0 或负数
                newZoom = MathHelper.Clamp(newZoom, 0.1f, 5f);

                _camera.LocalScale = new Vector2(newZoom, newZoom);
            }
        }

        public override void Draw()
        {
            KSceneMgr.Game.GraphicsDevice.Clear(Color.CornflowerBlue);
            var _spriteBatch = KSceneMgr.SpriteBatch;

            // 关键：传入 World_To_Camera_Projection_Matrix（视图 + 正交投影），SpriteBatch 自动处理所有世界→屏幕转换；复用共享材质以触发去重。
            s_screenBatchParam.WorldToCameraMatrix = _camera.World_To_Camera_Projection_Matrix;
            s_screenMaterial.BatchParam = s_screenBatchParam;
            _spriteBatch.Begin(s_screenMaterial);

            // 图集尚未异步加载完成时跳过绘制
            if (_sprite != null)
            {
            // 直接用世界坐标绘制，无需手动转换。
            // 注意：_sprite.Texture 是整张图集页，必须配合 SourceRectangle 只画“characters_256”这一格，
            // 否则 source=null 会把整页（含大量透明空隙）画上去，看起来像“缺了一块三角形”。
            // 位置（浮点）与缩放折进目标矩形：矩形尺寸 = 源尺寸 × WorldScale。
            _spriteBatch.Draw(
                _sprite.Texture,
                new RectangleF(_root.WorldPosition.X, _root.WorldPosition.Y,
                               _sprite.SourceRectangle.Width * _root.WorldScale.X,
                               _sprite.SourceRectangle.Height * _root.WorldScale.Y),
                _sprite.SourceRectangle,
                Color.White,
                _root.WorldRotation,
                Vector2.Zero,        // origin
                null,
                SpriteEffects.None,
                0f);

            _spriteBatch.Draw(
                _sprite.Texture,
                new RectangleF(_child.WorldPosition.X, _child.WorldPosition.Y,
                               _sprite.SourceRectangle.Width * _child.WorldScale.X,
                               _sprite.SourceRectangle.Height * _child.WorldScale.Y),
                _sprite.SourceRectangle,
                Color.Red,
                _child.WorldRotation,
                Vector2.Zero,
                null,
                SpriteEffects.None,
                0f);
            }

            _spriteBatch.End();
        }

    }
}
