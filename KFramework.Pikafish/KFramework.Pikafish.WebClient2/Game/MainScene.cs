using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.Pikafish.WebClient2.Game.Model.Events;
using KFramework.Pikafish.WebClient2.Game.View;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game
{
    /// <summary>
    /// 象棋主场景：负责对局/引擎生命周期、开局与终局弹层调度、棋盘点击与键盘输入。
    /// 全部界面与特效由 GameUiLayer（KCanvas 下的 KImage / KLabel / KButton / KProgressBar 组件）
    /// 与 GamePageLayer（页面主体组件）经 KCanvas 自动合批绘制，本场景不直接触碰 SpriteBatch。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        // xiangqiai.com 棋盘逻辑画布：500x550，网格起点 33，格距 54（用于点击换算）。
        private const float GridOrigin = 33f;
        private const float GridStep = 54f;

        private readonly MatchModel _model = new MatchModel();

        private GameAssets _assets = null!;
        private GameUiLayer _ui = null!;
        private GamePageLayer _page = null!;

        private float _now;
        private bool _wasLoading = true;
        private bool _introActive;
        private float _introStart = -10f;
        private bool _resultPending;
        private float _resultAt;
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

            _ui = new GameUiLayer(_model, body, small, tiny, heading);
            _ui.NewGameRequested = NewGameWithIntro;
            _ui.StartGameRequested = StartGameFromMenu;
            _ui.SettingsRequested = OpenStartScreen;
            _ui.DismissResultRequested = DismissResult;

            _page = new GamePageLayer(_ui, _model, _assets);

            EventManager.Subscribe<SoundEvent>(OnSound);
            EventManager.Subscribe<GameEndedEvent>(OnGameEnded);
            EventManager.Subscribe<GameResetEvent>(OnGameReset);

            // 不能 await：引擎就绪依赖 Worker 消息，而消息要在 Update 里通过 Pump 拉取，
            // 若在此等待，场景加载就不会结束，Update/Draw 永远没有机会启动。
            _ = _model.InitializeAsync();
        }

        public override void Update()
        {
            _now = KTime.unscaledTime;
            _model.Pump();
            _wasLoading = _model.Loading;
            if (_introActive && _now - _introStart >= GameUiLayer.IntroSeconds) _introActive = false;

            Vector2 canvasSize = _ui.Canvas.Size;
            int vw = (int)MathF.Round(canvasSize.X);
            int vh = (int)MathF.Round(canvasSize.Y);
            UpdateResultOverlay();
            _ui.Tick(_now, vw, vh);
            _page.Tick(_now, vw, vh, _introActive, _introStart);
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
            _resultPending = true;
            _resultStatus = evt.Status;
            _resultRounds = evt.Rounds;
            _resultPlayer = evt.PlayerColor;
            _resultDifficulty = evt.DifficultyLabel;
            _resultAt = KTime.unscaledTime + (evt.Status.Reason == GameReason.Checkmate ? 1.0f : 0.55f);
        }

        private void OnGameReset(in GameResetEvent evt)
        {
            _resultPending = false;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
        }

        private void UpdateResultOverlay()
        {
            if (!_resultPending) return;
            if (_resultDismissed)
            {
                _resultPending = false;
                return;
            }
            if (_now < _resultAt) return;
            _resultPending = false;
            if (_resultStatus != null)
            {
                _ui.ShowResult(_resultStatus, _resultPlayer, _resultRounds, _resultDifficulty, _now);
                // 终局音效：bookends_20261024/end.mp3（与开局 start.mp3 成对）。
                EventManager.Publish(new SoundEvent("end"));
            }
        }

        private void StartIntroFx()
        {
            _introActive = true;
            _introStart = _now;
            _ui.ShowIntro(_now);
            // 开局音效：bookends_20261024/start.mp3。
            EventManager.Publish(new SoundEvent("start"));
        }

        private void StartGameFromMenu()
        {
            if (_model.Loading) return;
            _resultPending = false;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
            if (_introActive) { _ui.HideIntro(); _introActive = false; }
            _ui.HideStartScreen();
            _model.StartNewGame(GameUiLayer.IntroEngineDelayMs);
            StartIntroFx();
        }

        private void OpenStartScreen()
        {
            _resultPending = false;
            _resultDismissed = false;
            if (_ui.ResultVisible) _ui.HideResult();
            if (_introActive) { _ui.HideIntro(); _introActive = false; }
            _model.CancelSelection();
            _ui.ShowStartScreen();
        }

        private void NewGameWithIntro()
        {
            _ui.HideStartScreen();
            _model.StartNewGame(GameUiLayer.IntroEngineDelayMs);
            if (_ui.ResultVisible) _ui.HideResult();
            StartIntroFx();
        }

        private void DismissResult()
        {
            _resultDismissed = true;
            _ui.HideResult();
        }

        public override void Dispose()
        {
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
