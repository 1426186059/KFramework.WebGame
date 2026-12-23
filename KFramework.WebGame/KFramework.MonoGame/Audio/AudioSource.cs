namespace KFramework.MonoGame
{
    /// <summary>
    /// 音频播放器（对齐 UnityEngine.AudioSource）：持有播放实例句柄，可独立控制播放、循环、音量、音高与声相。
    /// <para>与 Unity 的分工一致：<see cref="AudioClip"/> 是资产，<see cref="AudioSource.clip"/> 指定要播放的资产。</para>
    /// <para>当前 WebAudio 后端只提供 2D 播放：panStereo 映射到声相，spatialBlend 仅记录不参与 3D 空间化；
    /// time / timeSamples / PlayDelayed / PlayScheduled / 3D 衰减等需要后端扩展。</para>
    /// </summary>
    public sealed class AudioSource : IDisposable
    {
        private AudioClip? _clip;
        private int _jsHandle_instance;
        private SoundState _state = SoundState.Stopped;
        private float _volume = 1f;
        private float _pitch = 1f;
        private float _panStereo;
        private float _spatialBlend;
        private bool _loop;
        private bool _mute;
        private bool _disposed;

        /// <summary>Unity: AudioSource.clip。切换 clip 会停止并释放旧播放实例。</summary>
        public AudioClip? clip
        {
            get => _clip;
            set
            {
                if (ReferenceEquals(_clip, value)) return;
                Stop();
                ReleaseInstance();
                _clip = value;
                if (_clip is not null && _clip.isReady && playOnAwake) Play();
            }
        }

        /// <summary>Unity: AudioSource.volume（0~1）。运行中修改会立即下发。</summary>
        public float volume
        {
            get => _volume;
            set
            {
                _volume = Math.Clamp(value, 0f, 1f);
                ApplyState();
            }
        }

        /// <summary>Unity: AudioSource.pitch（播放速率）。运行中修改会立即下发。</summary>
        public float pitch
        {
            get => _pitch;
            set
            {
                _pitch = value;
                ApplyState();
            }
        }

        /// <summary>Unity: AudioSource.loop。运行中修改会立即下发。</summary>
        public bool loop
        {
            get => _loop;
            set
            {
                _loop = value;
                ApplyState();
            }
        }

        /// <summary>Unity: AudioSource.mute。静音不停止播放，只把实例音量置 0。</summary>
        public bool mute
        {
            get => _mute;
            set
            {
                _mute = value;
                ApplyState();
            }
        }

        /// <summary>Unity: AudioSource.playOnAwake。设置已就绪的 clip 时自动播放。</summary>
        public bool playOnAwake { get; set; }

        /// <summary>Unity: AudioSource.panStereo（-1 左 / 0 中 / 1 右）。运行中修改会立即下发。</summary>
        public float panStereo
        {
            get => _panStereo;
            set
            {
                _panStereo = Math.Clamp(value, -1f, 1f);
                ApplyState();
            }
        }

        /// <summary>Unity: AudioSource.spatialBlend（0=2D / 1=3D）。当前仅记录，后端无 3D 空间化。</summary>
        public float spatialBlend
        {
            get => _spatialBlend;
            set => _spatialBlend = Math.Clamp(value, 0f, 1f);
        }

        /// <summary>Unity: AudioSource.isPlaying。暂停时返回 false。</summary>
        public bool isPlaying => _state == SoundState.Playing
            && _jsHandle_instance != 0
            && JSBind_Audio.IsInstancePlaying(_jsHandle_instance);

        /// <summary>Unity: AudioSource.time。当前后端未暴露播放位置，返回 0。</summary>
        public float time => 0f;

        /// <summary>Unity: AudioSource.timeSamples。当前后端未暴露播放位置，返回 0。</summary>
        public int timeSamples => 0;

        /// <summary>Unity: AudioSource.Play。播放当前 clip；未解码完成时记录错误并丢弃。</summary>
        public void Play()
        {
            if (_disposed) return;
            if (!EnsureInstance())
            {
                PrintTool.LogError("[AudioSource] 播放被丢弃：clip 未就绪，请用 AudioClip.LoadAsync 等待解码。");
                return;
            }
            ApplyState();
            JSBind_Audio.PlayInstance(_jsHandle_instance, EffectiveVolume, _pitch, _panStereo, _loop);
            _state = SoundState.Playing;
        }

        /// <summary>Unity: AudioSource.Stop。停止并回到开头，可再次 Play。</summary>
        public void Stop()
        {
            if (_jsHandle_instance != 0) JSBind_Audio.StopInstance(_jsHandle_instance);
            _state = SoundState.Stopped;
        }

        /// <summary>Unity: AudioSource.Pause。保留播放位置。</summary>
        public void Pause()
        {
            if (_jsHandle_instance == 0 || _state != SoundState.Playing) return;
            JSBind_Audio.PauseInstance(_jsHandle_instance);
            _state = SoundState.Paused;
        }

        /// <summary>Unity: AudioSource.UnPause。从暂停处继续播放。</summary>
        public void UnPause()
        {
            if (_jsHandle_instance == 0 || _state != SoundState.Paused) return;
            JSBind_Audio.ResumeInstance(_jsHandle_instance);
            _state = SoundState.Playing;
        }

        /// <summary>Unity: AudioSource.PlayOneShot。一次性播放，不影响当前 clip 的循环播放。</summary>
        public void PlayOneShot(AudioClip? clip, float volumeScale = 1f)
        {
            if (_disposed || clip is null) return;
            clip.Effect.Play(Math.Clamp(EffectiveVolume * volumeScale, 0f, 1f), _pitch, _panStereo);
        }

        /// <summary>Unity: AudioSource.PlayClipAtPoint。当前后端无 3D 空间化，position 仅保留参数形态。</summary>
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume = 1f)
        {
            _ = position;
            if (clip is null) return;
            clip.Effect.Play(Math.Clamp(volume, 0f, 1f), 1f, 0f);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
            ReleaseInstance();
            _clip = null;
        }

        private float EffectiveVolume => _mute ? 0f : _volume;

        private bool EnsureInstance()
        {
            if (_jsHandle_instance != 0) return true;
            if (_clip is null || !_clip.isReady) return false;
            _jsHandle_instance = JSBind_Audio.CreateInstance(_clip.Effect.Handle);
            if (_jsHandle_instance == 0) return false;
            _state = SoundState.Stopped;
            return true;
        }

        private void ApplyState()
        {
            if (_jsHandle_instance == 0) return;
            JSBind_Audio.SetInstanceVolume(_jsHandle_instance, EffectiveVolume);
            JSBind_Audio.SetInstancePitch(_jsHandle_instance, _pitch);
            JSBind_Audio.SetInstancePan(_jsHandle_instance, _panStereo);
            JSBind_Audio.SetInstanceLoop(_jsHandle_instance, _loop);
        }

        private void ReleaseInstance()
        {
            if (_jsHandle_instance != 0)
            {
                JSBind_Audio.ReleaseInstance(_jsHandle_instance);
                _jsHandle_instance = 0;
            }
            _state = SoundState.Stopped;
        }
    }
}
