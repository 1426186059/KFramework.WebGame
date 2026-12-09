using System;

// Mir2OriginResource 的缺失冷却实例：key 恒为调用方传入的原样 relativePath（不做 Norm）。
// 三个基础取数方法（见 Mir2OriginResource.基础加载方法.cs）在入口判断、失败时记录；
// 通用实现见 Mir2MissingThrottle.cs，上层按业务 key 各持一个实例。
public static partial class Mir2OriginResource
{
    public const long MissingTtlMs = Mir2MissingThrottle<string>.DefaultTtlMs;

    /// <summary>资源层共用的缺失节流实例，路径大小写不敏感。</summary>
    public static readonly Mir2MissingThrottle<string> Missing =
        new(StringComparer.OrdinalIgnoreCase, MissingTtlMs);
}
