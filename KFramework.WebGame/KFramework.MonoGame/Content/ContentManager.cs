using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    public sealed class ContentManager : IDisposable
    {
        /// <summary>全局默认实例。通常由 <see cref="Game"/> 在构造时创建并赋值，退出时释放；
        /// 业务侧（如 <c>KSceneMgr.Game.Content</c> 旧写法）应改用本静态字段访问。</summary>
        private static ContentManager _Default;
        public static ContentManager Default 
        {
            get
            {
                if (_Default == null)
                {
                    _Default = new ContentManager();
                }
                return _Default;
            }
        }

        private readonly HttpClient _http;
        private readonly AssetBundleManager _manager;
        private readonly string _rootDir;

        public ContentManager(
            string root = "hot_update_res",
            string BaseURL = null)
        {
            ArgumentNullException.ThrowIfNull(root);
            _rootDir = root.TrimEnd('/');

            string baseUri = BaseURL;
            if (string.IsNullOrWhiteSpace(BaseURL))
            {
                baseUri = HTML_Window.GetBaseUri();
            }

            Uri? baseAddress = null;
            if (!string.IsNullOrWhiteSpace(baseUri))
            {
                if (!Uri.TryCreate(baseUri, UriKind.Absolute, out baseAddress))
                {
                    PrintTool.LogError($"ContentManager: BaseURL: ori: {BaseURL} now: {baseUri}   is not a valid absolute URI.");
                    throw new Exception();
                }
            }

            _http = new HttpClient { BaseAddress = baseAddress };
            _http.Timeout = TimeSpan.FromMinutes(5);
            _manager = new AssetBundleManager(_http, _rootDir);
        }

        /// <summary>已加载的 Bundle 逻辑名。</summary>
        public IReadOnlyList<string> LoadedBundles => _manager.LoadedBundles;

        public Task<bool> HasBundleCacheAsync(string bundleFile, CancellationToken cancellationToken = default)
        {
            return _manager.IsBundleCachedAsync(bundleFile, cancellationToken);
        }
        
        public AssetBundle? GetBundle(string bundleName, bool strict = true)
        {
            return _manager.GetBundle(bundleName, strict);
        }

        public bool TryGetBundle(string bundleName, out AssetBundle? bundle, bool strict = true)
        {
            return _manager.TryGetBundle(bundleName, out bundle, strict);
        }

        
        public async Task LoadManifestAsync(CancellationToken cancellationToken = default)
        { 
            await _manager.FetchManifestAsync(cancellationToken).ConfigureAwait(false);
        }

        public async Task LoadAsync(IProgress<float>? progress = null, CancellationToken cancellationToken = default)
        { 
             await _manager.LoadAllAsync(progress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<AssetBundle> LoadBundleAsync(
            string bundleName,
            CancellationToken cancellationToken = default,
            IProgress<float>? progress = null,
            bool strict = true)
        { 
            return await _manager.LoadBundleAsync(bundleName, cancellationToken, progress, strict).ConfigureAwait(false);
        }

        /// <summary>异步并发加载多个 AssetBundle（单个失败不影响其余，逐包上报进度 0~1）。</summary>
        public async Task<IReadOnlyList<AssetBundle>> LoadBundlesAsync(
            IEnumerable<string> bundleNames,
            CancellationToken cancellationToken = default,
            IProgress<float>? progress = null)
        {
            return await _manager.LoadBundlesAsync(bundleNames, cancellationToken, progress).ConfigureAwait(false);
        }

        /// <summary>卸载一个已加载的 Bundle（释放其 zip 流；正在使用的纹理/字节请自行管理）。</summary>
        public void UnloadBundle(string bundleName)
        {
            _manager.UnloadBundle(bundleName);
        }
        
        private string ResolveRooted(string path)
        { 
            return Uri.TryCreate(path, UriKind.Absolute, out _) ? path : $"{_rootDir}/{path.TrimStart('/')}";
        }

        /// <param name="priority">加载优先级（数值越大越优先，0 = 普通），经 ContentLoadScheduler 调度，避免并发打满。</param>
        public async Task<string> LoadTextAsync(string relativePath, Caching mCacheInstance = null, int priority = 0, CancellationToken cancellationToken = default)
        {
            byte[] data = await ContentFunc.LoadCacheOrDownloadAsync(_http, ResolveRooted(relativePath), mCacheInstance, priority, cancellationToken).ConfigureAwait(false);
            return ContentFunc.DecodeUtf8(data);
        }

        /// <summary>按资源根(root)异步加载任意字节流（不走内容包）。先查本地 Cache Storage，未命中则远程下载并写回，下次直接命中本地缓存。</summary>
        /// <param name="priority">加载优先级（数值越大越优先，0 = 普通）。底图等关键资源建议给较大的值，避免被大文件堵住。</param>
        public async Task<byte[]> LoadBytesAsync(string relativePath, Caching mCacheInstance = null, int priority = 0, CancellationToken cancellationToken = default)
        { 
            // 默认走 JS fetch 链路（绕开 .NET WASM HttpClient 对大响应体极慢的问题），
            // 内部在模块不可用时自动回退 HttpClient。
            return await ContentFunc.LoadCacheOrDownloadAsync(_http, ResolveRooted(relativePath), mCacheInstance, priority, cancellationToken).ConfigureAwait(false);
        }

        public async Task<Texture2D> LoadTexture2DAsync(string relativePath, Caching mCacheInstance = null, int priority = 0, TextureImportSetting importSetting = null, CancellationToken cancellationToken = default)
        {
            byte[] data = await ContentFunc.LoadCacheOrDownloadAsync(_http, ResolveRooted(relativePath), mCacheInstance, priority, cancellationToken).ConfigureAwait(false);
            // 下载返回 null（资源缺失/404/网络错）：直接返回 null，交给上层 LoadSheetAsync 走 tex==null 的
            // 404 优雅处理（标记缺失 + 回落），而不是在下面的 new ArraySegment<byte>(data) 抛 ArgumentNull("array")。
            if (data == null) return null;
            return await LoadTexture2DAsync(data, importSetting).ConfigureAwait(false);
        }

        // 全局自增 token：JS 端 _decodeCache 是跨所有 C# 实例共享的全局 Map，token 必须全局唯一，
        // 否则不同实例从 0 自增会撞 key；用 static 计数器保证每请求一个唯一 token，隔离 decode/getImageData 配对。
        private static int _decodeTexture2DToken;
        public async Task<Texture2D> LoadTexture2DAsync(byte[] data, TextureImportSetting importSetting = null)
        {
            int token = ++_decodeTexture2DToken;
            int packed = await JSBind_Texture.DecodeImageToRgbaAsync1(new ArraySegment<byte>(data), token).ConfigureAwait(false);
            if (packed < 0)
                throw new InvalidOperationException("图片解码失败：浏览器原生解码器返回失败。");
            int w = packed >> 16;
            int h = packed & 0xFFFF;
            if (w <= 0 || h <= 0) throw new InvalidOperationException("图片解码失败：尺寸无效。");
            byte[] pixels = JSBind_Texture.GetImageData(token);
            GraphicsDevice device = Game.Current.GraphicsDevice;
            // 字节解码的路径固定是 RGBA8（Default.Format = Color）；格式由 importSetting 决定。
            return device.CreateTexture(w, h, pixels, importSetting ?? TextureImportSetting.Default);
        }

        public void Dispose()
        {
            _manager.Dispose();
            _http.Dispose();
        }
    }
}
