namespace KFramework.MonoGame
{
    /// <summary>
    /// 游戏宿主。用法与 MonoGame 完全一致：继承它，重写 <see cref="Initialize"/> /
    /// <see cref="LoadContent"/> / <see cref="Update"/> / <see cref="Draw"/>，
    /// 然后在 Main 里 <c>await game.RunAsync()</c>。
    /// 在浏览器上主循环由 requestAnimationFrame 驱动，因此 Run 不会阻塞线程。
    /// </summary>
    public abstract class Game : IDisposable
    {
        public static Game? Current { get; private set; }
        /// <summary>单帧最大推进时间，防止切后台回来时一次性模拟过多（大 dt 截断，避免穿模 / 螺旋死亡）。</summary>
        private const double MaxElapsedSeconds = 0.333;

        private readonly TaskCompletionSource _exitSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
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

        /// <summary>
        /// 全游戏唯一的精灵批。<see cref="Graphics.SpriteBatch"/> 的构造函数是 internal，
        /// 外部程序集不能自己 new，一律从这里取用 —— 保证"一份顶点池 + 一份材质 / 变换状态"。
        /// <para>
        /// 在设备就绪（<see cref="CreateDeviceAsync"/>）之后建立，因此 <see cref="Initialize"/> /
        /// <see cref="LoadContent"/> 及其后各阶段都能安全取用；构造阶段（设备尚未创建）还取不到。
        /// </para>
        /// <para>
        /// 与 <see cref="Current"/> 一样做成静态的：本引擎不允许同时存在两个 <see cref="Game"/> 实例。
        /// 需要"在一个批中间插入另一套材质"时不要新建实例，用 <see cref="SpriteNestedBatch"/>。
        /// </para>
        /// </summary>
        public static SpriteBatch SpriteBatch { get; private set; } = null!;

        public GameWindow Window { get; private set; }

        /// <summary>创建了 <see cref="GraphicsDevice"/> 后触发。</summary>
        public event EventHandler<EventArgs>? DeviceCreated;

        /// <summary><see cref="GraphicsDevice"/> 被释放时触发。</summary>
        public event EventHandler<EventArgs>? DeviceDisposing;

        /// <summary>创建 / 应用图形设置前触发，允许用户改写呈现参数。</summary>
        public event EventHandler<PreparingDeviceSettingsEventArgs>? PreparingDeviceSettings;

        private bool _deviceCreatedRaised;

        /// <summary>启动期设置（后端 / 画布 / 抗锯齿）：构造时定下，之后只读。</summary>
        public EngineInitSetting EngineInitSetting { get;}

        /// <summary>
        /// 运行期设置（呈现参数 / 清屏色 / 时间步等）：Game 持有唯一实例，游戏中可直接改它的属性，
        /// 每帧的 TickFrame 读的就是它，改动立即生效。
        /// </summary>
        public EngineRuntimeSetting EngineRuntimeSetting { get; protected set; } = new();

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

            EngineInitSetting = initSetting ?? global::KFramework.MonoGame.EngineInitSetting.Default;
            Current = this;
            HTML_Canvas.Current = new HTML_Canvas(EngineInitSetting.CanvasSelector);
            _backendKind = EngineInitSetting.Backend;
            Components = new GameComponentCollection();
        }

        private GraphicsBackendKind _backendKind = GraphicsBackendKind.WebGL20;

        /// <summary>
        /// 异步创建设备并搭建窗口（照 MonoGame 的 DoInitialize：Run 进入 Initialize 之前建好设备）。
        /// WebGPU 走 <see cref="GraphicsDevice.CreateAsync(GraphicsBackendKind, bool, bool)"/>（不支持时回落 WebGL 2.0），
        /// WebGL 2.0 / Canvas2D 走同步构造（它们的初始化本来就是同步的）。
        /// <para>
        /// 画布抗锯齿开关来自启动期不可变的 <see cref="EngineInitSetting.Antialias"/>：它只能在建上下文时定死；
        /// 运行期可变的呈现参数由 <see cref="EngineRuntimeSetting"/> 持有，这里建完设备立即应用一次。
        /// </para>
        /// </summary>
        private async Task CreateDeviceAsync()
        {
            bool antialias = EngineInitSetting.Antialias;
            GraphicsDevice = _backendKind switch
            {
                GraphicsBackendKind.WebGPU => await GraphicsDevice.CreateAsync(antialias, preferWebGpu: true),
                GraphicsBackendKind.Canvas2D => new GraphicsDevice(antialias, GraphicsBackendKind.Canvas2D),
                _ => new GraphicsDevice(antialias),
            };
            Window = new GameWindow(GraphicsDevice);

            // 唯一的那把批：在设备就绪处建立，于是 Initialize / LoadContent 里就能直接取用。
            SpriteBatch = new SpriteBatch(GraphicsDevice);

            ApplyGraphicsSettingsCore();
        }

