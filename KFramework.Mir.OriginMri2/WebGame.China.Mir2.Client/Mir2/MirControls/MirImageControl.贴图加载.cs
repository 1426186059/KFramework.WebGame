using System;
using System.Threading;
using System.Threading.Tasks;
using Client.MirGraphics;
using KFramework.MonoGameExtend;   // Mir2OriginResource / DXManager 等

namespace Client.MirControls
{
    // MirImageControl 的贴图加载部分：图集、远程单图、manifest 单图的异步加载。
    // 所有加载入口都显式带 readable 参数——由上层控件的 PixelDetect 决定（开了像素命中检测
    // 才保留 CPU 像素副本供 GetData 读 alpha，否则省内存）。
    public partial class MirImageControl
    {
        private Mir2AtlasSheet _atlasSheet;
        public Mir2AtlasSheet AtlasSheet
        {
            get { return _atlasSheet; }
            set
            {
                if (_atlasSheet == value) return;
                _atlasSheet = value;
                OnLibraryChanged();
            }
        }

        private string _atlasFrame;
        public virtual string AtlasFrame
        {
            get { return _atlasFrame; }
            set
            {
                if (_atlasFrame == value) return;
                _atlasFrame = value;
                OnLibraryChanged();
            }
        }

        // —— 便捷加载入口：设一个字符串（支持 "sheet#frame" 或别名，见 Mir2AtlasLibrary.ResolveName），
        //    即自动异步加载该图集帧。同一图集的下载会被 Mir2AtlasLibrary 按 sheet key 去重（多控件共享一次），
        //    但每个控件各自持有完成事件 AtlasLoaded。加载完成后于主线程赋值并触发事件。
        private string _atlasNameKey;
        public string AtlasNameKey
        {
            get { return _atlasNameKey; }
            set
            {
                if (_atlasNameKey == value) return;
                _atlasNameKey = value;
                _ = LoadAtlasAsync(value);
            }
        }

        /// <summary>图集加载完成事件（主线程触发）：sender=本控件，e=EventArgs.Empty。</summary>
        public event EventHandler AtlasLoaded;

        private CancellationTokenSource _atlasCts;

        private async Task LoadAtlasAsync(string key)
        {
            // 取消上一次在途加载（重设 key / 切换资源时，避免旧结果覆盖新结果）。
            _atlasCts?.Cancel();
            _atlasCts?.Dispose();
            var cts = new CancellationTokenSource();
            _atlasCts = cts;
            var ct = cts.Token;

            if (string.IsNullOrWhiteSpace(key))
                return;

            var (sheetKey, frame) = Mir2AtlasLibrary.ResolveName(key);
            try
            {
                // 开了逐像素命中检测（PixelDetect）才要求图集保留 CPU 副本（readable），供 IsPixelOpaque 读 alpha。
                var sheet = await Mir2AtlasLibrary.GetSheetAsync(sheetKey, CancellationToken.None, EResLoadPriority.UI,
                    readable: PixelDetect);
                if (ct.IsCancellationRequested) return;

                AtlasSheet = sheet;
                if (!string.IsNullOrEmpty(frame))
                {
                    AtlasFrame = frame;
                }
                Redraw();
                ApplyAnchor();
                AtlasLoaded?.Invoke(this, EventArgs.Empty);
            }
            catch (TaskCanceledException) { }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                KFramework.MonoGame.PrintTool.LogError("[MirImageControl] AtlasNameKey 加载失败：" + ex);
            }
        }

        // —— 单张图远程加载：设一个图片 CDN 相对路径/URL，控件自动异步下载并解码为 Texture2D，
        //    绘制走 DrawControl 顶部已有的 Texture 通道（拉伸到 Size、按 ForeColour 着色）。
        //    可用于小地图/大地图等「按需远程取一张图」的场景。设 null/空串会清空 Texture。
        private string _imageUrl;
        public string ImageUrl
        {
            get { return _imageUrl; }
            set
            {
                if (_imageUrl == value) return;
                _imageUrl = value;
                _ = LoadRemoteImageAsync(value);
            }
        }

        // —— 按 manifest key 加载单图背景：设一个资源逻辑路径（如 resource/assets/gameui4/jpg/y_task_bg.png），
        //    控件自动经 manifest 解析成 CDN 哈希路径并异步下载解码为 Texture。等价于调用 SetManifestImageAsync，
        //    适合「用 manifest 资源当背景」的场景（区别于 ImageUrl 直接拼 CDN 相对路径会 404）。设 null/空串清空 Texture。
        private string _imageKey;
        public string ImageKey
        {
            get { return _imageKey; }
            set
            {
                if (_imageKey == value) return;
                _imageKey = value;
                _ = SetManifestImageAsync(value);
            }
        }

        /// <summary>远程单图加载完成事件（主线程触发）：sender=本控件，e=EventArgs.Empty。</summary>
        public event EventHandler RemoteImageLoaded;

        private CancellationTokenSource _remoteCts;

        private async Task LoadRemoteImageAsync(string url)
        {
            // 取消上一次在途加载（重设 url / 切换资源时，避免旧结果覆盖新结果）。
            _remoteCts?.Cancel();
            _remoteCts?.Dispose();
            var cts = new CancellationTokenSource();
            _remoteCts = cts;
            var ct = cts.Token;

            if (string.IsNullOrWhiteSpace(url))
            {
                Texture = null;
                Redraw();
                return;
            }

            try
            {
                // readable 由上层 PixelDetect 决定：开了像素命中检测才保留 CPU 副本。
                var tex = await Mir2OriginResource.GetTextureAsync(url, EResLoadPriority.UI, ct,
                    readable: PixelDetect);
                if (ct.IsCancellationRequested) return;
                Texture = tex;
                Redraw();
                ApplyAnchor();
                RemoteImageLoaded?.Invoke(this, EventArgs.Empty);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                //KFramework.MonoGame.PrintTool.LogError("[MirImageControl] ImageUrl 加载失败：" + url + " -> " + ex);
            }
        }

        /// <summary>按 manifest key 加载远程单图（如 gameui4/jpg/*.jpg 这类独立 jpg 底图）。
        /// 与 ImageUrl 的区别：ImageUrl 直接把 url 当路径拼到资源根，在 CDN 上会 404；
        /// 本方法经 Mir2AtlasManifest 把 key 解析成 CDN 哈希布局路径 resource/{hash前2}/{hash}_{s}.ext 再下载。
        /// 复用 _remoteCts 取消上一次在途加载，避免旧结果覆盖新结果。</summary>
        public async Task SetManifestImageAsync(string key)
        {
            _remoteCts?.Cancel();
            _remoteCts?.Dispose();
            var cts = new CancellationTokenSource();
            _remoteCts = cts;
            var ct = cts.Token;

            if (string.IsNullOrWhiteSpace(key))
            {
                Texture = null;
                Redraw();
                return;
            }

            try
            {
                if (Mir2OriginResource.Manifest == null)
                    await Mir2OriginResource.LoadManifestAsync(ct);
                // readable 由上层 PixelDetect 决定：开了像素命中检测才保留 CPU 副本。
                var tex = await Mir2OriginResource.GetManifestAssetTextureAsync(key, EResLoadPriority.UI, ct: ct,
                    readable: PixelDetect);
                if (ct.IsCancellationRequested) return;
                Texture = tex;
                Redraw();
                ApplyAnchor();
                RemoteImageLoaded?.Invoke(this, EventArgs.Empty);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                KFramework.MonoGame.PrintTool.LogError("[MirImageControl] manifest 图片加载失败：" + key + " -> " + ex);
            }
        }
    }
}
