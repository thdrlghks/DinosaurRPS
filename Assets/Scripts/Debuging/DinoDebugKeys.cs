#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Managers;
using UnityEngine;
using UnityEngine.SceneManagement;

// The entire input path, including its bootstrap, is omitted from release builds.
[DefaultExecutionOrder(-900)]
internal sealed class DinoDebugKeys : MonoBehaviour
{
    private static readonly string[] Destinations =
    {
        "00MainMenu", "Tutorial", "QuarterFinals", "06Lava", "FinalRound",
        "VictoryAnimation", "BadAnimation"
    };
    private static readonly float[] Rates = { .1f, .25f, .5f, 1f, 2f, 4f, 8f };
    private const int Normal = 3;
    private static DinoDebugKeys _owner;
    private int _rate = Normal;
    private bool _paused, _autoSkip, _playThisVideo;
    private string _pendingBattle, _pendingMovie;
    private int _battleHandle = -1;
    private int _stepRequested = -1;
    private float _oldCaptureDelta;
    private string _notice;
    private float _noticeUntil;

    internal static float Speed => _owner != null ? Rates[_owner._rate] : 1f;
    internal static bool AutoSkipThisVideo => _owner != null && _owner._autoSkip && !_owner._playThisVideo;
    internal static bool EnterBattleDirectly(Scene scene) => _owner != null && _owner._battleHandle == scene.handle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (_owner != null) return;
        var go = new GameObject("Dinosaur RPS - Debug Keys");
        DontDestroyOnLoad(go);
        _owner = go.AddComponent<DinoDebugKeys>();
        SceneManager.sceneLoaded += _owner.Loaded;
    }

    private void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        _battleHandle = scene.name == _pendingBattle ? scene.handle : -1;
        _playThisVideo = scene.name == _pendingMovie;
        _pendingBattle = _pendingMovie = null;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= Loaded;
        if (_owner != this) return;
        SetPaused(false);
        GamePause.DebugSetRate(1f);
        _owner = null;
    }

    private void Update()
    {
        // Unity computes the scaled delta before Update. Restore the pause after
        // exactly one new delta has been latched, without releasing input/audio.
        if (_stepRequested >= 0 && Time.frameCount != _stepRequested) EndStep();
        if (!Input.anyKeyDown || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
            || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) return;
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        for (int i = 0; i < Destinations.Length; i++)
        {
            var digit = KeyCode.Alpha0 + i;
            if (!Input.GetKeyDown(digit) && !Input.GetKeyDown(KeyCode.Keypad0 + i)) continue;
            HandleKey(digit, shift);
            return;
        }
        if (Input.GetKeyDown(KeyCode.R)) HandleKey(KeyCode.R, shift);
        else if (Input.GetKeyDown(KeyCode.Tab)) HandleKey(KeyCode.Tab, shift);
        else if (Input.GetKeyDown(KeyCode.P)) HandleKey(KeyCode.P, shift);
        else if (Input.GetKeyDown(KeyCode.Period) || Input.GetKeyDown(KeyCode.KeypadPeriod)) HandleKey(KeyCode.Period, shift);
        else if (Input.GetKeyDown(KeyCode.LeftBracket)) HandleKey(KeyCode.LeftBracket, shift);
        else if (Input.GetKeyDown(KeyCode.RightBracket)) HandleKey(KeyCode.RightBracket, shift);
        else if (Input.GetKeyDown(KeyCode.Backslash)) HandleKey(KeyCode.Backslash, shift);
    }

    internal void HandleKey(KeyCode key, bool shift)
    {
        if (key == KeyCode.Tab && shift)
        {
            _autoSkip = !_autoSkip;
            _playThisVideo = false;
            Notice(_autoSkip ? "AUTO SKIP  ON" : "AUTO SKIP  OFF");
            return;
        }
        if (key == KeyCode.LeftBracket || key == KeyCode.RightBracket || key == KeyCode.Backslash)
        {
            _rate = key == KeyCode.Backslash ? Normal :
                Mathf.Clamp(_rate + (key == KeyCode.LeftBracket ? -1 : 1), 0, Rates.Length - 1);
            GamePause.DebugSetRate(Speed);
            Notice($"SPEED  {Speed:0.##}x");
            return;
        }
        if (key == KeyCode.P)
        {
            if (!_paused && GamePause.IsPaused) { Notice("Close settings first"); return; }
            SetPaused(!_paused);
            Notice(_paused ? "PAUSED" : "RESUMED");
            return;
        }
        if (key == KeyCode.Period)
        {
            if (!_paused || !GamePause.DebugCanStep(this)) { Notice("Pause with P first"); return; }
            var video = FindFirstObjectByType<VideoSceneTransition>();
            if (video != null) video.DebugStepVideo();
            else if (_stepRequested < 0)
            {
                FindFirstObjectByType<MainMenuIntro>()?.DebugStepVideo();
                _oldCaptureDelta = Time.captureDeltaTime;
                Time.captureDeltaTime = 1f / 60f;
                Time.timeScale = 1f;
                _stepRequested = Time.frameCount;
            }
            Notice("STEP  +1");
            return;
        }

        int index = key - KeyCode.Alpha0;
        if (index >= 0 && index < Destinations.Length)
        {
            Navigate(Destinations[index], index >= 1 && index <= 4, index >= 5);
            return;
        }
        if (key == KeyCode.R)
        {
            if (!shift)
            {
                string current = SceneManager.GetActiveScene().name;
                Navigate(current, false, current != Destinations[0]);
            }
            else
            {
                var battle = FindFirstObjectByType<TournamentGameManager>();
                if (battle == null || !battle.DebugRestartRound()) Notice("No active round");
            }
            return;
        }
        if (key != KeyCode.Tab) return;
        SetPaused(false);
        if (GamePause.IsPaused) { Notice("Close settings first"); return; }
        var movie = FindFirstObjectByType<VideoSceneTransition>();
        if (movie != null) { movie.DebugSkipVideo(); return; }
        var menu = FindFirstObjectByType<MainMenuIntro>();
        if (menu != null) { menu.DebugSkipIntro(); return; }
        var game = FindFirstObjectByType<TournamentGameManager>();
        if (game != null) game.DebugSkipCurrent();
    }

    internal static bool ReloadForRound() =>
        _owner != null && _owner.Navigate(SceneManager.GetActiveScene().name, false, false);

    internal static void SkipIntro() =>
        _owner.Navigate(SceneManager.GetActiveScene().name, true, false);

    private bool Navigate(string name, bool direct, bool playMovie)
    {
        var controller = SceneController.Instance;
        if (controller == null || !controller.isActiveAndEnabled || controller.IsLoading() ||
            !Application.CanStreamedLevelBeLoaded(name)) { Notice("Scene unavailable or loading"); return false; }
        SetPaused(false);
        _pendingBattle = direct ? name : null;
        _pendingMovie = playMovie ? name : null;
        controller.LoadScene(name);
        if (controller.IsLoading()) return true;
        _pendingBattle = _pendingMovie = null;
        return false;
    }

    private void EndStep()
    {
        if (_stepRequested < 0) return;
        Time.captureDeltaTime = _oldCaptureDelta;
        _stepRequested = -1;
        GamePause.DebugSetRate(Speed);
    }

    private void SetPaused(bool pause)
    {
        EndStep();
        if (_paused == pause) return;
        _paused = pause;
        GamePause.SetPaused(this, pause);
    }

    private void Notice(string text)
    {
        _notice = text;
        _noticeUntil = Time.realtimeSinceStartup + 1.3f;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        string status = Time.realtimeSinceStartup < _noticeUntil ? _notice :
            _paused ? "PAUSED   [.] STEP" : _rate != Normal ? $"{Speed:0.##}x" : _autoSkip ? "AUTO SKIP" : null;
        if (status != null) GUI.Box(new Rect(Screen.width - 204, 12, 192, 28), status);
    }
}
#endif