        /// <summary>
        /// 把 <see cref="EngineRuntimeSetting"/> 当前值重新应用到设备。
        /// 改了呈现参数（格式 / 深度 / 限帧等）后调它生效；设备尚未建好时调用会直接返回，建完设备会自动应用一次。
        /// 可重复调用；<see cref="DeviceCreated"/> 只触发一次。
        /// </summary>
        public void ApplyGraphicsSettings()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (GraphicsDevice is null)
                return;

            ApplyGraphicsSettingsCore();
        }

        private void ApplyGraphicsSettingsCore()
        {
            PresentationParameters presentationParameters = EngineRuntimeSetting.PresentationParameters
                ?? throw new InvalidOperationException("EngineRuntimeSetting.PresentationParameters 不能为 null。");

            // Web 的后备缓冲尺寸完全由画布决定，不接受上层"期望分辨率"覆盖。
            int width;
            int height;
            if (Window is not null)
            {
                width = Math.Max(Window.Width, Window.Height);
                height = Math.Min(Window.Width, Window.Height);
            }
            else
            {
                width = 1;
                height = 1;
            }
            presentationParameters.BackBufferWidth = Math.Max(1, width);
            presentationParameters.BackBufferHeight = Math.Max(1, height);

            presentationParameters.IsFullScreen = false;
            presentationParameters.HardwareModeSwitch = false;

            if (PreparingDeviceSettings is not null)
            {
                PreparingDeviceSettings(this, new PreparingDeviceSettingsEventArgs(EngineRuntimeSetting));
                presentationParameters = EngineRuntimeSetting.PresentationParameters
                    ?? throw new InvalidOperationException("PreparingDeviceSettings 不能把 PresentationParameters 设为 null。");
            }

            ApplyPresentationParameters(presentationParameters);
            JSBind_GameUpdate.SetFrameInterval(presentationParameters.PresentationInterval.ToFramesPerPresent());

            if (!_deviceCreatedRaised)
            {
                _deviceCreatedRaised = true;
                EventHelpers.Raise(this, DeviceCreated, EventArgs.Empty);
            }
        }

        private void ApplyPresentationParameters(PresentationParameters source)
        {
            PresentationParameters presentationParameters = GraphicsDevice.PresentationParameters;
            presentationParameters.BackBufferFormat = source.BackBufferFormat;
            presentationParameters.DepthStencilFormat = source.DepthStencilFormat;
            presentationParameters.IsFullScreen = source.IsFullScreen;
            presentationParameters.HardwareModeSwitch = source.HardwareModeSwitch;
            presentationParameters.PresentationInterval = source.PresentationInterval;
            presentationParameters.DisplayOrientation = source.DisplayOrientation;
        }

        /// <summary>收到画布尺寸事件：应用新尺寸，变了才通知 Window（与原先每帧同步的行为一致）。</summary>
        private void OnWindowSizeChanged()
        {
            if (GraphicsDevice.ApplyCanvasSize())
                Window.OnWindowSizeChanged();
        }

        private void OnWindowFocusChanged(bool bFocus)
        {
            Window.OnWindowFocusChanged(bFocus);
        }

        /// <summary>启动主循环；返回的 Task 在 <see cref="Exit"/> 后完成。</summary>
        public async Task RunAsync()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!_initialized)
            {
                try
                {
                    // 照 MonoGame 的 DoInitialize：进入用户 Initialize 之前先建好设备并让管理器接管，
                    // 这样用户在 Initialize / LoadContent 里就能拿到 GraphicsDevice 与已应用的呈现参数。
                    // 设备创建（含 WebGPU 的异步取设备）在 Game 内部完成，不再由外部先建好再注入。
                    if (GraphicsDevice == null)
                        await CreateDeviceAsync();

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

        /// <summary>结束主循环。</summary>
        public void Exit() => _exitSignal.TrySetResult();

        public void SetFrameInterval(int framesPerPresent)
            => _frameInterval = Math.Max(1, framesPerPresent);

        protected virtual void Initialize() { }
        /// <summary>
        /// 异步加载入口，默认转发到 <see cref="LoadContent"/>。
        /// 需要下载内容包时重写它：<c>await ContentManager.Default.LoadAsync(progress)</c>。
        /// </summary>
        protected virtual Task LoadContentAsync()
        {
            return Task.CompletedTask;
        }

        protected virtual void UnloadContent() { }

        protected virtual void Update(GameTime gameTime) { }

        protected virtual void Draw(GameTime gameTime) { }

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

            UnloadContent();
            EventHelpers.Raise(this, DeviceDisposing, EventArgs.Empty);
            GraphicsDevice?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
