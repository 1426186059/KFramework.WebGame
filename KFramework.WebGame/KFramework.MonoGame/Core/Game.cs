namespace KFramework.MonoGame
{
    /// <summary>
    /// 游戏宿主。用法与 MonoGame 完全一致：继承它，重写 <see cref="Initialize"/> /
    /// <see cref="LoadContent"/> / <see cref="Update"/> / <see cref="Draw"/>，
    /// 然后在 Main 里 <c>await game.RunAsync()</c>。
    /// 在浏览器上主循环由 requestAnimationFrame 驱动，因此 Run 不会阻塞线程。
    /// </summary>
    public abstract partial class Game : IDisposable
    {
        public static Game? Current { get; private set; }

        private readonly TaskCompletionSource _exitSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private const double MaxElapsedSeconds = 0.333;
        private double _lastTimestamp = -1;
        private TimeSpan _totalGameTime;

        /// <summary>固定步长模式下累计的“未消费时间”，达到一个 TargetElapsedTime 就跑一次 Update。</summary>
        private double _accumulator;

        /// <summary>固定步长模式下单帧最多模拟次数，防止卡顿后螺旋死亡（一次性补太多步拖死主线程）。</summary>
        private const int MaxStepsPerFrame = 5;

        /// <summary>主循环限帧：每 _frameInterval 个 rAF 才真正推进一帧（C# 层实现，供 captureFramerate 使用）。</summary>
        private int _frameInterval = 1;
        private int _frameSkipCounter;

        private bool _initialized;
        private bool _frameFaulted;
        private bool _disposed;

        public GraphicsDevice GraphicsDevice { get; private set; }

        public static SpriteBatch SpriteBatch { get; private set; } = null!;

        public GameWindow Window { get; private set; }

        public GameComponentCollection Components { get; }

        /// <summary>
        /// 创建游戏宿主（设备不在构造里建，照 MonoGame 在 Run 进入 Initialize 之前建）。
        /// 后端 / 画布 / 抗锯齿这类"建上下文时定死、之后改不了"的参数由 <paramref name="initSetting"/> 一次给全；
        /// 不传则用 <see cref="EngineInitSetting.Default"/>。
        /// </summary>
        protected Game(EngineInitSetting? initSetting = null)
        {
            if (Current != null)
            {
                throw new InvalidOperationException("Game.Current 已存在，不能重复创建 Game 实例。");
            }
            Current = this;

            EngineInitSetting = initSetting ?? global::KFramework.MonoGame.EngineInitSetting.Default;
            // JS 引擎设置（纹理解码方案 / 解码选项）必须早于任何纹理加载写进 TS 全局：
            // 纹理解码模块从 TS 全局读设置，不逐次透传参数。
            EngineInitSetting.JSEngine.Apply();
            _ = new HTML_Canvas(EngineInitSetting.CanvasSelector);
            Components = new GameComponentCollection();
        }

        /// <summary>启动主循环；返回的 Task 在 <see cref="Exit"/> 后完成。</summary>
        public async Task RunAsync()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!_initialized)
            {
                try
                {
                    if (GraphicsDevice == null)
                    {
                        await CreateDeviceAsync();
                    }

                    JSBind_GameUpdate.Current = this;
                    Input_GameFrameData.WindowSizeChanged += OnWindowSizeChanged;
                    Input_GameFrameData.WindowFocusChanged += OnWindowFocusChanged;

                    Components.Initialize();
                    Initialize();
                    await Components.LoadContentAsync().ConfigureAwait(false);
                    await LoadContentAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // 初始化阶段的异常必须能完整看到，否则浏览器只会表现为"白屏"
                    Console.Error.WriteLine($"[KFramework.MonoGame] 初始化失败：{ex}");
                    throw;
                }
                _initialized = true;
            }

            JSBind_GameUpdate.StartRenderLoop();
            await _exitSignal.Task;
        }

        /// <summary>
        /// 异步创建设备并搭建窗口（照 MonoGame 的 DoInitialize：Run 进入 Initialize 之前建好设备）。
        /// WebGPU 走 <see cref="GraphicsDevice.CreateAsync(GraphicsBackendKind, bool, bool)"/>（不支持时回落 WebGL 2.0），
        /// WebGL 2.0 / Canvas2D 走同步构造（它们的初始化本来就是同步的）。
        /// <para>
        /// 画布抗锯齿开关来自后端专属的启动期设置（<see cref="EngineInitSetting.WebGLSetting.Antialias"/> /
        /// <see cref="EngineInitSetting.WebGPUSetting.Multisampling"/>）：它只能在建上下文时定死；
        /// 运行期可变的呈现参数由 <see cref="EngineRuntimeSetting"/> 持有，这里建完设备立即应用一次。
        /// </para>
        /// </summary>
        private async Task CreateDeviceAsync()
        {
            bool antialias = EngineInitSetting.Backend switch
            {
                GraphicsBackendKind.WebGPU => EngineInitSetting.WebGPU.Multisampling > 1,
                GraphicsBackendKind.Canvas2D => EngineInitSetting.Canvas2D.Antialias,
                _ => EngineInitSetting.WebGL.Antialias,
            };
            GraphicsDevice = EngineInitSetting.Backend switch
            {
                GraphicsBackendKind.WebGPU => await GraphicsDevice.CreateAsync(antialias, preferWebGpu: true),
                GraphicsBackendKind.Canvas2D => new GraphicsDevice(antialias, GraphicsBackendKind.Canvas2D),
                _ => new GraphicsDevice(antialias),
            };
            Window = new GameWindow(GraphicsDevice);

            // 唯一的那把批：在设备就绪处建立，于是 Initialize / LoadContent 里就能直接取用。
            SpriteBatch = new SpriteBatch(GraphicsDevice);

            ApplyGraphicsSettings();
        }

        /// <summary>结束主循环。</summary>
        public void Exit()
        {
            _exitSignal.TrySetResult();
        }

        public void SetFrameInterval(int framesPerPresent)
        {
            _frameInterval = Math.Max(1, framesPerPresent);
        }

        internal void TickFrame(double timestampMs)
        {
            if (_disposed || !_initialized || _frameFaulted) return;

            // C# 层限帧（captureFramerate 等）：每 _frameInterval 个 rAF 才真正推进一帧。
            // requestAnimationFrame 本身在 TS 层（浏览器 API），TS 仍按 PresentationInterval 做“每 N 个 rAF 画一帧”
            // 的标准限帧；这里的跳帧只服务于 capture 这类 C# 侧需求，不依赖 TS。默认 _frameInterval=1 即不跳帧。
            if (_frameSkipCounter++ % _frameInterval != 0) return;

            try
            {
                // 画布尺寸【不再每帧查】：原先这里每帧调 SyncCanvasSize()（内含一次跨界获取），
                // 现在由 input_window_event 在尺寸真变化时上报，经 Input_GameFrameData.CanvasResized
                // 事件回调到 OnCanvasResized 应用。初始化与手动改尺寸时仍会同步一次，见 EngineRuntimeSetting。

                double elapsed = _lastTimestamp < 0 ? 0d : (timestampMs - _lastTimestamp) / 1000d;
                _lastTimestamp = timestampMs;
                if (elapsed < 0d) elapsed = 0d;

                EngineRuntimeSetting runtime = EngineRuntimeSetting;
                double target = runtime.TargetElapsedTime.TotalSeconds;
                if (target <= 0d) target = 1d / 60d;

                if (runtime.IsFixedTimeStep)
                {
                    // 经典 MonoGame 固定步长：累加真实间隔，攒够一个 target 就跑一次 Update（可一帧多次）。
                    _accumulator += elapsed;
                    // 螺旋死亡保护：单帧累计不超过 MaxElapsedSeconds，避免切后台回来一次性补爆。
                    if (_accumulator > MaxElapsedSeconds) _accumulator = MaxElapsedSeconds;

                    int steps = 0;
                    while (_accumulator >= target && steps < MaxStepsPerFrame)
                    {
                        _totalGameTime += TimeSpan.FromSeconds(target);
                        var stepTime = new GameTime(_totalGameTime, TimeSpan.FromSeconds(target));
                        Input.Update();
                        Components.Update(stepTime);
                        Update(stepTime);
                        Input.LateUpdate();
                        _accumulator -= target;
                        steps++;
                    }

                    // 本帧没攒够一个固定步：跳过渲染（对齐 MonoGame，Draw 被压到固定率，渲染/逻辑同频）。
                    if (steps == 0) return;

                    var drawElapsed = TimeSpan.FromSeconds(target * steps);
                    GraphicsDevice.Clear(runtime.ClearColor);
                    var drawTime = new GameTime(_totalGameTime, drawElapsed);
                    Components.Draw(drawTime);
                    Draw(drawTime);
                    GraphicsDevice.EndFrame();
                }
                else
                {
                    var span = TimeSpan.FromSeconds(Math.Min(elapsed, MaxElapsedSeconds));
                    _totalGameTime += span;
                    var frameTime = new GameTime(_totalGameTime, span);

                    Input.Update();
                    Components.Update(frameTime);
                    Update(frameTime);
                    Input.LateUpdate();

                    GraphicsDevice.Clear(runtime.ClearColor);
                    Components.Draw(frameTime);
                    Draw(frameTime);

                    // 同上：帧内必须收帧提交。
                    GraphicsDevice.EndFrame();
                }

            }
            catch (Exception ex)
            {
                // 浏览器里异常会打断 rAF 链，这里就地截获并停止循环，避免持续刷屏
                _frameFaulted = true;
                Console.Error.WriteLine($"[KFramework.MonoGame] 运行时异常，主循环已停止：{ex}");
                Exit();
            }
        }

        public virtual void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Input_GameFrameData.WindowSizeChanged -= OnWindowSizeChanged;
            Input_GameFrameData.WindowFocusChanged -= OnWindowFocusChanged;
            GraphicsDevice?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
