using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>GraphicsDevice 的绘制状态与绘制调用部分。</summary>
    public sealed partial class GraphicsDevice
    {
        public void Clear(Color color)
        {
            // 预乘工作流下，gl.clearColor 直接写 RGBA（不经过像素传输的 UNPACK_PREMULTIPLY_ALPHA），
            // 必须在此把 rgb 乘 alpha。否则「RGB 白 + alpha=0」的背景色（CommonColor.Transparent）
            // 清进 MirLabel.ControlTexture 后，上屏 AlphaBlend（源因子 One）会把 RGB=1 直接加上去，
            // 形成文字后面的白色矩形。不透明色 premultiply 后不变，兼容所有既有 Clear 调用。
            if (Game.Current?.EngineInitSetting.PremultiplyAlpha == true)
            {
                color = color.PremultiplyTint();
            }

            Backend.Clear(color);

            // 只累加清屏次数：整个统计快照在帧末（EndFrame）重置，照 MonoGame 在 Present 里重置。
            // 绝不能在这里 new GraphicsMetrics() —— 一帧内可能清多次屏（离屏 RT 逐块清 + 切回画布再清），
            // 那会把本帧已累积的 sprite / draw / primitive 计数全部抹掉，度量退化成"最后一次 Clear 之后"。
            _metrics._clearCount++;
        }

        internal Matrix4x4 CreateCameraProjectionMatrix()
        {
            var viewport = Viewport;
            if (RenderTargetCount > 0 && Backend.NeedsOffscreenYFlip)
            {
                return Matrix4x4.CreateOrthographicOffCenter(0f, viewport.Width, 0f, viewport.Height, 0f, 1f);
            }
            else
            {
                return Matrix4x4.CreateOrthographicScreen(viewport.Width, viewport.Height);
            }
        }

        internal void Draw2D_Default(
            VertexPositionColorTexture[] vertices,
            int start,
            int end,
            Material material,
            in Matrix4x4 mvpMatrix,
            ShaderPropertyBlock? block,
            Texture2D texture)
        {
            int vRun = end - start;
            if (vRun <= 0) return;
            Backend.Draw2D_Default(material, texture, mvpMatrix, vertices, start, end, block);
            _metrics._drawCount++;
            _metrics._primitiveCount += vRun / 2;
        }

        internal void Draw2D_GpuInstance(
            Material material,
            Texture2D texture,
            IShaderProgram program,
            in Matrix4x4 mvpMatrix,
            Span<GpuInstance> instances,
            int count)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            Backend.Draw2D_GpuInstance(material, texture, program, mvpMatrix, instances, count);

            _metrics._textureCount++;

            _metrics._drawCount++;
            _metrics._primitiveCount += count * 2;
            _metrics._spriteCount += count;
        }



        internal void Draw2D_URP(
            Material material,
            Texture2D texture,
            IShaderProgram program,
            in Matrix4x4 mvpMatrix,
            Span<UrpDrawData> draws,
            int count,
            in Vector4 materialColor,
            bool uploadMaterial)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            Backend.Draw2D_URP(material, texture, program, mvpMatrix, draws, count, materialColor, uploadMaterial);

            _metrics._textureCount++;

            _metrics._drawCount += count;
            _metrics._primitiveCount += count * 2;
            _metrics._spriteCount += count;
        }

        public void Draw3D_Default(
            VertexPositionColorTexture[] vertices,
            ushort[] indices,
            in Matrix4x4 mvpMatrix,
            Texture2D texture,
            Material? material = null)
        {
            if (vertices == null || indices == null) return;
            material ??= _default3DMaterial;
            Backend.Draw3D_Default(material, texture, mvpMatrix, vertices, indices);
            _metrics._drawCount++;
            _metrics._primitiveCount += indices.Length / 3;
        }

    }
}
