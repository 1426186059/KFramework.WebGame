namespace KFramework.MonoGame
{
    /// <summary>
    /// 音效的可控播放实例（对齐 MonoGame 的 <c>SoundEffectInstance</c>）。
    /// 由 <see cref="SoundEffect.CreateInstance"/> 创建，可独立控制播放/循环/音量/音高/声相。
    /// </summary>
    public sealed class SoundEffectInstance : IDisposable
    {
        private int _jsHandle_instance;
        private bool _disposed;

        internal SoundEffectInstance(int instanceId)
        {
            _jsHandle_instance = instanceId;
        }

        public bool IsLooped { get; set; }
        public float Volume { get; set; } = 1f;
        public float Pitch { get; set; } = 1f;
        public float Pan { get; set; }
        public SoundState State { get; private set; } = SoundState.Stopped;

        public void Play()
        {
            if (_jsHandle_instance == 0) return;   // 缓冲未解码

            JSBind_Audio.SetInstanceLoop(_jsHandle_instance, IsLooped);
            JSBind_Audio.SetInstanceVolume(_jsHandle_instance, Volume);
            JSBind_Audio.SetInstancePitch(_jsHandle_instance, Pitch);
            JSBind_Audio.SetInstancePan(_jsHandle_instance, Pan);
            JSBind_Audio.PlayInstance(_jsHandle_instance, Volume, Pitch, Pan, IsLooped);
            State = SoundState.Playing;
        }

        public void Stop()
        {
            if (_jsHandle_instance != 0) JSBind_Audio.StopInstance(_jsHandle_instance);
            State = SoundState.Stopped;
        }

        public void Pause()
        {
            if (_jsHandle_instance == 0 || State != SoundState.Playing) return;
            JSBind_Audio.PauseInstance(_jsHandle_instance);
            State = SoundState.Paused;
        }

        public void Resume()
        {
            if (_jsHandle_instance == 0 || State != SoundState.Paused) return;
            JSBind_Audio.ResumeInstance(_jsHandle_instance);
            State = SoundState.Playing;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_jsHandle_instance != 0)
            {
                JSBind_Audio.ReleaseInstance(_jsHandle_instance);
                _jsHandle_instance = 0;
            }
        }
    }
}
