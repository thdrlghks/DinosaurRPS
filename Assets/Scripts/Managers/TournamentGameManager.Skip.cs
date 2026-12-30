#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Threading;
using Core.Data;
using Core.Enums;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Managers
{
    public partial class TournamentGameManager
    {
        // Skip one presentation only. Never cancel the scene's destruction token,
        // re-roll a resolved hand, or run the scoring path twice.
        private CancellationTokenSource _debugSkip;
        private bool _debugSkipCountdown;

        internal void DebugSkipCurrent()
        {
            if (!isActiveAndEnabled || SceneController.Instance.IsLoading()) return;
            if (_matchResultView != null && _matchResultView.IsShowing)
            {
                _matchResultView.Continue();
                return;
            }
            if (!_roundInProgress)
            {
                DinoDebugKeys.SkipIntro();
                return;
            }
            if (_debugSkip != null) _debugSkip.Cancel();
            else _debugSkipCountdown = true;
        }

        private void DebugEndSelection()
        {
            // The camera intro starts nested spline coroutines. Stop the children too.
            if (_camController != null)
            {
                _camController.StopAllCoroutines();
                _camController.AllowIntroZoomOut();
            }
            SwitchToIdleCamera();
            if (_tutorial != null) _tutorial.DebugEndCountdown();
            if (_balloon != null) _balloon.SetActive(false);
            if (_roundStartUIScissors != null) _roundStartUIScissors.SetActive(false);
            if (_roundStartUIRock != null) _roundStartUIRock.SetActive(false);
            if (_roundStartUIPaper != null) _roundStartUIPaper.SetActive(false);
        }

        private async UniTask<bool> DebugProcessRound(HandType hand, CancellationToken lifetime)
        {
            using var presentation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            _debugSkip = presentation;
            try
            {
                return await ProcessRound(hand, presentation.Token);
            }
            catch (OperationCanceledException) when (presentation.IsCancellationRequested && !lifetime.IsCancellationRequested)
            {
                // ProcessRound has already committed the real hand, score and round record.
                // Its finally blocks also restore the camera, animator speeds and hand previews.
                _debugSkip = null;
                StopResultSfx();
                SwitchToIdleCamera();
                ResetAnimations();
                HideBattleUIForCinematic();
                UpdateHealthBars();
                var winner = _matchData.GetWinner();
                if (!winner.HasValue)
                {
                    SetBattleUIVisible(true);
                    return true;
                }
                if (_matchRecord != null && !_matchRecord.IsCompleted)
                    BattleHistoryManager.Instance?.CompleteMatch(winner.Value);
                await ShowMatchResult(lifetime);
                if (_currentStage == TournamentStage.Qualifiers && winner == GameResult.Win)
                    SceneController.Instance.LoadScene("02TutorialEnd");
                else
                    SceneController.Instance.HandleTournamentResult(winner == GameResult.Win, _currentStage);
                return false;
            }
            finally
            {
                _debugSkip = null;
            }
        }
    }
}
#endif
