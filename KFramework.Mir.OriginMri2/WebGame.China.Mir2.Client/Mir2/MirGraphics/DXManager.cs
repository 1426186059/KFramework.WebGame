using Client.MirControls;
using KFramework.MonoGame;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirGraphics
{
    public partial class DXManager
    {
        public static List<MirControl> ControlList = new List<MirControl>();
        public static float Opacity = 1F;
        public static KFramework.MonoGame.Matrix4x4? RenderTransform = null;
        public static bool Blending;
        public static float BlendingRate;
        public static BlendMode BlendingMode;

        public static LineShim Line = new LineShim();
        public static DeviceShim Device = new DeviceShim();
        public static Surface CurrentSurface;
        public static bool GrayScale;
        public static Texture RadarTexture;
        public static Texture PoisonDotBackground;
        public static Texture FloorTexture;
        public static Surface FloorSurface;


        public static Size FullScreenSize
        {
            get
            {
                var pp = Game.Current?.EngineRuntimeSetting.PresentationParameters;
                int w = pp != null && pp.BackBufferWidth > 0 ? pp.BackBufferWidth : GDevice.Viewport.Width;
                int h = pp != null && pp.BackBufferHeight > 0 ? pp.BackBufferHeight : GDevice.Viewport.Height;
                return new Size(w, h);
            }
        }

        public static GraphicsDevice GDevice;
        public static SpriteBatch Batch;
        public static void Initialize(GraphicsDevice device, SpriteBatch batch)
        {
            GDevice = device;
            Batch = batch;

            var pp = Game.Current!.EngineRuntimeSetting.PresentationParameters;
            if (pp != null && pp.BackBufferWidth > 0 && pp.BackBufferHeight > 0)
            {
                var vp = GDevice.Viewport;
                vp.X = 0; vp.Y = 0;
                vp.Width = pp.BackBufferWidth;
                vp.Height = pp.BackBufferHeight;
                GDevice.Viewport = vp;
            }

            pp.PresentationInterval = Settings.FPSCap ? KFramework.MonoGame.PresentInterval.One : KFramework.MonoGame.PresentInterval.Immediate;
            pp.RenderTargetUsage = RenderTargetUsage.PreserveContents;
            LoadTextures();
        }

        private static void LoadTextures()
        {
            if (GDevice == null) return;
            if (RadarTexture == null)
            {
                int s = 4;
                byte[] d = new byte[s * s * 4];
                for (int i = 0; i < s * s; i++) { d[i * 4] = 255; d[i * 4 + 1] = 255; d[i * 4 + 2] = 255; d[i * 4 + 3] = 255; }
                RadarTexture = new Texture(Device, s, s, 1, Usage.None, Format.A8R8G8B8, Pool.Managed);
                RadarTexture.PlainTexture = GDevice.CreateTexture(s, s, d, MirTextureSettings.Default);
            }
            if (PoisonDotBackground == null)
            {
                int s = 6;
                byte[] d = new byte[s * s * 4];
                for (int i = 0; i < s * s; i++) { d[i * 4] = 0; d[i * 4 + 1] = 0; d[i * 4 + 2] = 0; d[i * 4 + 3] = 255; }
                PoisonDotBackground = new Texture(Device, s, s, 1, Usage.None, Format.A8R8G8B8, Pool.Managed);
                PoisonDotBackground.PlainTexture = GDevice.CreateTexture(s, s, d, MirTextureSettings.Default);
            }
        }

        public static void Create()
        {
        }

        private static KFramework.MonoGame.Material _batchMaterial;
        private static KFramework.MonoGame.Matrix4x4? _batchTransform;

        private static readonly Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material> _materials
            = new Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material>();
        // UI 放大图（如角色立绘）专用采样材质，与全局 Point 隔离，避免小图放大成像素块。
        private static readonly Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material> _uiMaterials
            = new Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material>();
        // 地图瓦片专用采样材质：地图用线性采样，与全局 Point（文字/精灵保持锐利）隔离。
        private static readonly Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material> _mapMaterials
            = new Dictionary<KFramework.MonoGame.BlendState, KFramework.MonoGame.Material>();

        /// <summary>【UI 立绘专用】采样器：仅放大的小图（角色立绘等）用线性平滑。
        /// 默认 Linear；设回 SamplerState.Point 则立绘也恢复像素风。文字/地图/精灵一律不受影响，始终用 Point（保持字形清晰）。</summary>
        public static KFramework.MonoGame.SamplerState UISampler = KFramework.MonoGame.SamplerState.Linear;

        /// <summary>【地图瓦片专用】采样器：固定 Linear。只作用于地图瓦片绘制，文字/精灵/UI 仍用各自采样器，不受影响。</summary>
        public static KFramework.MonoGame.SamplerState MapSampler = KFramework.MonoGame.SamplerState.Linear;

        private static KFramework.MonoGame.Material BuildMaterial(KFramework.MonoGame.BlendState blend, KFramework.MonoGame.SamplerState sampler)
        {
            var material = new KFramework.MonoGame.Material
            {
                Blend = blend,
                DepthStencil = KFramework.MonoGame.DepthStencilState.None,
                Rasterizer = KFramework.MonoGame.RasterizerState.CullNone,
            };
            material.BatchParam.sortMode = KFramework.MonoGame.SpriteSortMode.Deferred;
            material.BatchParam.Sampler = sampler;
            return material;
        }

        /// <summary>全局材质：固定最近邻 Point，保证文字/精灵锐利（线性采样会让字形发糊）。</summary>
        public static KFramework.MonoGame.Material GetMaterial(KFramework.MonoGame.BlendState blend)
        {
            if (!_materials.TryGetValue(blend, out var mat))
            {
                mat = BuildMaterial(blend, KFramework.MonoGame.SamplerState.Point);
                _materials[blend] = mat;
            }
            return mat;
        }

        /// <summary>UI 放大图专用材质；UISampler 变更时自动重建。</summary>
        private static KFramework.MonoGame.Material GetUIMaterial(KFramework.MonoGame.BlendState blend)
        {
            if (!_uiMaterials.TryGetValue(blend, out var mat) || !ReferenceEquals(mat.BatchParam.Sampler, UISampler))
            {
                mat = BuildMaterial(blend, UISampler);
                _uiMaterials[blend] = mat;
            }
            return mat;
        }

        /// <summary>地图瓦片专用材质；MapSampler 变更时自动重建，与全局 Point 材质隔离。</summary>
        private static KFramework.MonoGame.Material GetMapMaterial(KFramework.MonoGame.BlendState blend)
        {
            if (!_mapMaterials.TryGetValue(blend, out var mat) || !ReferenceEquals(mat.BatchParam.Sampler, MapSampler))
            {
                mat = BuildMaterial(blend, MapSampler);
                _mapMaterials[blend] = mat;
            }
            return mat;
        }

        private static KFramework.MonoGame.Shader _grayscaleShader;
        private static KFramework.MonoGame.Shader _tintShader;     // Normal + Magic 共用（同片元源码）
        private static KFramework.MonoGame.Shader _fadeShader;     // 仅淡出（不改色）

        private static KFramework.MonoGame.ShaderEffect _grayscaleEffect;
        private static KFramework.MonoGame.ShaderEffect _tintEffect;    // Normal / Magic 共用同一实例（互斥，每帧重写 uTint/uOpacity）
        private static KFramework.MonoGame.ShaderEffect _fadeEffect;

        private static int _colorEffect;
        private static System.Numerics.Vector4 _tintParam; // rgb = 染色色，a = 混合比例
        private static float _opacity = 1f;

        private static int _effectVersion;
        private static int _appliedEffectVersion = -1;

        private static readonly Dictionary<(KFramework.MonoGame.BlendState, KFramework.MonoGame.ShaderEffect), KFramework.MonoGame.Material> _effectMaterials
            = new Dictionary<(KFramework.MonoGame.BlendState, KFramework.MonoGame.ShaderEffect), KFramework.MonoGame.Material>();

        private static void EnsureEffects()
        {
            if (GDevice == null || _grayscaleEffect != null) return;
            // 灰度：把像素转成亮度（遵循 premultiplied 约定，只改 rgb、不动 alpha）。uOpacity 统一淡出。
            const string grayscaleFrag = @"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform sampler2D _MainTex;
uniform float uOpacity;
out vec4 fragColor;
void main()
{
    vec4 c = texture(_MainTex, vTexCoord) * vColor;
    float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
    fragColor = vec4(g, g, g, c.a * uOpacity);
}";
            // 染色 / 魔法：把颜色朝 uTint.rgb 混合 uTint.a 比例（premultiplied 空间），用于伤害红闪 / 光效等。uOpacity 统一淡出。
            const string tintFrag = @"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform sampler2D _MainTex;
uniform vec4 uTint;
uniform float uOpacity;
out vec4 fragColor;
void main()
{
    vec4 c = texture(_MainTex, vTexCoord) * vColor;
    vec3 tinted = c.rgb * uTint.rgb;
    c.rgb = mix(c.rgb, tinted, clamp(uTint.a, 0.0, 1.0));
    fragColor = vec4(c.rgb, c.a * uOpacity);
}";
            // 淡出：仅把 alpha 乘 uOpacity（premultiplied 约定下 rgb 由下游混合按 alpha 预乘，等于整层按 uOpacity 缩放）。
            const string fadeFrag = @"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform sampler2D _MainTex;
uniform float uOpacity;
out vec4 fragColor;
void main()
{
    vec4 c = texture(_MainTex, vTexCoord) * vColor;
    fragColor = vec4(c.rgb, c.a * uOpacity);
}";
            // 用 Shader 类登记并编译一次（构造即编译，共享 Program）。Defaults 写完整默认 uniform，
            // 保证每个 CreateEffectInstance 出来的实例都从"全默认"起步，共享 Program 也不会串味。
            _grayscaleShader = new KFramework.MonoGame.Shader("Mir2/GrayScale", null, grayscaleFrag, GDevice);
            _tintShader = new KFramework.MonoGame.Shader("Mir2/Tint", null, tintFrag, GDevice);
            _fadeShader = new KFramework.MonoGame.Shader("Mir2/Fade", null, fadeFrag, GDevice);

            _grayscaleShader.Defaults.SetFloat("uOpacity", 1f);
            _tintShader.Defaults.SetFloat("uOpacity", 1f);
            _tintShader.Defaults.SetVector("uTint", new System.Numerics.Vector4(1f, 1f, 1f, 0f));
            _fadeShader.Defaults.SetFloat("uOpacity", 1f);

            // 每个后效状态持有一个独立 uniform 字典的实例（共享底层 Program，互不干扰）。
            _grayscaleEffect = _grayscaleShader.CreateEffectInstance();
            _tintEffect = _tintShader.CreateEffectInstance();
            _fadeEffect = _fadeShader.CreateEffectInstance();
        }

        // 依据当前颜色后效槽 + 全局不透明度，解析本批应使用的 ShaderEffect（null = 默认精灵着色器）。
        private static KFramework.MonoGame.ShaderEffect ResolveEffect()
        {
            if (_grayscaleEffect == null) return null; // 后效未就绪（GDevice 还没好）→ 无后效，安全降级
            switch (_colorEffect)
            {
                case 1:
                    _grayscaleEffect.SetFloat("uOpacity", _opacity);
                    return _grayscaleEffect;
                case 2:
                    _tintEffect.SetVector("uTint", _tintParam);
                    _tintEffect.SetFloat("uOpacity", _opacity);
                    return _tintEffect;
                case 3:
                    _tintEffect.SetVector("uTint", _tintParam);
                    _tintEffect.SetFloat("uOpacity", _opacity);
                    return _tintEffect;
                default:
                    if (_opacity != 1f)
                    {
                        _fadeEffect.SetFloat("uOpacity", _opacity);
                        return _fadeEffect;
                    }
                    return null;
            }
        }

        // 把当前后效合成进“基础材质”，返回本批使用材质（无后效时返回原实例，保持去重）。
        private static KFramework.MonoGame.Material ApplyCurrentEffect(KFramework.MonoGame.Material baseMaterial)
        {
            EnsureEffects();
            var effect = ResolveEffect();
            if (effect == null) return baseMaterial;
            var key = (baseMaterial.Blend, effect);
            if (!_effectMaterials.TryGetValue(key, out var m))
            {
                m = new KFramework.MonoGame.Material
                {
                    Blend = baseMaterial.Blend,
                    DepthStencil = baseMaterial.DepthStencil,
                    Rasterizer = baseMaterial.Rasterizer,
                    Effect = effect,
                };
                m.BatchParam.CopyFrom(baseMaterial.BatchParam);
                _effectMaterials[key] = m;
            }
            return m;
        }

        public static void BeginSprite(KFramework.MonoGame.Material material, KFramework.MonoGame.Matrix4x4? transform = null)
        {
            material = ApplyCurrentEffect(material);
            bool sameMaterial = _batchMaterial != null && ReferenceEquals(_batchMaterial, material) && Nullable.Equals(_batchTransform, transform);
            bool effectStale = material.Effect != null && _appliedEffectVersion != _effectVersion;
            if (sameMaterial && !effectStale)
            {
                return;
            }

            Batch.AutoEndBatch();   // 安全收掉旧批（未开批则为 no-op，= 原版 Sprite.Flush 的"提交不收批"语义）
            material.BatchParam.sortMode = KFramework.MonoGame.SpriteSortMode.Deferred;
            material.BatchParam.WorldToCameraMatrix = transform;
            Batch.Begin(material);
            _batchMaterial = material;
            _batchTransform = transform;
            if (material.Effect != null) _appliedEffectVersion = _effectVersion;
        }

        public static void BeginSprite(MirBlend blend, KFramework.MonoGame.Matrix4x4? transform = null)
        { 
             BeginSprite(GetMaterial(ToBlendState(blend)), transform);
        }

        public static void EndSprite()
        {
            Batch.AutoEndBatch();   // AutoEndBatch 已封装"批活跃才 End"，无需再自维护 _batchBegun 标志
            _batchMaterial = null;
            _batchTransform = null;
        }

        public static void FlushSprite() => EndSprite();

        /// <summary>MirBlend → 引擎 BlendState 的唯一转换处；上层只传 MirBlend，不再自己转换。</summary>
        private static KFramework.MonoGame.BlendState ToBlendState(MirBlend blend) => blend switch
        {
            MirBlend.Normal => KFramework.MonoGame.BlendState.AlphaBlend,
            // 预乘下 Additive(SrcAlpha,One) 会二次乘 alpha 导致发光偏暗 → 用 AdditiveFull(One,One)。
            MirBlend.Additive => Game.Current?.EngineInitSetting.PremultiplyAlpha == true
                ? KFramework.MonoGame.BlendState.AdditiveFull : KFramework.MonoGame.BlendState.Additive,
            MirBlend.Multiply => KFramework.MonoGame.BlendState.Multiply,
            MirBlend.AlphaBlend => KFramework.MonoGame.BlendState.AlphaBlend,
            MirBlend.Opaque => KFramework.MonoGame.BlendState.Opaque,
            _ => KFramework.MonoGame.BlendState.AlphaBlend,
        };

        /// <summary>未显式指定混合时按全局 Blending 取 Additive / Normal。</summary>
        private static KFramework.MonoGame.BlendState ResolveBlend(MirBlend? blend)
            => ToBlendState(blend ?? (Blending ? MirBlend.Additive : MirBlend.Normal));

        public static void Draw(Texture2D texture, Rectangle? sourceRect, KFramework.MonoGame.Vector3? position, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture == null) return;
            Rectangle src = sourceRect ?? new Rectangle(0, 0, texture.Width, texture.Height);
            KFramework.MonoGame.Vector3 pos = position ?? KFramework.MonoGame.Vector3.Zero;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture,
                new KFramework.MonoGame.Rectangle((int)pos.X, (int)pos.Y, src.Width, src.Height),
                src, color);
        }

        public static void Draw(Texture2D texture, Rectangle sourceRect, RectangleF destRect, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture == null) return;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            // 目标矩形按浮点传递，保留亚像素定位，消除缩放精灵的逐帧取整抖动。
            Batch.Draw(texture, destRect, sourceRect, color);
        }

        public static void Draw(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, KFramework.MonoGame.Rectangle destRect, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture == null) return;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect, sourceRect, color);
        }

        public static void Draw(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, KFramework.MonoGame.Rectangle destRect, KFramework.MonoGame.Color color, MirBlend? blend, KFramework.MonoGame.SpriteEffects effects)
        {
            if (texture == null) return;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect, sourceRect, color, 0f, KFramework.MonoGame.Vector2.Zero, (KFramework.MonoGame.Vector2?)null, effects, 0f);
        }

        /// <summary>带旋转的绘制：原始传奇飞行子弹(dir=4 精灵 + rotation 朝向目标)用。</summary>
        public static void Draw(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, RectangleF destRect,
                                KFramework.MonoGame.Color color, MirBlend? blend,
                                float rotation, KFramework.MonoGame.Vector2 origin)
        {
            if (texture == null) return;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect, sourceRect, color, rotation, origin,
                       (KFramework.MonoGame.Vector2?)null, KFramework.MonoGame.SpriteEffects.None, 0f);
        }

        /// <summary>浮点目标矩形版（含翻转）：用于缩放精灵的亚像素定位，避免整型取整导致的逐帧抖动。</summary>
        public static void Draw(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, RectangleF destRect, KFramework.MonoGame.Color color, MirBlend? blend, KFramework.MonoGame.SpriteEffects effects)
        {
            if (texture == null) return;
            BeginSprite(GetMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect,
                sourceRect, color, 0f, KFramework.MonoGame.Vector2.Zero, (KFramework.MonoGame.Vector2?)null, effects, 0f);
        }

        /// <summary>用 UISampler（见该变量）绘制纹理，仅供放大的 UI 小图（角色立绘）平滑显示。
        /// 用独立材质实例，BeginSprite 自动切批，不影响全局 Point 的文字/精灵绘制。</summary>
        public static void DrawWithUISampler(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, KFramework.MonoGame.Rectangle destRect, KFramework.MonoGame.Color color, MirBlend? blend = null, KFramework.MonoGame.SpriteEffects effects = KFramework.MonoGame.SpriteEffects.None)
        {
            if (texture == null) return;
            BeginSprite(GetUIMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect, sourceRect, color, 0f, KFramework.MonoGame.Vector2.Zero, (KFramework.MonoGame.Vector2?)null, effects, 0f);
        }

        /// <summary>用 MapSampler（Linear）绘制地图瓦片；独立材质，BeginSprite 自动切批，不影响文字/精灵/UI 的 Point 采样。</summary>
        public static void DrawWithMapSampler(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, RectangleF destRect, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture == null) return;
            BeginSprite(GetMapMaterial(ResolveBlend(blend)), RenderTransform);
            Batch.Draw(texture, destRect, sourceRect, color);
        }

        /// <summary>用调用方提供的材质绘制纹理（如 Mask.Alpha 遮罩材质）。
        /// 不走 BeginSprite 的全局后效合成，避免自定义 ShaderEffect 被冲掉；同时同步批次字段保证切批正确。</summary>
        public static void DrawWithMaterial(Texture2D texture, KFramework.MonoGame.Rectangle sourceRect, KFramework.MonoGame.Rectangle destRect, KFramework.MonoGame.Color color, KFramework.MonoGame.Material material, KFramework.MonoGame.SpriteEffects effects = KFramework.MonoGame.SpriteEffects.None)
        {
            if (texture == null || material == null) return;
            bool sameMaterial = ReferenceEquals(_batchMaterial, material) && Nullable.Equals(_batchTransform, RenderTransform);
            if (!sameMaterial)
            {
                Batch.AutoEndBatch();
                material.BatchParam.sortMode = KFramework.MonoGame.SpriteSortMode.Deferred;
                material.BatchParam.WorldToCameraMatrix = RenderTransform;
                Batch.Begin(material);
                _batchMaterial = material;
                _batchTransform = RenderTransform;
                if (material.Effect != null) _appliedEffectVersion = _effectVersion;
            }
            Batch.Draw(texture, destRect, sourceRect, color, 0f, KFramework.MonoGame.Vector2.Zero, (KFramework.MonoGame.Vector2?)null, effects, 0f);
        }

        public static void DrawOpaque(Texture2D texture, Rectangle? sourceRect, KFramework.MonoGame.Vector3? position, KFramework.MonoGame.Color color, float opacity)
        {
            Draw(texture, sourceRect, position, color.WithAlpha((byte)(opacity * 255)));
        }

        public static void Draw(Texture texture, Rectangle? sourceRect, KFramework.MonoGame.Vector3? position, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture?.RenderTarget != null) { Draw(texture.RenderTarget, sourceRect, position, color, blend); return; }
            if (texture?.PlainTexture != null) { Draw(texture.PlainTexture, sourceRect, position, color, blend); return; }
        }

        public static void Draw(Texture texture, Rectangle sourceRect, RectangleF destRect, KFramework.MonoGame.Color color, MirBlend? blend = null)
        {
            if (texture?.RenderTarget != null) { Draw(texture.RenderTarget, sourceRect, destRect, color, blend); return; }
            if (texture?.PlainTexture != null) { Draw(texture.PlainTexture, sourceRect, destRect, color, blend); return; }
        }

        public static void DrawOpaque(Texture texture, Rectangle? sourceRect, KFramework.MonoGame.Vector3? position, KFramework.MonoGame.Color color, float opacity)
        {
            Draw(texture, sourceRect, position, color.WithAlpha((byte)(opacity * 255)));
        }

        private static Texture2D _whitePixel;
        public static Texture2D WhitePixel
        {
            get
            {
                if (_whitePixel == null)
                {
                    byte[] rgba = { 255, 255, 255, 255 };
                    _whitePixel = GDevice.CreateTexture(1, 1, rgba, MirTextureSettings.Default);
                }
                return _whitePixel;
            }
        }

        public static void DrawLines(KFramework.MonoGame.Vector2[] points, float width, Color color)
        {
            if (points == null || points.Length < 2) return;
            var c = color;
            for (int i = 0; i < points.Length - 1; i++)
            {
                float x0 = points[i].X, y0 = points[i].Y;
                float x1 = points[i + 1].X, y1 = points[i + 1].Y;
                float dx = x1 - x0, dy = y1 - y0;
                KFramework.MonoGame.Rectangle dest;
                if (Math.Abs(dx) >= Math.Abs(dy))
                    dest = new KFramework.MonoGame.Rectangle(
                        (int)Math.Round(Math.Min(x0, x1)),
                        (int)Math.Round(Math.Min(y0, y1) - width / 2f),
                        (int)Math.Round(Math.Abs(dx)),
                        (int)Math.Round(width));
                else
                    dest = new KFramework.MonoGame.Rectangle(
                        (int)Math.Round(Math.Min(x0, x1) - width / 2f),
                        (int)Math.Round(Math.Min(y0, y1)),
                        (int)Math.Round(width),
                        (int)Math.Round(Math.Abs(dy)));
                if (dest.Width <= 0 || dest.Height <= 0) continue;
                Draw(WhitePixel, new KFramework.MonoGame.Rectangle(0, 0, 1, 1), dest, c);
            }
        }

        public static void SetSurface(Surface surface)
        {
            if (ReferenceEquals(CurrentSurface?.Owner, surface?.Owner)) return;
            FlushSprite();
            CurrentSurface = surface;
            GDevice?.SetRenderTarget(surface?.Owner?.RenderTarget);
        }

        public static void SetGrayscale(bool value)
        {
            GrayScale = value;
            int colorEffect = value ? 1 : 0;
            // 状态没变就不递增版本号：否则每个实体 Draw 末尾的“恢复原值”都会让下一笔 BeginSprite 判定
            // 后效过期 → Batch 重新 Begin + 立即 Flush，等于每个可见实体一次切批/一次 draw call。
            // 视野里怪物一多（如一堆鸡）帧率就断崖式下跌的根因。
            if (_colorEffect == colorEffect) return;
            _colorEffect = colorEffect;
            _effectVersion++;
        }
        public static void SetOpacity(float opacity)
        {
            // 同上：只在透明度真正变化时才让当前的批失效。
            if (_opacity == opacity && Opacity == opacity) return;
            Opacity = opacity;
            _opacity = opacity;
            _effectVersion++;
        }
        public static void SetBlend(bool value, float rate = 1F, BlendMode mode = BlendMode.NORMAL)
        {
            if (value == Blending &&
                rate == BlendingRate &&
                mode == BlendingMode)
            {
                return;
            }

            Blending = value; 
            BlendingRate = rate; 
            BlendingMode = mode;
            EndSprite();
            if (Blending)
            {
                BeginSprite(Blending ? MirBlend.Additive : MirBlend.Normal, RenderTransform);
            }
            else
            {
                BeginSprite(MirBlend.AlphaBlend);
            }

            Device.SetRenderTarget(0, CurrentSurface);
        }

        public static void SetNormal(float blend, Color tintcolor)
        {
            _colorEffect = 2; // 染色（normal）
            _tintParam = new System.Numerics.Vector4(tintcolor.R / 255f, tintcolor.G / 255f, tintcolor.B / 255f, blend);
            _effectVersion++;
        }

        public static void SetGrayscale(float blend, Color tintcolor)
        {
            SetGrayscale(true);
        }

        public static void SetBlendMagic(float blend, Color tintcolor)
        {
            _colorEffect = 3; // 染色（magic）
            _tintParam = new System.Numerics.Vector4(tintcolor.R / 255f, tintcolor.G / 255f, tintcolor.B / 255f, blend);
            _effectVersion++;
        }

        public static void AttemptReset() { }
        public static void ResetDevice() { }
        public static void AttemptRecovery()
        {
            try { EndSprite(); } catch { }
            try { SetSurface(null); } catch { }
        }

        public static Texture CreateRenderTarget(int w, int h)
        {
            return new Texture(DXManager.Device, w, h, 1, Usage.RenderTarget, Format.A8R8G8B8, Pool.Default);
        }

        public static void ClearControlTexture(Texture tex, Color backColour)
        {
            if (tex?.RenderTarget == null) return;
            var saved = CurrentSurface;
            SetSurface(new Surface(tex));
            GDevice?.Clear(backColour);
            SetSurface(saved);
        }

        public static void PresentToScreen(KFramework.MonoGame.Texture2D texture)
        {
            if (texture == null) return;
            RenderTransform = null;
            Draw(texture,
                new Rectangle(0, 0, texture.Width, texture.Height),
                new RectangleF(0, 0, texture.Width, texture.Height),
                CommonColor.White,
                MirBlend.Normal);
        }

        public static void Clean()
        {
            for (int i = ControlList.Count - 1; i >= 0; i--)
            {
                MirControl c = ControlList[i];
                if (c == null) 
                { 
                    ControlList.RemoveAt(i); 
                    continue; 
                }
                if (CMain.Time <= c.CleanTime) //自身还有一个清理时间
                {
                    continue;
                }
                c.DisposeTexture();
            }
        }

        public static void Dispose() { }
    }
}
