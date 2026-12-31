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

        /// <summary>
        /// 相机投影矩阵：正交与透视共用同一套「后端 + 是否离屏」的 Y 方向规则。
        /// <para>
        /// 视口宽高比由 <see cref="Viewport"/> 提供；透视投影另需 fov / 近远裁剪面，默认 60° / 0.1 / 1000（与 KCamera 一致）。
        /// </para>
        /// </summary>
        internal Matrix4x4 CreateCameraProjectionMatrix(
            bool orthographic = true,
            float fovRadians = MathF.PI / 3f,
            float zNear = 0.1f,
            float zFar = 1000f)
        {
            var viewport = Viewport;

            // 先定 Y 方向：WebGL2 屏幕翻 Y（像素 y=0 → NDC y=+1，浏览器按 canvas 顶行呈现），
            // 离屏不翻 Y（纹理未开 UNPACK_FLIP_Y_WEBGL，图片顶行在纹理 v=0，精灵 UV 也约定 v=0=顶行）。
            // WebGPU / Canvas2D 屏幕与离屏一致，统一翻 Y。
            bool flipY = true;
            if (Backend is WebGl20Backend)
            {
                if (RenderTargetCount == 0)
                {
                    flipY = true;
                }
                else
                {
                    flipY = false;
                }
            }
            else if (Backend is WebGpuBackend)
            {
                flipY = true;
            }
            else if (Backend is Canvas2DBackend)
            {
                flipY = true;
            }
            else
            {
                throw new NotSupportedException($"未知的渲染后端：{Backend.Name}");
            }

            if (orthographic)
            {
                if (flipY)
                {
                    return Matrix4x4.CreateOrthographicScreen(viewport.Width, viewport.Height);
                }
                else
                {
                    return Matrix4x4.CreateOrthographicOffCenter(0f, viewport.Width, 0f, viewport.Height, 0f, 1f);
                }
            }
            else
            {
                if (fovRadians <= 0f || fovRadians >= MathF.PI)
                    throw new ArgumentOutOfRangeException(nameof(fovRadians), "垂直视野角必须在 (0, π) 之间。");
                if (zNear <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(zNear), "近裁剪面必须大于 0。");
                if (zFar <= zNear)
                    throw new ArgumentOutOfRangeException(nameof(zFar), "远裁剪面必须大于近裁剪面。");

                float aspect = viewport.Height == 0 ? 1f : viewport.Width / (float)viewport.Height;
                Matrix4x4 perspective = Matrix4x4.CreatePerspectiveFieldOfView(fovRadians, aspect, zNear, zFar);
                // CreatePerspectiveFieldOfView 产出 Y 向上（M22>0）；翻 Y 时只取反 M22，
                // 与正交投影的屏幕/离屏 Y 方向保持一致（同样会反转绕序）。
                if (flipY) perspective.M22 = -perspective.M22;
                return perspective;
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
            AlignmentBufferList<UrpDrawData> draws,
            ShaderProperties[] materialProperties,
            int count)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            Backend.Draw2D_URP(material, texture, program, mvpMatrix, draws, materialProperties, count);

            _metrics._textureCount++;

            // Unity 模式逐物体一次 drawElements；Cocos 模式合并 VB 后每 MaxObjectsPerDraw 个物体一次 drawElements。
            int drawCalls = material.BatchParam.UrpMode == UrpMode.Unity
                ? count
                : (count + UrpDrawData.MaxObjectsPerDraw - 1) / UrpDrawData.MaxObjectsPerDraw;
            _metrics._drawCount += drawCalls;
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
