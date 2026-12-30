#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Core.Data;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Managers
{
    public partial class TournamentGameManager
    {
        // ProcessRound records the hand before playing its animation. Only restore the
        // prefix that already existed when StartRound opened this round.
        private sealed class RoundCheckpoint
        {
            internal string ScenePath;
            internal MatchRecord Source;
            internal MatchRecord PreviouslySaved;
            internal int PriorRounds;
            internal bool PaperUnlocked;
        }

        private RoundCheckpoint _debugRoundStart;
        private RoundCheckpoint _debugResume;
        private static RoundCheckpoint _pendingRound;

        private void DebugCaptureRound()
        {
            var history = BattleHistoryManager.Instance;
            _debugRoundStart = null;
            if (history == null || _matchRecord == null || history.CurrentMatch != _matchRecord) return;
            _debugRoundStart = new RoundCheckpoint
            {
                ScenePath = gameObject.scene.path,
                Source = _matchRecord,
                PreviouslySaved = history.DebugRetryOriginal,
                PriorRounds = _matchRecord.Rounds.Count,
                PaperUnlocked = _tutorial != null && _tutorial.PaperUnlocked
            };
        }

        internal bool DebugRestartRound()
        {
            if (_debugRoundStart == null || _pendingRound != null || !isActiveAndEnabled ||
                gameObject.scene != SceneManager.GetActiveScene()) return false;

            _pendingRound = _debugRoundStart;
            SceneManager.sceneLoaded += DebugBindRound;
            bool accepted = false;
            try
            {
                accepted = global::DinoDebugKeys.ReloadForRound();
                return accepted;
            }
            finally
            {
                if (!accepted) DebugClearRound();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void DebugClearRound()
        {
            SceneManager.sceneLoaded -= DebugBindRound;
            _pendingRound = null;
        }

        // Bind once between Awake and Start. A later map jump must never inherit this retry.
        private static void DebugBindRound(Scene scene, LoadSceneMode mode)
        {
            var checkpoint = _pendingRound;
            DebugClearRound();
            if (mode != LoadSceneMode.Single || checkpoint == null ||
                scene.path != checkpoint.ScenePath) return;
            var manager = FindFirstObjectByType<TournamentGameManager>();
            if (manager != null && manager.gameObject.scene == scene &&
                manager._currentStage == checkpoint.Source.Stage)
                manager._debugResume = checkpoint;
        }

        private bool DebugResumeRound()
        {
            if (_debugResume == null) return false;
            DebugEnterBattle();
            return true;
        }

        internal void DebugEnterBattle()
        {
            var checkpoint = _debugResume;
            _debugResume = null;
            InitializeMatch();
            HideBattleUIForCinematic();
            SwitchToIdleCamera();
            if (_startBackGround != null) _startBackGround.SetActive(false);
            if (_playerCanvas != null) _playerCanvas.SetActive(false);
            if (_opponentCanvas != null) _opponentCanvas.SetActive(false);
            if (_tutorial != null && (checkpoint?.PaperUnlocked ?? _tutorial.PaperUnlockOnEntry))
                _tutorial.DebugRestorePaper();

            if (checkpoint != null)
            {
                BattleHistoryManager.Instance.DebugRestoreRounds(checkpoint.Source,
                    checkpoint.PriorRounds, checkpoint.PreviouslySaved);
                // RecordResult also restores the semi-final's first-win flag and draw count.
                foreach (var round in _matchRecord.Rounds)
                    _matchData.RecordResult(round.Result);
                if (_uiManager != null)
                {
                    _uiManager.DebugSetHealthInstant(_matchData.GetPlayerHealth(_currentStage),
                        _matchData.GetOpponentHealth(_currentStage));
                    _uiManager.UpdateVictoryScore(_matchData.PlayerWins, _matchData.OpponentWins);
                }
            }
            SetBattleUIVisible(true);
            StartRound().Forget();
        }
    }
}
#endif
