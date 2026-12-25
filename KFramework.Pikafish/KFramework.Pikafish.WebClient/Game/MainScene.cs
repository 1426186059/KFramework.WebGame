using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋主场景：负责对局/引擎生命周期、开局与终局弹层调度、棋盘点击与键盘输入。
    /// 全部界面与特效由 GameUiPanel（KCanvas 下的 KImage / KLabel / KButton / KProgressBar 组件）
    /// 与 GamePagePanel（页面主体组件）经 KCanvas 自动合批绘制，本场景不直接触碰 SpriteBatch。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        // xiangqiai.com 棋盘逻辑画布：500x550，网格起点 33，格距 54（用于点击换算）。
        private const float GridOrigin = 33f;
        private const float GridStep = 54f;

        private readonly MatchModel _model = new MatchModel();

        private GameAssets _assets = null!;
        private GameUiPanel _ui = null!;
        private GamePagePanel _page = null!;

        private bool _wasLoading = true;
        private KTween.Handle _resultTimer;
        private GameStatus? _resultStatus;
        private int _resultRounds;
        private Side _resultPlayer;
        private string _resultDifficulty = string.Empty;
        private bool _resultDismissed;

        public override async Task LoadContentAsync()
        {
            // 框架音频默认主音量只有 0.35（audio.js MASTER_VOLUME），这里拉到 100%。
            AudioMaster.Volume = 1f;
            _assets = await GameAssets.LoadAsync();

            IFont body = UiTheme.Font(12f, UiTheme.BodyFont);
            IFont small = UiTheme.Font(11.5f, UiTheme.BodyFont);
            IFont tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
            IFont heading = UiTheme.Font(15f, UiTheme.DisplayFont, bold: true);

            _ui = new GameUiPanel(_model, body, small, tiny, heading);
            _ui.NewGameRequested = NewGameWithIntro;
            _ui.StartGameRequested = StartGameFromMenu;
            _ui.SettingsRequested = OpenStartScreen;
            _ui.DismissResultRequested = DismissResult;

            _page = new GamePagePanel(_ui, _model, _assets) { Parent = _ui.PageRoot };

            EventManager.Subscribe<SoundEvent>(OnSound);
            EventManager.Subscribe<GameEndedEvent>(OnGameEnded);
            EventManager.Subscribe<GameResetEvent>(OnGameReset);

            // 不能 await：引擎就绪依赖 Worker 消息，而消息要在 Update 里通过 Pump 拉取，
            // 若在此等待，场景加载就不会结束，Update/Draw 永远没有机会启动。
            _ = _model.InitializeAsync();
        }

        public override void Update()
        {
            _model.Pump();
            _wasLoading = _model.Loading;

            Vector2 canvasSize = _ui.Canvas.Size;
            int vw = (int)MathF.Round(canvasSize.X);
            int vh = (int)MathF.Round(canvasSize.Y);
            _ui.Tick(vw, vh);
            _page.Tick(vw, vh);
            HandleInput();
            base.Update();
        }

        // 界面全部挂在 KSceneMgr.DontDestroyOnLoadRoot 的 KCanvas 上，由 KSceneMgr.Draw 自动绘制，
        // 无需在场景内 Begin/End SpriteBatch。

        private void OnSound(in SoundEvent evt)
        {
            _assets.Sound(evt.Key)?.Play();
        }

        private void OnGameEnded(in GameEndedEvent evt)
        {
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultDismissed = false;
            _resultStatus = evt.Status;
            _resultRounds = evt.Rounds;
            _resultPlayer = evt.PlayerColor;
            _resultDifficulty = evt.DifficultyLabel;
            // 终局弹层延迟：将死稍慢（看清将杀），其余较快；由 KTween 计时器驱动。
            float delay = evt.Status.Reason == GameReason.Checkmate ? 1.0f : 0.55f;
            _resultTimer = KTween.delayedCall(_ui.Canvas, delay, ShowPendingResult).GetHandle();
        }

        private void ShowPendingResult()
        {
            _resultTimer = default;
            if (_resultDismissed || _resultStatus == null) return;
            GameStatus status = _resultStatus;
            _resultStatus = null;
            _ui.ShowResult(status, _resultPlayer, _resultRounds, _resultDifficulty);
            // 终局音效：bookends_20261024/end.mp3（与开局 start.mp3 成对）。
            EventManager.Publish(new SoundEvent("end"));
        }

        private void OnGameReset(in GameResetEvent evt)
        {
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultStatus = null;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
        }

        private void StartIntroFx()
        {
            _ui.ShowIntro();
            _page.PlayIntro();
            // 开局音效：bookends_20261024/start.mp3。
            EventManager.Publish(new SoundEvent("start"));
        }

        private void StartGameFromMenu()
        {
            if (_model.Loading) return;
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultStatus = null;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
            if (_ui.IntroVisible) { _ui.HideIntro(); _page.CancelIntro(); }
            _ui.HideStartScreen();
            _model.StartNewGame(GameUiPanel.IntroEngineDelayMs);
            StartIntroFx();
        }

        private void OpenStartScreen()
        {
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultStatus = null;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
            if (_ui.IntroVisible) { _ui.HideIntro(); _page.CancelIntro(); }
            _model.CancelSelection();
            _ui.ShowStartScreen();
        }

        private void NewGameWithIntro()
        {
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultStatus = null;
            _resultDismissed = false;
            _ui.HideStartScreen();
            _model.StartNewGame(GameUiPanel.IntroEngineDelayMs);
            if (_ui.ResultVisible) _ui.HideResult();
            StartIntroFx();
        }

        private void DismissResult()
        {
            _resultDismissed = true;
            _resultTimer.Cancel();
            _resultTimer = default;
            _resultStatus = null;
            _ui.HideResult();
        }

        public override void Dispose()
        {
            _resultTimer.Cancel();
            EventManager.Unsubscribe<SoundEvent>(OnSound);
            EventManager.Unsubscribe<GameEndedEvent>(OnGameEnded);
            EventManager.Unsubscribe<GameResetEvent>(OnGameReset);
            _page?.Dispose();
            _ui?.Dispose();
            _model.Dispose();
            base.Dispose();
        }

        private void HandleInput()
        {
            if (_ui.StartScreenVisible) return;
            if (_ui.ResultVisible)
            {
                if (KInputMgr.GetKeyDown(Keys.Escape)) OpenStartScreen();
                else if (KInputMgr.GetKeyDown(Keys.KeyN) || KInputMgr.GetKeyDown(Keys.Enter)) NewGameWithIntro();
                return;
            }
            if (KInputMgr.GetKeyDown(Keys.Escape))
            {
                OpenStartScreen();
                return;
            }
            if (_model.Loading || _ui.IntroBlockingInput) return;

            Rectangle boardRect = _page.BoardRect;
            float scale = _page.Scale;
            Vector2 mp = _ui.Canvas.WorldToLocal(KInputMgr.MousePosition);
            if (KInputMgr.GetMouseButtonDown(MouseButton.Left) && !KInputMgr.IsPointerOverUI)
            {
                Vector2 boardPoint = mp;
                if (boardRect.Contains(boardPoint))
                {
                    float fx = (boardPoint.X - boardRect.X) / scale - GridOrigin;
                    float fy = (boardPoint.Y - boardRect.Y) / scale - GridOrigin;
                    int displayFile = (int)MathF.Floor(fx / GridStep + 0.5f);
                    int displayRank = (int)MathF.Floor(fy / GridStep + 0.5f);
                    int file = _model.Flipped ? 8 - displayFile : displayFile;
                    int rank = _model.Flipped ? displayRank : 9 - displayRank;
                    Square sq = new Square(file, rank);
                    if (RulesTypes.InBounds(sq))
                    {
                        _model.OnSquare(sq);
                    }
                }
            }

            if (KInputMgr.GetKeyDown(Keys.ArrowLeft)) _model.MoveFocus(-1, 0);
            if (KInputMgr.GetKeyDown(Keys.ArrowRight)) _model.MoveFocus(1, 0);
            if (KInputMgr.GetKeyDown(Keys.ArrowUp)) _model.MoveFocus(0, _model.Flipped ? 1 : -1);
            if (KInputMgr.GetKeyDown(Keys.ArrowDown)) _model.MoveFocus(0, _model.Flipped ? -1 : 1);
            if (KInputMgr.GetKeyDown(Keys.Enter) || KInputMgr.GetKeyDown(Keys.Space)) _model.ConfirmFocus();
            if (KInputMgr.GetKeyDown(Keys.KeyU)) _model.Undo();
            if (KInputMgr.GetKeyDown(Keys.KeyN)) NewGameWithIntro();
            if (KInputMgr.GetKeyDown(Keys.KeyH)) _model.ShowHint();
            if (KInputMgr.GetKeyDown(Keys.KeyF)) _model.ToggleFlip();
            if (KInputMgr.GetKeyDown(Keys.KeyA)) _model.ToggleAnalysis();
            for (int d = 1; d <= MatchModel.Levels.Length; d++)
            {
                if (KInputMgr.GetKeyDown((Keys)((int)Keys.Digit1 + (d - 1)))) _model.SetDifficulty(d);
            }
        }
    }
}
