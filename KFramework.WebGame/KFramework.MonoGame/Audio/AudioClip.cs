namespace KFramework.MonoGame
{
    /// <summary>对齐 UnityEngine.AudioDataLoadState：音频数据的加载状态。</summary>
    public enum AudioDataLoadState
    {
        Unloaded,
        Loading,
        Loaded,
        Failed,
    }

    /// <summary>对齐 UnityEngine.AudioClipLoadType：音频资产的加载方式。</summary>
    public enum AudioClipLoadType
    {
        DecompressOnLoad,
        CompressedInMemory,
        Streaming,
    }

    /// <summary>
    /// 音频资产（对齐 UnityEngine.AudioClip）：对应浏览器 decodeAudioData 解码出的 AudioBuffer。
    /// <para>本类只描述资产，不负责播放；播放由 <see cref="AudioSource"/> 负责，与 Unity 的 Clip / Source 分工一致。</para>
    /// <para>当前 WebAudio 绑定未暴露 PCM 采样率、声道数与采样点数据，因此 frequency / channels / samples / GetData / SetData 暂不可用；
    /// PlayDelayed / PlayScheduled 等调度 API 也需后端扩展后再补齐。</para>
    /// </summary>
    public sealed class AudioClip : IDisposable
    {
        private readonly SoundEffect _effect;
        private bool _disposed;

        internal AudioClip(string name, SoundEffect effect)
        {
            this.name = name;
            _effect = effect;
        }

        /// <summary>Unity: AudioClip.name。资产名，仅作标识，不参与后端查找。</summary>
        public string name { get; }

        /// <summary>Unity: AudioClip.length。音频时长（秒）；尚未解码完成时返回 0。</summary>
        public float length
        {
            get
            {
                if (!IsLoaded) return 0f;
                if (_effect.Duration > TimeSpan.Zero) return (float)_effect.Duration.TotalSeconds;
                return JSBind_Audio.GetDuration(_effect.Handle);
            }
        }

        /// <summary>Unity: AudioClip.samples。当前后端未暴露采样点数量，返回 0。</summary>
        public int samples => 0;

        /// <summary>Unity: AudioClip.channels。当前后端未暴露声道数，返回 0。</summary>
        public int channels => 0;

        /// <summary>Unity: AudioClip.frequency。当前后端未暴露采样率，返回 0。</summary>
        public int frequency => 0;

        /// <summary>Unity: AudioClip.loadState。解码完成即 Loaded；提交字节后仍在解码则为 Loading。</summary>
        public AudioDataLoadState loadState => _disposed ? AudioDataLoadState.Unloaded
            : IsLoaded ? AudioDataLoadState.Loaded
            : AudioDataLoadState.Loading;

        /// <summary>Unity: AudioClip.loadType。decodeAudioData 一次性完整解码，等价于 DecompressOnLoad。</summary>
        public AudioClipLoadType loadType => AudioClipLoadType.DecompressOnLoad;

        /// <summary>浏览器侧 AudioBuffer 是否已解码完成。</summary>
        public bool isReady => IsLoaded;

        /// <summary>底层音频缓冲，供 AudioSource 创建播放实例。</summary>
        internal SoundEffect Effect => _effect;

        private bool IsLoaded => !_disposed && JSBind_Audio.IsLoaded(_effect.Handle);

        /// <summary>提交编码字节并开始异步解码；不等待完成，可随后查询 loadState / isReady。</summary>
        public static AudioClip FromBytes(string name, byte[] data)
        {
            return new AudioClip(name, SoundEffect.FromBytes(data));
        }

        /// <summary>提交编码字节并等待解码完成，返回可用的 Clip。</summary>
        public static async Task<AudioClip> LoadAsync(string name, byte[] data)
        {
            return new AudioClip(name, await SoundEffect.LoadAsync(data));
        }

        /// <summary>经 ContentManager 下载音频字节后开始解码；不等待解码完成。</summary>
        public static AudioClip FromURL(string name, string url, ContentManager? contentManager = null)
        {
            return new AudioClip(name, SoundEffect.FromURL(url, contentManager!));
        }

        /// <summary>Unity: AudioClip.LoadAudioData。decodeAudioData 已自动开始，返回当前是否加载完成。</summary>
        public bool LoadAudioData()
        {
            return isReady;
        }

        /// <summary>Unity: AudioClip.UnloadAudioData。当前不支持单独卸载缓冲，返回 false；释放请用 Dispose。</summary>
        public bool UnloadAudioData()
        {
            return false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _effect.Dispose();
        }
    }
}
