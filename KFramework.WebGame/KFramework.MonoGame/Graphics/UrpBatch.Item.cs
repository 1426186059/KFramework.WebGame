using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 单个待绘制的 URP 物体。照 <see cref="SpriteBatchItem"/>：
    /// 逐物体常量在 <see cref="UrpBatch.Draw"/> 时就算好，Flush 时只拷进 <see cref="AlignmentBufferList{UrpDrawData}"/> 的指针槽位；
    /// 用 SortKey + Order 实现 <see cref="IComparable{T}"/>，让 <c>Array.Sort</c> 直接排（同键保持原始次序），
    /// 并由 <see cref="UrpBatch"/> 以对象池复用，每帧零分配。
    /// </summary>
    internal sealed class UrpBatchItem : IComparable<UrpBatchItem>
    {
        public Texture2D? Texture;
        public UrpDrawData Data;
        public ShaderPropertyBlock? Properties;
        public float SortKey;
        public int Order;

        public void Reset()
        {
            this.Texture = null;
            this.Properties = null;
        }

        /// <summary>填好本次绘制的逐物体常量与排序键（与 <see cref="SpriteBatch.Draw"/> 参数语义一致）。</summary>
        public void Set(Texture2D texture, RectangleF? targetRectangle, Rectangle? sourceRectangle, Color color,
                        float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float sortKey, int order,
                        ShaderPropertyBlock? properties)
        {
            Rectangle source = sourceRectangle ?? new Rectangle(0, 0, texture.Width, texture.Height);
            Vector2 position = targetRectangle.HasValue ? new Vector2(targetRectangle.Value.X, targetRectangle.Value.Y) : Vector2.Zero;
            float w = (targetRectangle?.Width ?? source.Width) * scale.X;
            float h = (targetRectangle?.Height ?? source.Height) * scale.Y;

            // 照 SpriteBatch：origin 是源纹理上的像素锚点，按 源尺寸 → 实际尺寸 的比例放大后再定位。
            origin = new Vector2(source.Width == 0 ? 0f : origin.X * w / source.Width, source.Height == 0 ? 0f : origin.Y * h / source.Height);

            // UV（含图集 Bounds 偏移与翻转）：与 SpriteBatch 共用同一份实现。
            SpriteBatch.ComputeUv(texture, sourceRectangle, effects, out Vector2 uvTL, out Vector2 uvBR);

            Texture = texture;
            Data = new UrpDrawData
            {
                ObjectToWorld = GpuInstance.CreateObjectToWorld(position, origin, new Vector2(w, h), rotation),
                // 翻转已体现在 uvTL / uvBR 的交换里：UV 尺寸写成负值，着色器插值方向自然就反了。
                UvRect = new Vector4(uvTL.X, uvTL.Y, uvBR.X - uvTL.X, uvBR.Y - uvTL.Y),
                Tint = new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f),
            };
            Properties = properties;
            SortKey = sortKey;
            Order = order;
        }

        public int CompareTo(UrpBatchItem? other)
        {
            if (other is null)
            {
                return 1;
            }
            int byKey = SortKey.CompareTo(other.SortKey);
            if (byKey != 0)
            {
                return byKey;
            }
            return Order.CompareTo(other.Order);
        }
    }
}
