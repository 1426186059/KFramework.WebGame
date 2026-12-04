namespace KFramework.MonoGame
{
    public sealed class Material
    {
        /// <summary>着色器效果（= 后端着色器程序 + 默认材质属性）。
        /// 为 null 表示用 GraphicsDevice 的默认效果 —— 绘制时会被填成设备默认效果（程序统一从本字段取效果）。</summary>
        public ShaderEffect? Effect;

        /// <summary>混合状态（照 MonoGame 的 BlendState，对应 Unity Shader 的 Blend 命令）。</summary>
        public BlendState Blend = BlendState.DefaultBlend;

        /// <summary>深度模板状态（对应 Unity 的 ZTest / ZWrite）。</summary>
        public DepthStencilState DepthStencil = DepthStencilState.None;

        /// <summary>光栅化状态（对应 Unity 的 Cull 命令）。</summary>
        public RasterizerState Rasterizer = RasterizerState.CullNone;

        //通用纹理采样状态（对应 Unity Texture2D 的 FilterMode / WrapMode / SamplerState）。
        //如果Texture2D纹理本身有 采样状态，会代替本字段。
        public SamplerState Sampler = SamplerState.Point;

        /// <summary>恢复成一个「默认精灵材质」（渲染状态回默认 + 效果置空）。</summary>
        public void Reset()
        {
            Effect = null;
            Blend = BlendState.NonPremultiplied;
            DepthStencil = DepthStencilState.None;
            Rasterizer = RasterizerState.CullNone;
            Sampler = SamplerState.Point;
        }
    }
}
