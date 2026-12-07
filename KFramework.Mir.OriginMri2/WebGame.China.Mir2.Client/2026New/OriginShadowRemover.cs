using KFramework.MonoGame;

/// <summary>阴影方案：控制"是否清除模型自带烘焙阴影点"以及"是否绘制自定义阴影"。</summary>
public enum OriginShadowMode
{
    /// <summary>正常阴影：保留模型图集里自带的烘焙阴影点阵（原版行为，可能有忽黑忽淡问题）。</summary>
    Normal,
    /// <summary>不显示阴影：清掉自带阴影点，也不画自定义阴影，脚下完全干净。</summary>
    None,
    /// <summary>自定义阴影（默认）：清掉自带阴影点，另画一份半透明阴影（不受动作帧/地板底色影响）。</summary>
    Custom
}

/// <summary>
/// 阴影处理器：三档开关 + 去掉原始传奇模型图集里"烘焙阴影点阵"。
///
/// ===== 问题根因（实测确认，非猜测）=====
/// 1) 原始传奇的玩家身体模型图集（如 9001，CDN: model/9001/9001010.png 等）里，帧的脚部
///    自带一块"抖动阴影"：由不透明黑点 RGB(16,8,8,255) 与全透明点 RGB(76,105,113,0)
///    交替组成（用点阵模拟半透明）。它不是 alpha 混合，而是不透明像素"盖"在画面上。
/// 2) 这块阴影点数随【动作帧】剧烈变化——同方向 站1105点 / 走1651 / 跑1919 / 攻2104 / 死2731，
///    因为每个动作图集含多帧（站4/走6/跑6/攻6/死8），每帧各带一块阴影贴在图集不同位置。
///    走动/转身切换帧时，阴影覆盖量跟着变 → 忽黑忽淡。
/// 3) 叠的【地板底下】也影响观感：浅棕土地(214,184,116)上黑点对比强看着正常；樱花树影
///    等深色地板(约30,26,24)与黑点(16,8,8)亮度接近，阴影被淹没看着"特别淡"；中等深色底
///    对比最强看着"特别黑"。这是贴图本身决定的，不是引擎重复绘制、不是 cover、不是昼夜灯光。
///
/// ===== 原版怎么做 =====
/// 原版 JS（main10.25341.1.min.js 的 Shadow 类）把身体帧染黑、套 ShadowMatrix
/// （斜率 tan(-20°)≈-0.364 的水平斜切 + 垂直压扁 0.5）投到地面，shader alpha=0.6，
/// 且【没有】把图集里那块烘焙点阵当阴影显示。所以原版阴影不受动作帧点数/底色影响。
///
/// ===== 本类做法 =====
/// Remove 在纹理加载后把 RGB(16,8,8) 的像素 alpha 精确清零（不动 CDN 原文件、不动角色本体
/// 其它颜色），让自带阴影点彻底不参与绘制。扫描确认：RGB(16,8,8) 是全图唯一阴影色，
/// 角色轮廓/描边是 (29,24,24)/(53,49,41) 等其它深色，不会误伤；且只出现在身体模型图集，
/// 头发/武器/衣服图集没有。纹理以 readable:true 加载（否则 GetData 无 CPU 副本会抛异常）。
///
/// 三档：Normal 保留原样；None 清掉自带点阵、不画阴影；Custom（默认）清掉自带点阵 + 由
/// Mir2OriginObjectLibrary.DrawCustomShadow 按原版 ShadowMatrix 画一份半透明阴影
/// （玩家/怪物/NPC 都有）。另：Custom 档下鸡（model 4160，写死）额外画一层
/// IndependentShadowTexture 独立椭圆阴影，形成"椭圆 + 自定义"两层叠加（对齐原版观感）；
/// 角色/NPC/其它怪物仍只有自定义阴影一层。改档需重新进图/重启：图集有缓存，ShouldRemove 是加载时判断。
/// </summary>
public static class OriginShadowRemover
{
    /// <summary>阴影方案开关。默认 Custom（自定义阴影），改档需重新进图/重启（图集有缓存）。</summary>
    public static OriginShadowMode Mode = OriginShadowMode.Custom;

    /// <summary>鸡的 model 号，写死判断：Custom 档下鸡额外画一层独立椭圆阴影。</summary>
    public const int ChickenModel = 4160;

    private const byte ShadowR = 16;
    private const byte ShadowG = 8;
    private const byte ShadowB = 8;

    /// <summary>是否需要清掉自带阴影点（Normal 档保留原样）。</summary>
    public static bool ShouldRemove => Mode != OriginShadowMode.Normal;

    /// <summary>是否绘制自定义阴影（仅 Custom 档：身体帧染黑+斜切矩阵）。</summary>
    public static bool ShouldDrawCustom => Mode == OriginShadowMode.Custom;

    /// <summary>
    /// Custom 档下该对象是否额外画独立椭圆阴影（写死：只有鸡 model 4160）。
    /// 鸡是"独立椭圆 + 自定义"两层叠加；角色/NPC/其它怪物只有自定义阴影一层。
    /// </summary>
    public static bool ShouldDrawChickenEllipse(Mir2ObjectKind kind, int model)
    {
        return Mode == OriginShadowMode.Custom && kind == Mir2ObjectKind.Monster && model == ChickenModel;
    }

    /// <summary>
    /// 把纹理里所有 RGB(16,8,8) 的像素 alpha 清零。
    /// 无匹配像素时不写回（避免无谓的整纹理上传）；异常只记录、不影响图集加载。
    /// </summary>
    public static void Remove(Texture2D tex, string tag)
    {
        if (!ShouldRemove || tex == null || tex.Width <= 0 || tex.Height <= 0) return;

        try
        {
            byte[] rgba = new byte[tex.Width * tex.Height * 4];
            tex.GetData(rgba);
            int cleared = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i] == ShadowR && rgba[i + 1] == ShadowG && rgba[i + 2] == ShadowB && rgba[i + 3] != 0)
                {
                    rgba[i + 3] = 0;
                    cleared++;
                }
            }
            if (cleared > 0)
            {
                tex.SetData(rgba);
                KFramework.MonoGame.PrintTool.Log($"[OriginShadowRemover] cleared {cleared} shadow px: {tag}");
            }
        }
        catch (System.Exception ex)
        {
            KFramework.MonoGame.PrintTool.Log($"[OriginShadowRemover] skip {tag}: {ex.Message}");
        }
    }
}
