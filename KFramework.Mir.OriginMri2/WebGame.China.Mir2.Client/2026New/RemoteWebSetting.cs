// Web 部署相关配置集中地。
//
// 桌面端这些本是「随安装环境变化、需要运行时从服务器下发的配置」（资源服务器地址、游戏 WS 网关、
// 语言包地址等）。Web 端没有「本地」概念，全部集中写死在此处：部署时只改这一个文件即可，
// 不需要 remote-config.json。
//
// 各字段即是「内置默认」；语言包等需要运行时拉取的内容，下载失败时回退到代码内置值。

public static class RemoteWebSetting
{
    // 原始传奇资源（模型/图集/地图瓦片/图标/音效）的基址。默认指向同一个本地资源服务器，
    // 根 = 仓库根 Mir2Res/（见 Tools/资源服务器/start-assets.bat）。
    // 客户端取数路径与线上 CDN 完全相同（版本段/哈希路径），目录布局差异由资源服务器映射，
    // 所以切回线上 CDN 只需把这里改成 "https://cdn.yscq-wy.yscq.com/fugu_20201203"。
    public const string OriginResBaseUrl = "http://127.0.0.1:5080/";

    // 游戏 WS 网关（原 Settings.IPAddress:Port）。Web 下连接地址由部署决定，不从本地 ini 取。
    public const string GameServerUrl = "ws://127.0.0.1:8000";

    // 语言包相对地址（相对 LibBaseUrl）。语言包已移到 Mir2Res/MyRes/Localization/，
    // 例如 Chinese.json -> <LibBaseUrl>MyRes/Localization/Chinese.json。
    // 启动时会尝试从此处下载默认词库覆盖代码内置默认；下载失败则保留代码内置默认。
    public const string LanguageBaseRootDir = "MyRes/Localization/";

    public static async Task Load()
    {
        await LanguageMgr.LoadLanguageAsync(Client.Settings.Language + ".json");
    }
}
