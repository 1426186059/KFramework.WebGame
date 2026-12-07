namespace KFramework.MonoGame
{
    /// <summary>纹理用途类型（对齐 Unity TextureImporter.textureType）。当前仅记录，暂不参与渲染。</summary>
    public enum TextureImporterType
    {
        Default, NormalMap, GUI, Sprite, Cursor, Cookie, Lightmap, Advanced,
    }

    /// <summary>纹理形状（对齐 Unity TextureImporter.textureShape）。当前仅记录。</summary>
    public enum TextureImporterShape
    {
        Texture2D, Cube, Texture3D, Texture2DArray,
    }

    /// <summary>Alpha 来源（对齐 Unity TextureImporter.alphaSource）。当前仅记录。</summary>
    public enum TextureImporterAlphaSource
    {
        None, FromInput, FromGrayScale,
    }

    /// <summary>Sprite 导入模式（对齐 Unity TextureImporter.spriteImportMode）。当前仅记录。</summary>
    public enum SpriteImportMode
    {
        None, Single, Multiple, Polygon,
    }

    /// <summary>Sprite 网格类型（对齐 Unity SpriteMeshType）。当前仅记录。</summary>
    public enum SpriteMeshType
    {
        FullRect, Tight,
    }

    /// <summary>Sprite 对齐方式（对齐 Unity SpriteAlignment）。当前仅记录。</summary>
    public enum SpriteAlignment
    {
        Center, TopLeft, TopCenter, TopRight, LeftCenter, RightCenter,
        BottomLeft, BottomCenter, BottomRight, Custom,
    }

    /// <summary>Mipmap 过滤方式（对齐 Unity TextureImporter.mipmapFilter）。当前仅记录。</summary>
    public enum TextureImporterMipFilter
    {
        Box, Kaiser, Triangle,
    }

    /// <summary>压缩方式（对齐 Unity TextureImporter.textureCompression + compressionQuality 的离散档）。当前仅记录。</summary>
    public enum TextureImporterCompression
    {
        Uncompressed, Compressed, LowQuality, NormalQuality, HighQuality,
    }

    /// <summary>尺寸重采样算法（对齐 Unity TextureImporter.resizeAlgorithm）。当前仅记录。</summary>
    public enum TextureResizeAlgorithm
    {
        Mitchell, Bilinear, Box,
    }

    /// <summary>非 2 次幂缩放（对齐 Unity TextureImporter.npotScale）。当前仅记录。</summary>
    public enum TextureImporterNPOTScale
    {
        None, ToNearest, ToLarger, ToSmaller,
    }

    /// <summary>
    /// 单张纹理的导入/采样设置（逐贴图，后端无关），字段对齐 Unity TextureImporter。
    /// <para>
    /// 已接入渲染的字段：<see cref="Format"/>、<see cref="Readable"/>、<see cref="Mipmap"/>、
    /// <see cref="Sampler"/>、<see cref="ColorSpace"/>、<see cref="UnpackAlignment"/>（WebGL 上传行对齐）、
    /// <see cref="PremultiplyAlpha"/>（WebGL 上传 GPU 预乘 alpha）。
    /// 其余字段按 Unity 选项先补齐，供构建期/后续后端扩展使用，当前不改变运行时行为。
    /// </para>
    /// <para>为 record：可用 <c>setting with { Format = ... }</c> 派生变体（如 AssetBundle 运行时转码出的压缩格式）。</para>
    /// </summary>
    public sealed record TextureImportSetting
    {
        // ===== 已接入渲染 =====

        /// <summary>纹理表面格式；默认无压缩 RGBA8。压缩格式数据须与之一致（上传前校验长度）。</summary>
        public SurfaceFormat Format { get; init; } = SurfaceFormat.Color;

        /// <summary>是否保留 CPU 像素副本以支持 GetData（等价 Unity Read/Write Enabled）。压缩纹理强制为 false。</summary>
        public bool Readable { get; init; }

        /// <summary>是否生成 mipmap（当前 WebGL 后端暂未真正生成，值先记录供后端扩展）。</summary>
        public bool Mipmap { get; init; }

        /// <summary>
        /// 逐贴图采样器（过滤 + 寻址合一）；非空时优先于 SpriteBatch.Begin 传入的全局采样器，为空则沿用全局。
        /// 用于让个别贴图（如地图瓦片）独立指定 Linear，而不影响全局 Point 的精灵/文字。
        /// </summary>
        public SamplerState? Sampler { get; init; }

        /// <summary>颜色空间（等价 Unity sRGB Texture：Gamma=勾选 sRGB / Linear=线性光）。</summary>
        public ColorSpace ColorSpace { get; init; } = ColorSpace.Gamma;

        /// <summary>
        /// WebGL 上传像素时的行对齐（gl.pixelStorei(UNPACK_ALIGNMENT, value)）。
        /// 合法值 1/2/4/8；默认 1（兼容任意行宽的 RGBA 数据，与引擎既有写死行为一致）。
        /// 仅 WebGL 后端读取；WebGPU 后端忽略。
        /// </summary>
        public int UnpackAlignment { get; init; } = 1;

        /// <summary>
        /// WebGL 上传时是否让 GPU 把 RGB 预乘 alpha（gl.pixelStorei(UNPACK_PREMULTIPLY_ALPHA_WEBGL, bool)）。
        /// 默认 false：CPU 侧给非预乘 RGBA（PNG 解码结果），与引擎当前行为一致。
        /// <para>对齐原始传奇白鹭引擎时设为 true（白鹭 WebSysImpl.ts 硬编码 pixelStorei(..., 1)），
        /// 但注意启用后渲染混合须配套用 <see cref="BlendState.AlphaBlend"/>（预乘混合），否则会二次乘 alpha 导致偏暗。</para>
        /// 仅 WebGL 后端读取；WebGPU 后端忽略。
        /// </summary>
        public bool PremultiplyAlpha { get; init; }

        // ===== 以下对齐 Unity TextureImporter：仅记录，暂不接入渲染 =====

        /// <summary>纹理用途类型（Default / NormalMap / Sprite ...）。</summary>
        public TextureImporterType TextureType { get; init; } = TextureImporterType.Default;

        /// <summary>纹理形状（2D / Cube / 3D / 2DArray）。</summary>
        public TextureImporterShape TextureShape { get; init; } = TextureImporterShape.Texture2D;

        /// <summary>Alpha 来源。</summary>
        public TextureImporterAlphaSource AlphaSource { get; init; } = TextureImporterAlphaSource.FromInput;

        /// <summary>Alpha Is Transparency（Unity：透明边栏去色）。</summary>
        public bool AlphaIsTransparency { get; init; }

        /// <summary>把灰度图转 Normal Map。</summary>
        public bool ConvertToNormalMap { get; init; }

        /// <summary>Normal Map 强度。</summary>
        public float NormalMapStrength { get; init; } = 1f;

        /// <summary>Sprite 导入模式。</summary>
        public SpriteImportMode SpriteMode { get; init; } = SpriteImportMode.None;

        /// <summary>Sprite 每单位像素（Pixels Per Unit）。</summary>
        public float SpritePixelsPerUnit { get; init; } = 100f;

        /// <summary>Sprite 网格类型。</summary>
        public SpriteMeshType SpriteMesh { get; init; } = SpriteMeshType.FullRect;

        /// <summary>Sprite 对齐方式。</summary>
        public SpriteAlignment SpriteAlignment { get; init; } = SpriteAlignment.Center;

        /// <summary>Sprite 自定义轴心（SpriteAlignment=Custom 时生效）。</summary>
        public Vector2 SpritePivot { get; init; } = new(0.5f, 0.5f);

        /// <summary>Sprite 顶点外扩像素（避免边缘采样穿帮）。</summary>
        public int SpriteExtrude { get; init; } = 1;

        /// <summary>Sprite 九宫格边框（Unity Sprite.border：left/bottom/right/top；null=无边框）。</summary>
        public Rectangle? SpriteBorder { get; init; }

        /// <summary>是否为 Sprite 生成回退物理形状。</summary>
        public bool SpriteGenerateFallbackPhysicsShape { get; init; }

        /// <summary>Mipmap 过滤方式。</summary>
        public TextureImporterMipFilter MipmapFilter { get; init; } = TextureImporterMipFilter.Box;

        /// <summary>Mipmap 淡出起始距离。</summary>
        public int MipmapFadeDistanceStart { get; init; }

        /// <summary>Mipmap 淡出结束距离。</summary>
        public int MipmapFadeDistanceEnd { get; init; } = 1;

        /// <summary>Border Mipmaps（保留边缘颜色）。</summary>
        public bool BorderMipmaps { get; init; }

        /// <summary>Fadeout Mipmaps。</summary>
        public bool FadeoutMipmaps { get; init; }

        /// <summary>Preserve Coverage（alpha 覆盖率）。</summary>
        public bool PreserveCoverage { get; init; }

        /// <summary>压缩档位。</summary>
        public TextureImporterCompression Compression { get; init; } = TextureImporterCompression.Compressed;

        /// <summary>压缩质量（0-100）。</summary>
        public int CompressionQuality { get; init; } = 50;

        /// <summary>Crunch 压缩开关。</summary>
        public bool CrunchCompression { get; init; }

        /// <summary>Crunch 压缩质量（0-100）。</summary>
        public int CrunchCompressionQuality { get; init; } = 50;

        /// <summary>最大纹理尺寸（像素，导入时超则缩放）。</summary>
        public int MaxTextureSize { get; init; } = 2048;

        /// <summary>尺寸重采样算法。</summary>
        public TextureResizeAlgorithm ResizeAlgorithm { get; init; } = TextureResizeAlgorithm.Mitchell;

        /// <summary>各向异性等级（1=关闭）。</summary>
        public int AnisoLevel { get; init; } = 1;

        /// <summary>非 2 次幂尺寸缩放策略。</summary>
        public TextureImporterNPOTScale NPOTScale { get; init; } = TextureImporterNPOTScale.ToNearest;

        /// <summary>U 方向寻址（当前仅记录，实际运行时采样用 <see cref="Sampler"/>）。</summary>
        public TextureAddressMode WrapModeU { get; init; } = TextureAddressMode.Clamp;

        /// <summary>V 方向寻址（当前仅记录，实际运行时采样用 <see cref="Sampler"/>）。</summary>
        public TextureAddressMode WrapModeV { get; init; } = TextureAddressMode.Clamp;

        /// <summary>Streaming Mipmaps。</summary>
        public bool StreamingMipmaps { get; init; }

        /// <summary>Mipmap 优先级（用于流式加载）。</summary>
        public int MipmapPriority { get; init; }

        // ===== 预设 =====

        /// <summary>默认设置：RGBA8 + 沿用全局采样器、不可读写、无 mipmap、伽马空间（与引擎既有默认一致）。</summary>
        public static readonly TextureImportSetting Default = new();

        /// <summary>双线性平滑采样设置（需要贴图放大缩小时边缘平滑，逐贴图 Sampler 覆盖全局）。</summary>
        public static readonly TextureImportSetting Linear = new() { Sampler = SamplerState.Linear };

        /// <summary>可读写设置（保留 CPU 像素副本以支持 GetData）。用于替代旧版的 readable: true。</summary>
        public static readonly TextureImportSetting ReadableTexture = new() { Readable = true };

        /// <summary>
        /// 解析本贴图实际使用的采样器：本设置 <see cref="Sampler"/> 非空时用它，否则回退到 SpriteBatch.Begin 传入的全局采样器。
        /// </summary>
        public SamplerState ResolveSampler(SamplerState global)
        {
            return Sampler ?? global;
        }
    }
}
