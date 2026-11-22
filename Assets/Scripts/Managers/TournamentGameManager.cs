using Core.Data;
using Core.Enums;
using Core.Interfaces;
using Core.Rules;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using DigitalRuby.LightningBolt;
using Gameplay;
using System;
using System.Threading;
using TMPro;
using UI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
using Utils;

namespace Managers
{
    public class TournamentGameManager : MonoBehaviour
    {
        #region Variables

        [Header("Win Dance Test")]
        [SerializeField] private string _testWinTrigger = "Win3";

        [Header("Win Animation")]
        [SerializeField] private float winAnimationExtraTime = 2f;
        [SerializeField] private float animationEnterTimeout = 1.5f;
        [SerializeField] private float animationMaxWaitTime = 15f;

        [Tooltip("닭 정면 카메라에서 날아가기 전 대기 시간")]
        [SerializeField, Min(0f)] private float _chickenDefeatFrontWaitDuration = 2f;

        [Header("Game Data")] [SerializeField] private MatchData _matchData;
        [SerializeField] private TournamentStage _currentStage = TournamentStage.QuarterFinals;
        
        [SerializeField] private SFXManager _sfxManager;

        [Header("UI Management")] [SerializeField]
        private UIManager _uiManager;

        [SerializeField] private GameObject _startBackGround;

        [SerializeField] private Canvas _gameHealthCanvas;

        [Header("Player & Opponent")] [SerializeField]
        private Animator _playerAnimator;

        [SerializeField] private Animator _opponentAnimator;
        [Tooltip("승리 애니메이션 트리거 목록. 이 중 하나가 균등 확률로 뽑힌다 (4개면 각 25%). Player Win Animation Cameras 의 트리거 이름과 짝을 맞춰야 카메라가 따라간다.")]
        [SerializeField] private string[] _playerWinTriggers = { "Win", "Win2", "Win3", "Win4" };
        [SerializeField] private string[] _opponentWinTriggers = { "Win" };
        [SerializeField] private string _playerLoseTrigger = "Lose";
        [SerializeField] private string _playerDrawTrigger = "Draw";
        [SerializeField] private string _opponentLoseTrigger = "";
        [SerializeField] private string _opponentDrawTrigger = "";
        [Tooltip("가위바위보 승리 춤을 출 때 티라노의 월드 Y 좌표")]
        [SerializeField] private float _tyrannoWinDanceY = 7f;
        [Tooltip("티라노와 승리 카메라가 시상대처럼 올라가는 시간")]
        [SerializeField, Min(0.1f)] private float _tyrannoWinRiseDuration = 1.8f;
        [Tooltip("상승 카메라가 바라볼 티라노 루트 기준 Y 오프셋")]
        [SerializeField] private float _tyrannoWinCameraLookOffsetY = 2.5f;

        // HitFlash, ImpactVFX는 캐릭터 오브젝트에 붙여두면 런타임에 자동 탐색
        [SerializeField] private GameObject _playerCanvas;
        [SerializeField] private GameObject _opponentCanvas;

        [Header("RoundStartUI")] [SerializeField]
        private GameObject _roundStartUIRock;

        [SerializeField] private GameObject _roundStartUIPaper;
        [SerializeField] private GameObject _roundStartUIScissors;
        [SerializeField] private GameObject _balloon;

        [Header("Battle Start")]
        [SerializeField] private Sprite _battleTextSprite;
        [SerializeField] private Sprite _battleAttackTextSprite;
        [SerializeField, Min(0f)] private float _battleTextDuration = 0.4f;
        [SerializeField, Min(0.12f)] private float _battleAttackDuration = 0.6f;
        [SerializeField] private Sprite[] _countdownNumberSprites;

        [Header("Match Result")]
        [SerializeField] private Texture2D _matchResultBackground;
        [SerializeField] private TMP_FontAsset _matchResultFont;

        [Header("VS Intro Fire")]
        [SerializeField] private Texture2D _roundStartFlameTexture;
        [SerializeField] private Texture2D _roundStartEmberTexture;
        [SerializeField, Range(0.4f, 1.8f)] private float _roundStartFireDuration = 1.2f;

        // Keep existing scene references so the old render rig can be disabled.
        [SerializeField, HideInInspector] private LightningBoltScript _roundStartLightning;
        [SerializeField, HideInInspector] private Camera _roundStartLightningCamera;
        [SerializeField, HideInInspector] private GameObject _roundStartLightningView;

        [Header("Audio")]
        [Tooltip("승/패 사운드를 모션 종료 시점에 끊을 때의 페이드아웃 길이. 0이면 즉시 정지.")]
        [SerializeField, Min(0f)] private float _resultSfxFadeOutDuration = 0.35f;

        [Header("RPS Select UI")]
        [SerializeField] private GameObject _rpsSelectCanvas;
        [SerializeField] private Image _rpsRockImage;
        [SerializeField] private Image _rpsPaperImage;
        [SerializeField] private Image _rpsScissorsImage;

        [Header("Hand Cam RawImages")]
        [SerializeField] private GameObject _cameraCanvas;
        [SerializeField] private Transform _tyrannoHandCam;
        [SerializeField] private Transform _chickenHandCam;
        [SerializeField] private RawImage _playerHandRawImage;
        [SerializeField] private BorrowedPaperPreview _borrowedPaperPreviewPrefab;
        [SerializeField] private Light _tyrannoHandLight;
        [SerializeField] private Light _chickenHandLight;
        [Tooltip("티라노/닭의 가위·바위·보 손모양별 클로즈업 카메라 좌표(위치·회전·FOV) 6종. " +
                 "TournamentGameManager 인스펙터 하단의 캡처 버튼으로 Play 중 채워 넣는다.")]
        [SerializeField] private HandCamPoseLibrary _handCamPoses;
        [SerializeField, Range(0.7f, 0.99f)] private float _handPoseFreezeNormalizedTime = 0.98f;
        [SerializeField, Min(0f)] private float _handPoseFreezeDuration = 3f;

        [Header("Camera & Settings")] [SerializeField]
        private CameraManager _camController;

        [SerializeField] private float _resultDisplayTime = 2f;
        [SerializeField, Range(1f, 5f)] private float _rawImageDisplayTime = 2f;
        [SerializeField, Range(0.05f, 0.5f)] private float _idleBlendDuration = 0.2f;
        [SerializeField, Min(0f)] private float _postHpDelay = 2f;
        [SerializeField, Min(0f)] private float _resultTextDelay = 2f;
        [SerializeField, Min(0.5f)] private float _countdownStepDuration = 2.4f;
        [SerializeField, Range(0f, 1f)] private float _countdownGapDuration = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _paperAdvanceDuration = 0.8f;
        [Tooltip("\"보\" 표시 길이 배율 (1 = 기본 길이). 보 뒤 말풍선 유지 시간은 별도로 적용됩니다.")]
        [SerializeField, Range(0.1f, 1f)] private float _paperDurationScale = 1f;

        [Header("Hit Effects")]
        [SerializeField, Range(0.03f, 0.15f)] private float _hitStopDuration = 0.07f;
        [SerializeField, Range(0.5f, 2f)] private float _shakeMultiplier = 1f;

        [Header("Chicken Final Defeat")]
        [Tooltip("최종 패배 시 닭이 올라갈 로컬 Y 높이")]
        [SerializeField, Min(0f)] private float _chickenDefeatHeight = 3f;
        [Tooltip("닭이 위로 날아가는 시간")]
        [SerializeField, Min(0.05f)] private float _chickenDefeatRiseDuration = 0.65f;
        [Tooltip("닭이 바닥으로 떨어지는 시간")]
        [SerializeField, Min(0.05f)] private float _chickenDefeatFallDuration = 0.45f;
        [Tooltip("착지할 닭의 로컬 Y 좌표")]
        [SerializeField] private float _chickenDefeatLandingY = 0f;
        [Tooltip("날아가며 추가할 로컬 Z 회전값")]
        [SerializeField, Range(-180f, 0f)] private float _chickenDefeatZRotation = -90f;
        [Tooltip("티라노 춤 종료 후 전장 전체 샷으로 이동하는 시간")]
        [SerializeField, Min(0.1f)] private float _chickenDefeatWideShotDuration = 1.4f;

        [Header("Tutorial - Paper Unlock")]
        [SerializeField] private TMP_Text _sealedWarningText;

        //Private Value
        private const int AnimationLayerIndex = 0;
        private HandType? _selectedHand;
        private IGameJudge _gameJudge;
        private IOpponentHandGenerator _opponentAI;
        private bool _canInput;
        private bool _roundInProgress;
        private TutorialDirector _tutorial;
        private Image _battleStartImage;
        private Image _roundNumberImage;
        private MatchRecord _matchRecord;
        private MatchResultView _matchResultView;
        private Vector3 _tyrannoOriginalPosition;
        private bool _hasTyrannoOriginalPosition;

        // 손 클로즈업 카메라 캐시 (Awake에서 1회 탐색)
        private Camera _tyrannoHandCamera;
        private Camera _chickenHandCamera;
        private BorrowedPaperPreview _borrowedPaperPreview;

        // 씬에 배치된 QWE 아이콘의 원래 스케일 (고정값 대신 이 값을 기준으로 사용)
        private Vector3 _rpsRockOriginalScale = Vector3.one;
        private Vector3 _rpsPaperOriginalScale = Vector3.one;
        private Vector3 _rpsScissorsOriginalScale = Vector3.one;

        private readonly struct BattleAnimationSelection
        {
            public BattleAnimationSelection(bool hasWinner, bool playerWon, string winnerTrigger)
            {
                HasWinner = hasWinner;
                PlayerWon = playerWon;
                WinnerTrigger = winnerTrigger;
            }

            public bool HasWinner { get; }
            public bool PlayerWon { get; }
            public string WinnerTrigger { get; }
        }


        [Header("티라노 상승 카메라 위치 조절")]
        [Tooltip("상승 시작 시 카메라 위치값 (월드 좌표 기준)")]
        [SerializeField] private Vector3 _tyrannoWinCameraStartPosition = Vector3.zero;

        [Tooltip("티라노가 목표 높이에 도착했을 때 카메라의 추가 위치 보정값")]
        [SerializeField] private Vector3 _tyrannoWinCameraEndOffset = Vector3.zero;

        #endregion

        #region Component Initialization

        private void Awake()
        {
            _tutorial = GetComponent<TutorialDirector>();
            if (_sfxManager == null)
            {
                _sfxManager = FindFirstObjectByType<SFXManager>();
                if (_sfxManager == null)
                    Debug.LogError("[TournamentGameManager] SFXManager not found. Assign it in the Inspector.", this);
            }
            var gameJudgeComponent = GetComponent<GameJudge>();
            if (gameJudgeComponent != null)
            {
                _gameJudge = gameJudgeComponent;
            }
            else
            {
                _gameJudge = gameObject.AddComponent<GameJudge>();
            }

            var opponentAIComponent = GetComponent<TournamentOpponentAI>();
            _opponentAI = opponentAIComponent != null
                ? opponentAIComponent
                : gameObject.AddComponent<TournamentOpponentAI>();

            if (_uiManager == null)
            {
                _uiManager = FindFirstObjectByType<UIManager>();
                if (_uiManager == null)
                    Debug.LogError("[TournamentGameManager] UIManager not found. Assign it in the Inspector.", this);
            }

            if (_playerAnimator != null)
            {
                _tyrannoOriginalPosition = _playerAnimator.transform.position;
                _hasTyrannoOriginalPosition = true;
            }

            // Camera는 hand-cam 오브젝트 자신이 아니라 자식에 붙어 있다. GetComponent로는 못 찾는다.
            if (_tyrannoHandCam != null) _tyrannoHandCamera = _tyrannoHandCam.GetComponentInChildren<Camera>(true);
            if (_chickenHandCam != null) _chickenHandCamera = _chickenHandCam.GetComponentInChildren<Camera>(true);

            // 씬에서 꺼둔 상태를 시작 기준으로 삼는다. 손 공개 구간에만 켜진다.
            SetHandCamerasEnabled(false);
            DisableLegacyIntroLightning();

            CaptureRPSOriginalScales();
        }

        /// <summary>
        /// 효과음 재생. 인스펙터 참조가 비어 있어도 싱글턴으로 폴백한다.
        /// </summary>
        private void PlaySfx(SfxId id, float volumeScale = 1f)
        {
            var sfx = _sfxManager != null ? _sfxManager : SFXManager.Instance;
            if (sfx != null) sfx.Play(id, volumeScale);
        }

        #region Camera helpers (CameraManager가 없는 씬에서도 라운드가 진행되도록 전부 null 가드)

        private async UniTask MoveCameraToResultAsync()
        {
            if (_camController == null) return;
            await _camController.MoveToResultPosition();
        }

        private void SwitchToIdleCamera()
        {
            if (_camController == null) return;
            _camController.RestoreCinemachine();
            _camController.SwitchCamera(_camController.idleCam);
        }

        private void SwitchToSideCamera()
        {
            if (_camController == null) return;
            _camController.RestoreCinemachine();
            _camController.SwitchCamera(_camController.sideCam);
        }

        #endregion

        /// <summary>클립이 연출보다 짧을 때 반복 재생. 반드시 StopSfx로 끊어줘야 한다.</summary>
        private void PlayLoopSfx(SfxId id, float volumeScale = 1f)
        {
            var sfx = _sfxManager != null ? _sfxManager : SFXManager.Instance;
            if (sfx != null) sfx.PlayLoop(id, volumeScale);
        }

        private void StopSfx(SfxId id, float fadeDuration = 0.15f)
        {
            var sfx = _sfxManager != null ? _sfxManager : SFXManager.Instance;
            if (sfx != null) sfx.Stop(id, fadeDuration);
        }

        /// <summary>
        /// 승/패/무 사운드를 끊는다. 승리 팡파레(13.5초)가 댄스보다 길어서
        /// 모션이 끝나는 시점에 잘라내지 않으면 다음 라운드까지 넘어간다.
        /// </summary>
        private void StopResultSfx()
        {
            StopSfx(SfxId.RoundWin, _resultSfxFadeOutDuration);
            StopSfx(SfxId.RoundLose, _resultSfxFadeOutDuration);
            StopSfx(SfxId.RoundDraw, _resultSfxFadeOutDuration);
        }

        private void CaptureRPSOriginalScales()
        {
            if (_rpsRockImage != null) _rpsRockOriginalScale = _rpsRockImage.rectTransform.localScale;
            if (_rpsPaperImage != null) _rpsPaperOriginalScale = _rpsPaperImage.rectTransform.localScale;
            if (_rpsScissorsImage != null) _rpsScissorsOriginalScale = _rpsScissorsImage.rectTransform.localScale;
        }

        private Vector3 GetRPSOriginalScale(HandType hand)
        {
            return hand switch
            {
                HandType.Rock => _rpsRockOriginalScale,
                HandType.Paper => _rpsPaperOriginalScale,
                HandType.Scissors => _rpsScissorsOriginalScale,
                _ => Vector3.one
            };
        }

        #endregion

        private void Start()
        {
            TournamentIntro().Forget();
        }

        private async UniTaskVoid TestTyrannoWinDance()
        {
            var cancellationToken = this.GetCancellationTokenOnDestroy();

            _canInput = false;

            // 테스트를 반복할 때 닭의 Animator가 정지된 상태로 남지 않도록 초기화
            if (_opponentAnimator != null)
            {
                _opponentAnimator.speed = 1f;
            }

            // 1. 전투 UI를 숨기고 시네마틱 상태로 진입
            HideBattleUIForCinematic();
            SetHandCamerasEnabled(false);

            // 애니메이션 종료 감지를 위해 현재 상태를 미리 저장
            int playerStateHashBeforeBattle =
                GetCurrentStateHash(_playerAnimator);

            int opponentStateHashBeforeBattle =
                GetCurrentStateHash(_opponentAnimator);

            // 2. 실전처럼 티라노와 카메라를 기둥 위로 상승시킴
            await RaiseTyrannoWithCamera(cancellationToken);

            // 4. 지정한 티라노 승리 모션 재생
            if (_tutorial != null)
            {
                _tutorial.MarkVictoryMotion();
            }

            PlayBattleAnimations(GameResult.Win, _testWinTrigger);

            // 실제 승리 애니메이션 State 진입 대기
            int enteredStateHash = 0;

            while (enteredStateHash == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!_playerAnimator.IsInTransition(AnimationLayerIndex))
                {
                    AnimatorStateInfo stateInfo =
                        _playerAnimator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);

                    if (stateInfo.fullPathHash != playerStateHashBeforeBattle)
                    {
                        enteredStateHash = stateInfo.fullPathHash;
                    }
                }

                if (enteredStateHash == 0)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
            }

            // 실제 승리 애니메이션 길이 가져오기
            AnimatorStateInfo victoryStateInfo =
                _playerAnimator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);

            // 실제 재생 중인 Animation Clip 가져오기
            AnimatorClipInfo[] clips =
                _playerAnimator.GetCurrentAnimatorClipInfo(AnimationLayerIndex);

            if (clips.Length > 0)
            {
                AnimatorClipInfo clipInfo = clips[0];

                // 실제 애니메이션 재생 속도 계산
                float playbackSpeed =
                    _playerAnimator.speed *
                    victoryStateInfo.speed *
                    victoryStateInfo.speedMultiplier;

                // 애니메이션의 남은 진행 비율
                float remainingProgress =
                    Mathf.Clamp01(1f - victoryStateInfo.normalizedTime);

                // 실제 클립 길이를 기준으로 남은 시간 계산
                float actualRemainingDuration =
                    clipInfo.clip.length *
                    remainingProgress /
                    Mathf.Max(0.01f, Mathf.Abs(playbackSpeed));

                Debug.Log(
                    $"[Win Dance Test] " +
                    $"Clip: {clipInfo.clip.name}, " +
                    $"Clip Length: {clipInfo.clip.length:F2}s, " +
                    $"State Length: {victoryStateInfo.length:F2}s, " +
                    $"Playback Speed: {playbackSpeed:F2}, " +
                    $"Normalized Time: {victoryStateInfo.normalizedTime:F2}, " +
                    $"Remaining Duration: {actualRemainingDuration:F2}s"
                );

                // Spline 카메라 실행
                if (_camController != null)
                {
                    _camController.RestoreCinemachine();

                    _camController.PlayWinSplineCamera(
                        _testWinTrigger,
                        actualRemainingDuration,
                        cancellationToken
                    ).Forget();
                }
            }
            else
            {
                Debug.LogWarning(
                    "[Win Dance Test] 재생 중인 Animation Clip을 찾지 못했습니다."
                );
            }
            // 5. 승리 모션이 끝날 때까지 대기
            await WaitForBattleAnimationsToFinish(
                playerStateHashBeforeBattle,
                opponentStateHashBeforeBattle,
                cancellationToken
            );

            StopResultSfx();

            // 6. 닭의 원래 위치와 회전 저장
            if (_opponentAnimator == null)
            {
                Debug.LogWarning(
                    "[Win Dance Test] Opponent Animator가 연결되지 않았습니다."
                );
                return;
            }

            if (_tutorial != null)
            {
                _tutorial.MarkChickenDefeat();
            }

            Transform chicken = _opponentAnimator.transform;

            Vector3 defaultPosition = chicken.localPosition;
            Quaternion defaultRotation = chicken.localRotation;

            // 7. 실전처럼 카메라를 닭 정면 시점으로 이동
            await MoveCameraToChickenFront(cancellationToken);

            // 8. 정면 카메라에서 닭이 위로 날아오르는 장면 재생
            await PlayChickenDefeatHalfway(cancellationToken);

            // 9. 실전처럼 사이드 카메라로 전환
            SwitchToSideCamera();

            // 닭을 원래 위치로 되돌린 후 최종 날아가는 연출 진행
            chicken.localPosition = defaultPosition;
            chicken.localRotation = defaultRotation;

            // 10. 닭이 다시 상승한 뒤 뒤쪽으로 날아가는 장면 재생
            await PlayChickenFinalDefeat(cancellationToken);

            // 11. 실전과 동일하게 닭의 마지막 포즈 유지
            _opponentAnimator.speed = 0f;

            Debug.Log(
                "[Win Dance Test] 티라노 승리 및 닭 패배 연출 완료"
            );
        }

        #region TournamentIntro

        private async UniTask TournamentIntro()
        {
            var cancellationToken = this.GetCancellationTokenOnDestroy();
            _canInput = false;
            InitializeMatch();
            HideBattleUIForCinematic();
            SwitchToIdleCamera();

            if (_tutorial != null)
            {
                // 튜토리얼 안내 / 영상 이후 8강 보상 연출을 마친 뒤 VS 연출을 시작한다.
                if (_startBackGround != null) _startBackGround.SetActive(false);
                if (_playerCanvas != null) _playerCanvas.SetActive(false);
                if (_opponentCanvas != null) _opponentCanvas.SetActive(false);
                SetBattleUIVisible(true);
                ShowRPSSelectUI();
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, cancellationToken);
                if (_tutorial.PaperUnlockOnEntry)
                    await _tutorial.UnlockPaper(cancellationToken);
                else
                    await _tutorial.ShowGuide(cancellationToken);
            }

            SetBattleUIVisible(false);
            await PlayCanvasIntroAnimation(cancellationToken);
            SetBattleUIVisible(true);
            StartRound().Forget();
        }

        #endregion

        #region PlayCanvasIntroAnimation

        private async UniTask PlayCanvasIntroAnimation(CancellationToken cancellationToken)
        {
            // Missing optional portrait art must not prevent the match from starting.
            if (_playerCanvas == null || _opponentCanvas == null)
            {
                if (_startBackGround != null) _startBackGround.SetActive(false);
                if (_playerCanvas != null) _playerCanvas.SetActive(false);
                if (_opponentCanvas != null) _opponentCanvas.SetActive(false);
                return;
            }

            if (_startBackGround != null) _startBackGround.SetActive(true);
            var playerRect = _playerCanvas.GetComponent<RectTransform>();
            var opponentRect = _opponentCanvas.GetComponent<RectTransform>();
            var playerFinalPos = Vector2.zero;
            var opponentFinalPos = Vector2.zero;

            Vector2 playerStartPos = new Vector2(-1050f, 0);
            Vector2 opponentStartPos = new Vector2(1050f, 0);

            if (playerRect != null)
            {
                playerRect.anchoredPosition = playerStartPos;
                _playerCanvas.gameObject.SetActive(true);
            }

            if (opponentRect != null)
            {
                opponentRect.anchoredPosition = opponentStartPos;
                _opponentCanvas.gameObject.SetActive(true);
            }

            // 캐릭터 두 개가 닿을 때까지 걸리는 시간은 빠르게(2f→1f),
            // 줄인 만큼(1f)은 닿은 뒤 대기 시간에 보태서 전체 길이는 유지
            var animationDuration = 1f;
            var meetTime = 2f;
            var fadeOutTime = 0.5f;

            var elapsedTime = 0f;
            while (elapsedTime < animationDuration)
            {
                elapsedTime += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsedTime / animationDuration);

                if (playerRect != null)
                    playerRect.anchoredPosition = Vector2.Lerp(playerStartPos, playerFinalPos, t);

                if (opponentRect != null)
                    opponentRect.anchoredPosition = Vector2.Lerp(opponentStartPos, opponentFinalPos, t);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            // 두 캐릭터가 중앙에 만나는 순간 불길과 불씨가 퍼진다.
            IntroFireBurst.PlayAsync(
                _playerCanvas.transform.parent as RectTransform,
                _roundStartFlameTexture, _roundStartEmberTexture,
                _roundStartFireDuration, cancellationToken).Forget();

            await UniTask.Delay((int)(meetTime * 1000), cancellationToken: cancellationToken);

            var playerGraphics = _playerCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            var opponentGraphics = _opponentCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);

            // 원래 색 저장(재사용 대비)
            var playerOriginal = new Color[playerGraphics.Length];
            var opponentOriginal = new Color[opponentGraphics.Length];
            for (int i = 0; i < playerGraphics.Length; i++) playerOriginal[i] = playerGraphics[i].color;
            for (int i = 0; i < opponentGraphics.Length; i++) opponentOriginal[i] = opponentGraphics[i].color;

            var elapsed = 0f;
            while (elapsed < fadeOutTime)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / fadeOutTime;
                float a = Mathf.Lerp(1f, 0f, t);

                SetAlpha(playerGraphics, a);
                SetAlpha(opponentGraphics, a);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            if (_startBackGround != null) _startBackGround.SetActive(false);
            _playerCanvas.SetActive(false);
            _opponentCanvas.SetActive(false);

            // 알파/색상 복구 (다음번 인트로 재사용용)
            RestoreColors(playerGraphics, playerOriginal);
            RestoreColors(opponentGraphics, opponentOriginal);
        }

        private void DisableLegacyIntroLightning()
        {
            if (_roundStartLightningCamera != null)
                _roundStartLightningCamera.enabled = false;

            if (_roundStartLightningView != null)
                _roundStartLightningView.SetActive(false);

            if (_roundStartLightning != null)
                _roundStartLightning.gameObject.SetActive(false);
        }

        private void SetAlpha(Graphic[] graphics, float a)
        {
            for (int i = 0; i < graphics.Length; i++)
            {
                var c = graphics[i].color;
                c.a = a;
                graphics[i].color = c;
            }
        }

        private void RestoreColors(Graphic[] graphics, Color[] originals)
        {
            int len = Mathf.Min(graphics.Length, originals.Length);
            for (int i = 0; i < len; i++)
            {
                graphics[i].color = originals[i];
            }
        }

        #endregion

        private void Update()
        {
            HandleInput();
        }

        #region HandleInput

        private void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.Q))
                SelectHandFromKey(KeyCode.Q);
            else if (Input.GetKeyDown(KeyCode.W))
                SelectHandFromKey(KeyCode.W);
            else if (Input.GetKeyDown(KeyCode.E))
                SelectHandFromKey(KeyCode.E);
        }

        private void SelectHandFromKey(KeyCode key)
        {
            if (!_canInput || Time.timeScale <= 0f) return;

            HandType? hand = key switch
            {
                KeyCode.Q => HandType.Scissors,
                KeyCode.W => HandType.Paper,
                KeyCode.E => HandType.Rock,
                _ => null
            };
            if (!hand.HasValue) return;
            if (IsHandSealed(hand.Value))
            {
                ShowSealedWarning($"{key}를 누를 수 없습니다!");
                return;
            }
            Debug.Log($"{key} key pressed: {hand.Value}");
            SelectHand(hand.Value);
        }

        #endregion

        private bool IsHandSealed(HandType hand)
        {
            // 튜토리얼에서는 잠긴 상태를 유지하고, 영상 이후 8강 입장 연출에서 해금한다.
            return _tutorial != null && hand == HandType.Paper && !_tutorial.PaperUnlocked;
        }

        private CancellationTokenSource _warningCts;

        private void ShowSealedWarning(string message)
        {
            if (_sealedWarningText == null) return;

            _warningCts?.Cancel();
            _warningCts?.Dispose();
            _warningCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());

            PlaySfx(SfxId.HandSealed);
            _sealedWarningText.text = message;
            _sealedWarningText.gameObject.SetActive(true);
            HideSealedWarningAfterDelay(_warningCts.Token).Forget();
        }

        private async UniTaskVoid HideSealedWarningAfterDelay(CancellationToken token)
        {
            await UniTask.Delay(1000, cancellationToken: token);
            if (_sealedWarningText != null)
                _sealedWarningText.gameObject.SetActive(false);
        }

        private void SelectHand(HandType handType)
        {
            Debug.Log($"SelectHand called - handType: {handType}, canInput: {_canInput}");
            if (!_canInput || Time.timeScale <= 0f || IsHandSealed(handType)) return;

            _selectedHand = handType;
            PlaySfx(SfxId.HandSelect);
            HighlightRPSSelection(handType);
        }

        private async UniTaskVoid StartRound()
        {
            if (_roundInProgress) return;

            _roundInProgress = true;
            var cancellationToken = this.GetCancellationTokenOnDestroy();
            await UniTask.Delay(500, cancellationToken: cancellationToken);
            await StartCountdownAndBattle(cancellationToken);
        }

        private void OnDestroy()
        {
            _warningCts?.Cancel();
            _warningCts?.Dispose();
            _warningCts = null;
        }

        #region StartCountdownAndBattle

        private async UniTask StartCountdownAndBattle(CancellationToken cancellationToken)
        {
            _selectedHand = null;
            ShowRPSSelectUI();
            _canInput = true;

            if (_camController != null)
            {
                _camController.RestoreCinemachine();
                _camController.BeginIntroSequence(skipInitialWait: true, waitForChant: true);
            }

            try
            {
                if (_balloon != null) _balloon.SetActive(true);
                await ExecuteCountdownAnimations(cancellationToken);

                // "보"가 끝난 뒤에만 줌아웃하고, 도착한 자리에서 숫자를 센다.
                if (_camController != null)
                {
                    _camController.AllowIntroZoomOut();
                    await UniTask.WaitUntil(() => _camController.IntroSequenceComplete, cancellationToken: cancellationToken);
                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, cancellationToken);
                    var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
                    if (brain != null)
                        await UniTask.WaitUntil(() => !brain.IsBlending, cancellationToken: cancellationToken);
                }

                await RunRoundNumberCountdown(cancellationToken);
            }
            finally
            {
                _canInput = false;
            }

            // 입력 시간이 끝나면 미선택 손을 확정한다. 튜토리얼에서 잠긴 보는 제외한다.
            if (!_selectedHand.HasValue)
            {
                _selectedHand = IsHandSealed(HandType.Paper)
                    ? (UnityEngine.Random.Range(0, 2) == 0 ? HandType.Rock : HandType.Scissors)
                    : (HandType)UnityEngine.Random.Range(0, 3);
                PlaySfx(SfxId.HandSelect);
                HighlightRPSSelection(_selectedHand.Value);
            }

            await PlayBattleStart(cancellationToken);

            HighlightRPSSelection(_selectedHand.Value);
            PlayRPSSelectionPop(_selectedHand.Value);
            bool startNextRound = await ProcessRound(_selectedHand.Value, cancellationToken);

            _selectedHand = null;
            _roundInProgress = false;
            if (startNextRound) StartRound().Forget();
        }

        #endregion

        private async UniTask RunRoundNumberCountdown(CancellationToken cancellationToken)
        {
            if (_tutorial != null && !_tutorial.PaperUnlockOnEntry)
            {
                await _tutorial.RunNumberCountdown(cancellationToken);
                return;
            }

            if (_rpsSelectCanvas == null || _countdownNumberSprites == null || _countdownNumberSprites.Length < 3)
                return;

            if (_roundNumberImage == null)
            {
                var number = new GameObject("Round Countdown", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                number.layer = _rpsSelectCanvas.layer;
                number.transform.SetParent(_rpsSelectCanvas.transform, false);
                _roundNumberImage = number.GetComponent<Image>();
                _roundNumberImage.raycastTarget = false;
                _roundNumberImage.preserveAspect = true;
                _roundNumberImage.rectTransform.anchoredPosition = new Vector2(0f, 80f);
                _roundNumberImage.rectTransform.sizeDelta = new Vector2(150f, 195f);
            }

            _roundNumberImage.transform.SetAsLastSibling();
            _roundNumberImage.gameObject.SetActive(true);
            try
            {
                for (int index = 0; index < 3; index++)
                {
                    _roundNumberImage.sprite = _countdownNumberSprites[index];
                    await UniTask.Delay(1200, cancellationToken: cancellationToken);
                }
            }
            finally
            {
                if (_roundNumberImage != null) _roundNumberImage.gameObject.SetActive(false);
            }
        }

        private async UniTask PlayBattleStart(CancellationToken cancellationToken)
        {
            if (_rpsSelectCanvas == null || _battleTextSprite == null || _battleAttackTextSprite == null)
                return;

            if (_battleStartImage == null)
            {
                var banner = new GameObject("Battle Start", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                banner.layer = _rpsSelectCanvas.layer;
                banner.transform.SetParent(_rpsSelectCanvas.transform, false);
                _battleStartImage = banner.GetComponent<Image>();
                _battleStartImage.raycastTarget = false;
                _battleStartImage.preserveAspect = true;
                var bannerRect = _battleStartImage.rectTransform;
                bannerRect.anchorMin = Vector2.zero;
                bannerRect.anchorMax = Vector2.one;
                bannerRect.offsetMin = bannerRect.offsetMax = Vector2.zero;
            }

            var rect = _battleStartImage.rectTransform;
            rect.SetAsLastSibling();
            rect.localScale = Vector3.one;
            _battleStartImage.color = Color.white;
            _battleStartImage.sprite = _battleTextSprite;
            _battleStartImage.gameObject.SetActive(true);

            try
            {
                await DelayIfNeeded(_battleTextDuration, cancellationToken);

                // 두 PNG의 글자 위치가 같다. 같은 Image를 교체해 할퀸 자국을 찍는다.
                _battleStartImage.sprite = _battleAttackTextSprite;
                for (float elapsed = 0f; elapsed < _battleAttackDuration; elapsed += Time.deltaTime)
                {
                    rect.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, Mathf.Clamp01(elapsed / 0.12f));
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }

                rect.localScale = Vector3.one;
                for (float elapsed = 0f; elapsed < 0.15f; elapsed += Time.deltaTime)
                {
                    _battleStartImage.color = new Color(1f, 1f, 1f, 1f - elapsed / 0.15f);
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
            }
            finally
            {
                if (_battleStartImage != null)
                {
                    _battleStartImage.gameObject.SetActive(false);
                    _battleStartImage.color = Color.white;
                    _battleStartImage.rectTransform.localScale = Vector3.one;
                }
            }
        }

        #region ExecuteCountdownAnimations

        private async UniTask ExecuteCountdownAnimations(CancellationToken cancellationToken)
        {
            // 구호 클립이 가위·바위·보 표시보다 짧으므로 표시가 끝날 때까지 반복한다.
            // 취소로 빠져나가도 소리가 남지 않도록 finally에서 반드시 끊는다.
            PlayLoopSfx(SfxId.CountdownChant);
            try
            {
                await RunCountdownSequence(cancellationToken);
            }
            finally
            {
                StopSfx(SfxId.CountdownChant);
            }
        }

        private async UniTask RunCountdownSequence(CancellationToken cancellationToken)
        {
            if (_roundStartUIScissors)
            {
                _roundStartUIScissors.SetActive(true);
                await UITweenUtil.ScaleUpAndFadeOutAsync(
                    _roundStartUIScissors.transform,
                    new Vector3(1.2f, 1.2f, 1f),
                    new Vector3(1.8f, 1.8f, 1.5f),
                    _countdownStepDuration,
                    0.5f,
                    cancellationToken
                );
                await DelayIfNeeded(_countdownGapDuration, cancellationToken);
            }

            if (_roundStartUIRock)
            {
                _roundStartUIRock.SetActive(true);
                await UITweenUtil.ScaleUpAndFadeOutAsync(
                    _roundStartUIRock.transform,
                    new Vector3(1.2f, 1.2f, 1f),
                    new Vector3(1.8f, 1.8f, 1.5f),
                    Mathf.Max(0.5f, _countdownStepDuration - _paperAdvanceDuration),
                    0.5f,
                    cancellationToken
                );
                await DelayIfNeeded(_countdownGapDuration, cancellationToken);
            }

            if (_roundStartUIPaper)
            {
                // 닭 정면 샷이 끝나고 대회 앞 구도로 전환될 때까지 "보"를 늦춘다.
                if (_camController != null)
                    await UniTask.WaitUntil(() => _camController.IntroPaperShotReady, cancellationToken: cancellationToken);

                _roundStartUIPaper.SetActive(true);
                await UITweenUtil.ScaleUpAndFadeOutAsync(
                    _roundStartUIPaper.transform,
                    new Vector3(1.2f, 1.2f, 1f),
                    new Vector3(1.8f, 1.8f, 1.5f),
                    _countdownStepDuration * _paperDurationScale,
                    0.5f * _paperDurationScale,
                    cancellationToken
                );
            }

            if (_balloon)
            {
                // "보" 타이밍에 말풍선을 가위/바위처럼 가만히 두고 그냥 비활성화
                await DelayIfNeeded(Mathf.Max(0.25f, _countdownGapDuration + 0.1f), cancellationToken);
                _balloon.SetActive(false);
            }
        }

        private static async UniTask DelayIfNeeded(float delaySeconds, CancellationToken cancellationToken)
        {
            if (delaySeconds <= 0f)
            {
                return;
            }

            await UniTask.Delay((int)(delaySeconds * 1000f), cancellationToken: cancellationToken);
        }

        #endregion

        #region InitializeMatch

        private void InitializeMatch()
        {
            if (_matchData == null) _matchData = new MatchData();
            _matchData.SetStage(_currentStage);
            var history = BattleHistoryManager.Instance;
            if (history == null)
                history = new GameObject("BattleHistoryManager").AddComponent<BattleHistoryManager>();
            history.StartNewMatch(_currentStage);
            _matchRecord = history.CurrentMatch;

            if (_uiManager != null)
            {
                _uiManager.InitializeHealthBars(_currentStage);
                // 승리 점수 pip 초기화 (모두 기본 이미지 ON)
                _uiManager.UpdateVictoryScore(_matchData.PlayerWins, _matchData.OpponentWins);
            }

            UpdateUI();
        }

        #endregion

        private int GetMaxHealthForStage(TournamentStage stage, bool isPlayer)
        {
            return TournamentRules.GetMaxHealthForStage(stage, isPlayer);
        }

        #region ProcessRound
        private async UniTask<AnimatorStateInfo> WaitForAnimatorStateEntry(
            Animator animator,
            int previousStateHash,
            CancellationToken cancellationToken)
        {
            if (!CanUseAnimator(animator))
            {
                return default;
            }

            float elapsed = 0f;
            float timeout = 1.5f;

            while (elapsed < timeout)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!CanUseAnimator(animator)) return default;

                if (!animator.IsInTransition(AnimationLayerIndex))
                {
                    AnimatorStateInfo stateInfo =
                        animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);

                    if (stateInfo.fullPathHash != previousStateHash)
                    {
                        return stateInfo;
                    }
                }

                elapsed += Time.deltaTime;

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken
                );
            }

            return default;
        }
        private async UniTask<bool> ProcessRound(HandType playerHand, CancellationToken cancellationToken)
        {
            _canInput = false;
            var opponentHand = GenerateOpponentHand(playerHand);
            var result = _gameJudge.DetermineResult(playerHand, opponentHand);
            _matchData.RecordResult(result);
            BattleHistoryManager.Instance?.RecordRound(playerHand, opponentHand, result);

            // A draw keeps both scores unchanged, but still needs an explicit result.
            if (result == GameResult.Draw)
            {
                Debug.Log("[ProcessRound] 비김! 손 모션 보여주고 바로 다시 라운드 시작");

                // 카메라 캐릭터쪽으로 이동
                SetBattleUIVisible(false);
                await MoveCameraToResultAsync();

                await ShowHandResultPreview(playerHand, opponentHand, cancellationToken);
                HideRPSSelectUI();
                SetBattleUIVisible(true);
                if (_uiManager != null) _uiManager.ShowResultUI(GameResult.Draw);
                PlaySfx(SfxId.RoundDraw);

                // 카메라 복귀
                SwitchToIdleCamera();
                await UniTask.Delay(1000, cancellationToken: cancellationToken);
                if (_uiManager != null) _uiManager.HideResultUI();
                StopResultSfx();

                ResetAnimations();
                return true;
            }

            // === MainCamera를 결과 좌표로 직접 이동 ===
            SetBattleUIVisible(false);
            await MoveCameraToResultAsync();

            await ShowHandResultPreview(playerHand, opponentHand, cancellationToken);

            SetBattleUIVisible(true);

            // === 승패 문구를 먼저 화면 가운데에 표시 ===
            if (_uiManager != null)
            {
                _uiManager.ShowResultUI(result);
            }

            // === 문구 표시 후 대기 → 그 다음 댄스 ===
            await UniTask.Delay((int)(_resultTextDelay * 1000f), cancellationToken: cancellationToken);

            // 여기부터 승리/패배 연출. 끝날 때까지 전투 UI를 전부 감춘다.
            HideBattleUIForCinematic();

            // === 배틀 애니메이션 재생 (Win/Lose 모션) ===
            int playerStateHashBeforeBattle = GetCurrentStateHash(_playerAnimator);
            int opponentStateHashBeforeBattle = GetCurrentStateHash(_opponentAnimator);
            string playerWinTrigger = result == GameResult.Win
                ? GetRandomTrigger(_playerWinTriggers, "Win")
                : null;

            // === 승리/패배 연출 준비 ===
            if (result == GameResult.Win)
            {
                if (_tutorial != null)
                {
                    _tutorial.MarkVictoryMotion();
                }

                // 1. 티라노 + 현재 카메라 공통 상승
                await RaiseTyrannoWithCamera(cancellationToken);

            }
            // 3. 배틀 애니메이션 재생
            var battleAnimation = PlayBattleAnimations(result, playerWinTrigger);

            // 4. 승리 애니메이션의 실제 길이를 감지하고 Spline 실행
            if (result == GameResult.Win && _camController != null)
            {
                AnimatorStateInfo victoryStateInfo =
                    await WaitForAnimatorStateEntry(
                        _playerAnimator,
                        playerStateHashBeforeBattle,
                        cancellationToken
                    );

                if (victoryStateInfo.fullPathHash != 0)
                {
                    // 실제 재생 중인 Animation Clip 가져오기
                    AnimatorClipInfo[] clips =
                        _playerAnimator.GetCurrentAnimatorClipInfo(AnimationLayerIndex);

                    if (clips.Length > 0)
                    {
                        AnimatorClipInfo clipInfo = clips[0];

                        // 실제 애니메이션 재생 속도 계산
                        float playbackSpeed =
                            _playerAnimator.speed *
                            victoryStateInfo.speed *
                            victoryStateInfo.speedMultiplier;

                        // 애니메이션의 남은 진행 비율
                        float remainingProgress =
                            Mathf.Clamp01(1f - victoryStateInfo.normalizedTime);

                        // 실제 클립 길이를 기준으로 남은 시간 계산
                        float actualRemainingDuration =
                            clipInfo.clip.length *
                            remainingProgress /
                            Mathf.Max(0.01f, Mathf.Abs(playbackSpeed));

                        Debug.Log(
                            $"[Win Animation] " +
                            $"Clip: {clipInfo.clip.name}, " +
                            $"Clip Length: {clipInfo.clip.length:F2}s, " +
                            $"State Length: {victoryStateInfo.length:F2}s, " +
                            $"Playback Speed: {playbackSpeed:F2}, " +
                            $"Normalized Time: {victoryStateInfo.normalizedTime:F2}, " +
                            $"Remaining Duration: {actualRemainingDuration:F2}s"
                        );
                        _camController.RestoreCinemachine();

                        // 애니메이션 종료 시점에 맞춰 Spline 실행
                        _camController.PlayWinSplineCamera(
                            playerWinTrigger,
                            actualRemainingDuration,
                            cancellationToken
                        ).Forget();
                    }
                    else
                    {
                        Debug.LogWarning("[Win Animation] 재생 중인 Animation Clip을 찾지 못했습니다.");
                    }
                }
                else
                {
                    Debug.LogWarning(
                        "[Win Animation] 승리 애니메이션 State 진입을 감지하지 못했습니다."
                    );
                }
            }

            // 5. 비승리 결과의 기존 카메라 처리
            bool isChickenFinalDefeat = IsChickenFinalDefeat(result);

            if (battleAnimation.HasWinner &&
                _camController != null &&
                result != GameResult.Win)
            {
                _camController.RestoreCinemachine();

                _camController.SwitchWinCamera(
                    battleAnimation.PlayerWon,
                    battleAnimation.WinnerTrigger
                );
            }

            if (_uiManager != null)
            {
                _uiManager.ShowBattleResult(playerHand, opponentHand, result);
            }

            // === 히트스톱 + 카메라 쉐이크 + 히트플래시 + VFX (타격감) ===
            // 타격음은 히트스톱과 같은 프레임에 나가야 한다. AudioSource는 timeScale의 영향을 받지 않는다.
            PlaySfx(SfxId.Impact);
            HitStop.Instance.Play(_hitStopDuration);
            if (_camController != null && _camController.cameraShake != null)
            {
                _camController.cameraShake.PlayImpactShake(null, _shakeMultiplier);
            }
            PlayHitEffects(result);

            // === QWE 아이콘 승패 반응 ===
            HighlightRPSResult(result);

            // === 2선승제: 반피 헤롱헤롱 체크 ===
            CheckHalfHealthStagger(result);

            // === 댄스 애니메이션이 끝날 때까지 대기한 후 HP 감소 ===
            if (isChickenFinalDefeat)
            {
                // 티라노의 승리 춤이 완전히 끝난 다음 전장 전체 샷으로 빠진다.
                await WaitForBattleAnimationsToFinish(
                    playerStateHashBeforeBattle,
                    opponentStateHashBeforeBattle,
                    cancellationToken);

                StopResultSfx();

                // 닭이 돌아갈 기본 위치 저장
                if (_tutorial != null) _tutorial.MarkChickenDefeat();
                Transform chicken = _opponentAnimator.transform;
                Vector3 defaultPosition = chicken.localPosition;
                Quaternion defaultRotation = chicken.localRotation;

                // 정면에서 꼭대기까지만 떠오름
                await MoveCameraToChickenFront(cancellationToken);
                await PlayChickenDefeatHalfway(cancellationToken);

                // 사이드캠 상태에서 닭이 날아가 바닥에 고꾸라진다.
                SwitchToSideCamera();
                chicken.localPosition = defaultPosition;
                chicken.localRotation = defaultRotation;
                await PlayChickenFinalDefeat(cancellationToken);

                // 씬이 전환될 때까지 쓰러진 포즈가 다시 Idle로 돌아가지 않게 유지한다.
                if (_opponentAnimator != null)
                {
                    _opponentAnimator.speed = 0f;
                }
            }
            else
            {
                await WaitForBattleAnimationsToFinish(
                    playerStateHashBeforeBattle,
                    opponentStateHashBeforeBattle,
                    cancellationToken);
                StopResultSfx();
            }

            if (_tutorial != null && isChickenFinalDefeat)
            {
                UpdateHealthBars();
                BattleHistoryManager.Instance?.CompleteMatch(GameResult.Win);
                await UniTask.Delay(700, cancellationToken: cancellationToken);
                await ShowMatchResult(cancellationToken);
                SceneController.Instance.LoadScene("02TutorialEnd");
                return false;
            }

            // 연출 끝 → 상시 HUD(체력바 / QWE) 복구.
            // 카운트다운 UI는 다음 라운드에서 다시 켜지므로 여기서 되살리지 않는다.
            SetBattleUIVisible(true);

            UpdateHealthBars();

            // === 카메라 복귀: Cinemachine 다시 활성화 ===
            SwitchToIdleCamera();
            await UniTask.Delay(500, cancellationToken: cancellationToken);

            // HP 감소 애니메이션 추가 대기
            if (_postHpDelay > 0f)
            {
                await UniTask.Delay((int)(_postHpDelay * 1000f), cancellationToken: cancellationToken);
            }

            // === 사망 체크 (Enemy HP <= 0) ===
            bool isDeathRound = CheckDeathAnimation(result) || isChickenFinalDefeat;
            if (isDeathRound)
            {
                // TODO: 실제 Death/Fall 애니메이션 길이에 맞춰 조정
                await UniTask.Delay(1000, cancellationToken: cancellationToken);
            }

            await UniTask.Delay((int)(_resultDisplayTime * 1000f), cancellationToken: cancellationToken);

            if (!isDeathRound)
            {
                ResetAnimations();
            }

            UpdateUI();
            if (_matchData.IsMatchOver())
            {
                await HandleMatchEnd(cancellationToken);
                return false;
            }

            return true;
        }

        private void ApplyHandCamPositions(HandType playerHand, HandType opponentHand)
        {
            // 티라노 = Player, 닭 = Opponent. 손모양(가위/바위/보)마다 손이 도착하는
            // 위치가 달라서 캐릭터당 좌표 1개로는 안 된다 → 6종 좌표에서 골라 적용한다.
            ApplyHandCamPose(_tyrannoHandCam, _tyrannoHandCamera, isTyranno: true, playerHand);
            ApplyHandCamPose(_chickenHandCam, _chickenHandCamera, isTyranno: false, opponentHand);
        }

        private void ApplyHandCamPose(Transform camTransform, Camera cam, bool isTyranno, HandType hand)
        {
            if (camTransform == null) return;

            // 자동추적(HandPreviewFollow)은 끄고 고정 좌표로 프레이밍한다.
            // 부모뿐 아니라 자식(카메라)에 붙어 있어도 확실히 꺼지도록 전부 순회한다.
            // 하나라도 켜져 있으면 LateUpdate가 매 프레임 카메라를 손 위치로 되돌려 버린다.
            var follows = camTransform.GetComponentsInChildren<HandPreviewFollow>(true);
            for (int i = 0; i < follows.Length; i++) follows[i].enabled = false;

            // 실제로 화면을 그리는 건 자식 Camera다. 그 Transform을 직접 세팅해야
            // "카메라로 보이는 구도"가 그대로 저장/복원된다(캡처도 이 Transform을 읽는다).
            // cam이 없는 예외 상황에서만 부모 Transform으로 폴백한다.
            Transform target = cam != null ? cam.transform : camTransform;

            string who = isTyranno ? "티라노" : "닭";

            // 라이브러리 미할당이거나 아직 캡처 안 된 손모양이면 기존 고정 좌표로 폴백.
            // (빈 라이브러리의 원점(0,0,0)으로 카메라가 튀는 것을 막는다.)
            if (_handCamPoses == null ||
                !_handCamPoses.TryGetPose(isTyranno, hand, out var pose))
            {
                target.position = isTyranno
                    ? new Vector3(-3.858f, 2.232f, 1.201f)
                    : new Vector3(-4.632f, 1.468f, -1.245f);
                target.rotation = Quaternion.Euler(0f, 90f, 0f);
                Debug.Log($"[HandCam] {who} {hand} → 폴백 좌표 사용 (아직 캡처 안 됨). lib={_handCamPoses != null}", this);
                return;
            }

            target.position = pose.position;
            target.rotation = Quaternion.Euler(pose.eulerAngles);
            if (cam != null && pose.fieldOfView > 0f)
                cam.fieldOfView = pose.fieldOfView;

            Debug.Log($"[HandCam] {who} {hand} → 캡처 좌표 적용: target.pos={target.position}, fov={(cam != null ? cam.fieldOfView : -1f)}, follow끔={follows.Length}개", this);
        }

        private void RestoreHandCamFollow()
        {
            RestoreFollowUnder(_tyrannoHandCam);
            RestoreFollowUnder(_chickenHandCam);
        }

        private static void RestoreFollowUnder(Transform camTransform)
        {
            if (camTransform == null) return;
            var follows = camTransform.GetComponentsInChildren<HandPreviewFollow>(true);
            for (int i = 0; i < follows.Length; i++) follows[i].enabled = true;
        }

        /// <summary>
        /// 손 클로즈업 카메라 2대를 토글한다. 이 둘은 각각 독립된 Base 카메라라
        /// 켜져 있는 동안 씬을 통째로 한 번씩 더 렌더링한다. 손 공개 구간에만 켠다.
        /// </summary>
        private void SetHandCamerasEnabled(bool enabled)
        {
            if (_tyrannoHandCamera != null) _tyrannoHandCamera.enabled = enabled;
            if (_chickenHandCamera != null) _chickenHandCamera.enabled = enabled;
            // 손 카메라는 기존 씬 조명으로만 촬영한다. 확대용 보조 조명은 사용하지 않는다.
            if (_tyrannoHandLight != null) _tyrannoHandLight.enabled = false;
            if (_chickenHandLight != null) _chickenHandLight.enabled = false;
        }

        private async UniTask ShowHandResultPreview(
            HandType playerHand,
            HandType opponentHand,
            CancellationToken cancellationToken)
        {
            int playerStateHashBeforeHand = GetCurrentStateHash(_playerAnimator);
            int opponentStateHashBeforeHand = GetCurrentStateHash(_opponentAnimator);

            PlaySfx(SfxId.HandReveal);
            PlayHandAnimation(_playerAnimator, playerHand);
            PlayHandAnimation(_opponentAnimator, opponentHand);

            ApplyHandCamPositions(playerHand, opponentHand);
            SetHandCamerasEnabled(true);
            if (_cameraCanvas != null)
                _cameraCanvas.SetActive(true);

            bool useSpritePreview = _cameraCanvas == null;
            try
            {
                if (useSpritePreview && _uiManager != null)
                    _uiManager.ShowHandPreview(playerHand, opponentHand);
                Animator borrowedPaperAnimator = null;
                if (playerHand == HandType.Paper && _playerHandRawImage != null &&
                    _borrowedPaperPreviewPrefab != null)
                {
                    if (_borrowedPaperPreview == null)
                    {
                        // Keep the preview model outside the arena and all gameplay cameras.
                        _borrowedPaperPreview = Instantiate(_borrowedPaperPreviewPrefab,
                            new Vector3(10000f, 10000f, 10000f), Quaternion.identity, transform);
                    }
                    borrowedPaperAnimator = _borrowedPaperPreview.Begin(_playerHandRawImage);
                    if (borrowedPaperAnimator != null && _tyrannoHandCamera != null)
                        _tyrannoHandCamera.enabled = false;
                }

                await UniTask.WhenAll(
                    HoldHandPoseAtEndAsync(
                        playerStateHashBeforeHand,
                        opponentStateHashBeforeHand,
                        cancellationToken,
                        borrowedPaperAnimator),
                    UniTask.Delay((int)(_rawImageDisplayTime * 1000f), cancellationToken: cancellationToken)
                );
            }
            finally
            {
                if (useSpritePreview && _uiManager != null) _uiManager.HideHandPreview();
                if (_borrowedPaperPreview != null) _borrowedPaperPreview.End();
                RestoreHandCamFollow();
                SetHandCamerasEnabled(false);
                if (_cameraCanvas != null)
                    _cameraCanvas.SetActive(false);
            }
        }

        private async UniTask HoldHandPoseAtEndAsync(
            int playerPreviousStateHash,
            int opponentPreviousStateHash,
            CancellationToken cancellationToken,
            Animator borrowedPaperAnimator = null)
        {
            if (_handPoseFreezeDuration <= 0f)
            {
                return;
            }

            float playerSpeed = _playerAnimator != null ? _playerAnimator.speed : 1f;
            float opponentSpeed = _opponentAnimator != null ? _opponentAnimator.speed : 1f;

            try
            {
                await UniTask.WhenAll(
                    FreezeAnimatorAtHandPoseEndAsync(_playerAnimator, playerPreviousStateHash, cancellationToken),
                    FreezeAnimatorAtHandPoseEndAsync(_opponentAnimator, opponentPreviousStateHash, cancellationToken),
                    FreezeAnimatorAtHandPoseEndAsync(borrowedPaperAnimator, 0, cancellationToken)
                );

                await UniTask.Delay((int)(_handPoseFreezeDuration * 1000f), cancellationToken: cancellationToken);
            }
            finally
            {
                if (_playerAnimator != null)
                    _playerAnimator.speed = playerSpeed;

                if (_opponentAnimator != null)
                    _opponentAnimator.speed = opponentSpeed;
            }
        }

        private async UniTask FreezeAnimatorAtHandPoseEndAsync(
            Animator animator,
            int previousStateHash,
            CancellationToken cancellationToken)
        {
            if (!CanUseAnimator(animator))
            {
                return;
            }

            float waitForEnterTimeout = 1.5f;
            float waitForEndTimeout = Mathf.Max(1f, _rawImageDisplayTime);
            float elapsed = 0f;
            int handStateHash = 0;

            while (elapsed < waitForEnterTimeout)
            {
                if (!CanUseAnimator(animator)) return;
                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);
                // Wait for the incoming blend to finish before treating this as
                // the hand pose. A transition alone does not mean the hand is ready.
                if (!animator.IsInTransition(AnimationLayerIndex) &&
                    stateInfo.fullPathHash != previousStateHash)
                {
                    handStateHash = stateInfo.fullPathHash;
                    break;
                }

                elapsed += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            if (handStateHash == 0)
            {
                return;
            }

            elapsed = 0f;
            while (elapsed < waitForEndTimeout)
            {
                if (!CanUseAnimator(animator)) return;
                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);
                if (stateInfo.fullPathHash != handStateHash)
                {
                    return;
                }

                if (stateInfo.normalizedTime >= _handPoseFreezeNormalizedTime ||
                    animator.IsInTransition(AnimationLayerIndex))
                {
                    // An outgoing blend can start before the configured hold time
                    // (the chicken returns to Idle at 88%). Remove that blend and
                    // hold the actual hand state, never a mixture with Idle.
                    float holdTime = Mathf.Min(stateInfo.normalizedTime, _handPoseFreezeNormalizedTime);
                    animator.Play(handStateHash, AnimationLayerIndex, holdTime);
                    animator.speed = 0f;
                    animator.Update(0f);
                    return;
                }

                elapsed += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }

        /// <summary>
        /// 피격 캐릭터에 HitFlash + ImpactVFX 실행 (SendMessage로 타입 의존성 없이 호출)
        /// </summary>
        private void PlayHitEffects(GameResult result)
        {
            // 진 쪽 = 맞은 캐릭터
            Animator loserAnim = result == GameResult.Win ? _opponentAnimator : _playerAnimator;
            Animator winnerAnim = result == GameResult.Win ? _playerAnimator : _opponentAnimator;
            GameObject loser = loserAnim != null ? loserAnim.gameObject : null;
            GameObject winner = winnerAnim != null ? winnerAnim.gameObject : null;

            if (loser != null)
            {
                loser.SendMessage("Play", SendMessageOptions.DontRequireReceiver);       // HitFlash.Play()
                loser.SendMessage("PlayHitVFX", SendMessageOptions.DontRequireReceiver);  // ImpactVFX.PlayHitVFX()
            }

            if (winner != null)
            {
                winner.SendMessage("PlayWinVFX", SendMessageOptions.DontRequireReceiver); // ImpactVFX.PlayWinVFX()
            }
        }

        /// <summary>
        /// 2선승제에서 반피일 때 헤롱헤롱 모션 체크
        /// </summary>
        private void CheckHalfHealthStagger(GameResult result)
        {
            // 2선승제 단계(8강/4강/결승)만 적용
            if (_currentStage != TournamentStage.QuarterFinals &&
                _currentStage != TournamentStage.SemiFinals &&
                _currentStage != TournamentStage.Finals) return;

            int maxPlayerHP = GetMaxHealthForStage(_currentStage, true);
            int maxOpponentHP = GetMaxHealthForStage(_currentStage, false);

            if (result == GameResult.Win)
            {
                // 적이 맞았을 때 - 적 남은 HP 체크
                int opponentHP = maxOpponentHP - _matchData.PlayerWins;
                if (opponentHP == 1)
                {
                    Debug.Log("[2선승] 적 반피! 헤롱헤롱 비틀거리는 모션 실행 (TODO: 애니메이션 추가)");
                    // TODO: _opponentAnimator.SetTrigger("Stagger");
                }
            }
            else if (result == GameResult.Lose)
            {
                // 플레이어가 맞았을 때 - 플레이어 남은 HP 체크
                int playerHP = maxPlayerHP - _matchData.OpponentWins;
                if (playerHP == 1)
                {
                    Debug.Log("[2선승] 플레이어 반피! 헤롱헤롱 비틀거리는 모션 실행 (TODO: 애니메이션 추가)");
                    // TODO: _playerAnimator.SetTrigger("Stagger");
                }
            }
        }

        /// <summary>
        /// HP가 0 이하일 때 쓰러지는 모션 체크
        /// </summary>
        private bool CheckDeathAnimation(GameResult result)
        {
            int maxPlayerHP = GetMaxHealthForStage(_currentStage, true);
            int maxOpponentHP = GetMaxHealthForStage(_currentStage, false);

            if (result == GameResult.Win)
            {
                int opponentHP = maxOpponentHP - _matchData.PlayerWins;
                if (opponentHP <= 0)
                {
                    Debug.Log("[사망] 적 HP 0! 쓰러지는 모션 실행 (TODO: 애니메이션 추가)");
                    // TODO: _opponentAnimator.SetTrigger("Death");
                    return true;
                }
            }
            else if (result == GameResult.Lose)
            {
                int playerHP = maxPlayerHP - _matchData.OpponentWins;
                if (playerHP <= 0)
                {
                    Debug.Log("[사망] 플레이어 HP 0! 쓰러지는 모션 실행 (TODO: 애니메이션 추가)");
                    // TODO: _playerAnimator.SetTrigger("Death");
                    return true;
                }
            }

            return false;
        }

        private bool IsChickenFinalDefeat(GameResult result)
        {
            return _currentStage == TournamentStage.Qualifiers
                   && result == GameResult.Win
                   && _matchData.IsMatchOver()
                   && _matchData.GetWinner() == GameResult.Win;
        }

        // 정면 샷에서 공중으로 뜰 때까지만 보여줄 함수
        private async UniTask PlayChickenDefeatHalfway(CancellationToken cancellationToken)
        {
            if (_opponentAnimator == null) return;

            // 정면 카메라에서 날아가기 전 대기
            await DelayIfNeeded(
                _chickenDefeatFrontWaitDuration,
                cancellationToken);

            PlaySfx(SfxId.ChickenDefeat);

            Transform chicken = _opponentAnimator.transform;
            Vector3 startPosition = chicken.localPosition;
            float backwardOffset = -5f;

            Vector3 peakPosition = new Vector3(
                startPosition.x,
                _chickenDefeatLandingY + _chickenDefeatHeight,
                startPosition.z + (backwardOffset * 0.5f));

            Quaternion startRotation = chicken.localRotation;
            Quaternion fallenRotation =
                startRotation * Quaternion.Euler(0f, 0f, _chickenDefeatZRotation);

            await AnimateChickenTransform(
                chicken,
                startPosition,
                peakPosition,
                startRotation,
                fallenRotation,
                _chickenDefeatRiseDuration,
                true,
                cancellationToken);
        }

        private async UniTask PlayChickenFinalDefeat(CancellationToken cancellationToken)
        {
            if (_opponentAnimator == null)
            {
                return;
            }

            PlaySfx(SfxId.ChickenDefeat);

            Transform chicken = _opponentAnimator.transform;
            Vector3 startPosition = chicken.localPosition;

            float backwardOffset = -5f;

            // 최고점: 높이는 원래대로, X축으로는 목표 지점의 절반만큼 이동
            Vector3 peakPosition = new Vector3(
                startPosition.x,
                _chickenDefeatLandingY + _chickenDefeatHeight,
                startPosition.z + (backwardOffset * 0.5f));

            // 착지점: X축으로 목표 지점만큼 완전히 이동
            Vector3 landingPosition = new Vector3(
                startPosition.x,
                _chickenDefeatLandingY,
                startPosition.z + backwardOffset);

            Quaternion startRotation = chicken.localRotation;
            Quaternion fallenRotation =
                startRotation * Quaternion.Euler(0f, 0f, _chickenDefeatZRotation);

            await AnimateChickenTransform(
                chicken,
                startPosition,
                peakPosition,
                startRotation,
                fallenRotation,
                _chickenDefeatRiseDuration,
                true,
                cancellationToken);

            await AnimateChickenTransform(
                chicken,
                peakPosition,
                landingPosition,
                fallenRotation,
                fallenRotation,
                _chickenDefeatFallDuration,
                false,
                cancellationToken);

            chicken.localPosition = landingPosition;
            chicken.localRotation = fallenRotation;
        }

        private async UniTask RaiseTyrannoWithCamera(
            CancellationToken cancellationToken)
        {
            if (_playerAnimator == null)
            {
                return;
            }

            PlaySfx(SfxId.TyrannoRise);

            Transform tyranno = _playerAnimator.transform;

            Vector3 tyrannoStartPosition = tyranno.position;

            Vector3 tyrannoTargetPosition = tyrannoStartPosition;
            tyrannoTargetPosition.y = _tyrannoWinDanceY;

            Camera mainCamera = Camera.main;

            Vector3 cameraStartPosition = Vector3.zero;
            Vector3 cameraTargetPosition = Vector3.zero;

            Unity.Cinemachine.CinemachineBrain brain = null;

            if (mainCamera != null)
            {
                // 시작 위치 이동
                cameraStartPosition = _tyrannoWinCameraStartPosition;

                // 티라노가 상승하는 높이만큼 카메라도 상승.
                // 도착 위치에서 추가 보정값을 적용한다.
                float riseHeight =
                    tyrannoTargetPosition.y - tyrannoStartPosition.y;

                cameraTargetPosition =
                    cameraStartPosition
                    + Vector3.up * riseHeight
                    + _tyrannoWinCameraEndOffset;

                // 상승 구간에서는 Main Camera를 직접 제어
                brain = mainCamera.GetComponent<
                    Unity.Cinemachine.CinemachineBrain>();

                if (brain != null)
                {
                    brain.enabled = false;
                }

                mainCamera.transform.position = cameraStartPosition;
            }

            float elapsed = 0f;

            while (elapsed < _tyrannoWinRiseDuration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.deltaTime;

                float normalizedTime =
                    Mathf.Clamp01(elapsed / _tyrannoWinRiseDuration);

                float easedTime =
                    Mathf.SmoothStep(0f, 1f, normalizedTime);

                // 티라노 상승
                tyranno.position = Vector3.Lerp(
                    tyrannoStartPosition,
                    tyrannoTargetPosition,
                    easedTime);

                if (mainCamera != null)
                {
                    // 카메라 이동
                    mainCamera.transform.position = Vector3.Lerp(
                        cameraStartPosition,
                        cameraTargetPosition,
                        easedTime);

                    // 티라노를 바라보도록 회전
                    Vector3 lookTarget =
                        tyranno.position
                        + Vector3.up * _tyrannoWinCameraLookOffsetY;

                    Vector3 lookDirection =
                        lookTarget - mainCamera.transform.position;

                    if (lookDirection.sqrMagnitude > 0.0001f)
                    {
                        mainCamera.transform.rotation =
                            Quaternion.LookRotation(
                                lookDirection,
                                Vector3.up);
                    }
                }

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            // 마지막 프레임 위치 보정
            tyranno.position = tyrannoTargetPosition;

            if (mainCamera != null)
            {
                mainCamera.transform.position = cameraTargetPosition;

                Vector3 lookTarget =
                    tyranno.position
                    + Vector3.up * _tyrannoWinCameraLookOffsetY;

                Vector3 lookDirection =
                    lookTarget - mainCamera.transform.position;

                if (lookDirection.sqrMagnitude > 0.0001f)
                {
                    mainCamera.transform.rotation =
                        Quaternion.LookRotation(
                            lookDirection,
                            Vector3.up);
                }
            }
        }


        private async UniTask MoveCameraToChickenFront(
            CancellationToken cancellationToken)
        {
            Camera mainCamera = Camera.main;
            // 아래에서 실제로 쓰는 건 frontCam이다. idleCam만 검사하면 frontCam이 비어 있을 때 터진다.
            if (mainCamera == null || _camController == null || _camController.frontCam == null)
            {
                return;
            }

            // 상승 연출에서 수동 제어 중인 Main Camera를 전장 전체용 IdleCam 위치로 이동한다.
            var brain = mainCamera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            if (brain != null)
            {
                brain.enabled = false;
            }

            Vector3 startPosition = mainCamera.transform.position;
            Quaternion startRotation = mainCamera.transform.rotation;
            Vector3 targetPosition = _camController.frontCam.transform.position;
            Quaternion targetRotation = _camController.frontCam.transform.rotation;

            float elapsed = 0f;
            while (elapsed < _chickenDefeatWideShotDuration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.deltaTime;
                float normalizedTime =
                    Mathf.Clamp01(elapsed / _chickenDefeatWideShotDuration);
                float easedTime = Mathf.SmoothStep(0f, 1f, normalizedTime);

                mainCamera.transform.position = Vector3.LerpUnclamped(
                    startPosition,
                    targetPosition,
                    easedTime);
                mainCamera.transform.rotation = Quaternion.SlerpUnclamped(
                    startRotation,
                    targetRotation,
                    easedTime);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            mainCamera.transform.position = targetPosition;
            mainCamera.transform.rotation = targetRotation;
        }

        private static async UniTask AnimateChickenTransform(
            Transform chicken,
            Vector3 fromPosition,
            Vector3 toPosition,
            Quaternion fromRotation,
            Quaternion toRotation,
            float duration,
            bool easeOut,
            CancellationToken cancellationToken)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / duration);
                float easedTime = easeOut
                    ? 1f - Mathf.Pow(1f - normalizedTime, 2f)
                    : normalizedTime * normalizedTime;

                chicken.localPosition = Vector3.LerpUnclamped(
                    fromPosition,
                    toPosition,
                    easedTime);
                chicken.localRotation = Quaternion.SlerpUnclamped(
                    fromRotation,
                    toRotation,
                    easedTime);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }

        #endregion

        private void UpdateUI()
        {
        }

        #region GenerateOpponentHand

        private HandType GenerateOpponentHand(HandType playerHand)
        {
            if (_opponentAI != null)
            {
                return _opponentAI.GenerateOpponentHand(
                    playerHand,
                    _matchData.TournamentStage,
                    _matchData.HasPlayerWonOnce
                );
            }

            return (HandType)UnityEngine.Random.Range(0, 3);
        }

        #endregion

        #region PlayRoundAnimations

        private void PlayHandAnimation(Animator animator, HandType hand)
        {
            if (!CanUseAnimator(animator)) return;

            switch (hand)
            {
                case HandType.Rock:
                    animator.SetTrigger("Rock");
                    break;
                case HandType.Paper:
                    animator.SetTrigger("Paper");
                    break;
                case HandType.Scissors:
                    animator.SetTrigger("Scissors");
                    break;
            }
        }

        private BattleAnimationSelection PlayBattleAnimations(
            GameResult result,
            string configuredPlayerWinTrigger = null)
        {
            // 승/패/무 사운드는 결과 문구가 아니라 실제 모션이 터지는 이 시점에 맞춘다.
            PlaySfx(result switch
            {
                GameResult.Win => SfxId.RoundWin,
                GameResult.Lose => SfxId.RoundLose,
                _ => SfxId.RoundDraw
            });

            if (CanUseAnimator(_playerAnimator))
            {
                switch (result)
                {
                    case GameResult.Win:
                        string playerWinTrigger = string.IsNullOrWhiteSpace(configuredPlayerWinTrigger)
                            ? GetRandomTrigger(_playerWinTriggers, "Win3")
                            : configuredPlayerWinTrigger;
                        _playerAnimator.SetTrigger(playerWinTrigger);
                        if (_opponentAnimator != null)
                            SetTriggerIfConfigured(_opponentAnimator, _opponentLoseTrigger);
                        return new BattleAnimationSelection(true, true, playerWinTrigger);
                    case GameResult.Lose:
                        SetTriggerIfConfigured(_playerAnimator, _playerLoseTrigger);
                        break;
                    case GameResult.Draw:
                        SetTriggerIfConfigured(_playerAnimator, _playerDrawTrigger);
                        break;
                }
            }

            if (CanUseAnimator(_opponentAnimator))
            {
                switch (result)
                {
                    case GameResult.Win:
                        SetTriggerIfConfigured(_opponentAnimator, _opponentLoseTrigger);
                        break;
                    case GameResult.Lose:
                        string opponentWinTrigger = GetRandomTrigger(_opponentWinTriggers, "Win");
                        _opponentAnimator.SetTrigger(opponentWinTrigger);
                        return new BattleAnimationSelection(true, false, opponentWinTrigger);
                    case GameResult.Draw:
                        SetTriggerIfConfigured(_opponentAnimator, _opponentDrawTrigger);
                        break;
                }
            }

            return new BattleAnimationSelection(false, false, string.Empty);
        }

        private static string GetRandomTrigger(string[] triggers, string fallback)
        {
            if (triggers == null || triggers.Length == 0)
            {
                return fallback;
            }

            string trigger = triggers[UnityEngine.Random.Range(0, triggers.Length)];
            return string.IsNullOrWhiteSpace(trigger) ? fallback : trigger;
        }

        private static void SetTriggerIfConfigured(Animator animator, string triggerName)
        {
            if (CanUseAnimator(animator) && !string.IsNullOrWhiteSpace(triggerName))
            {
                animator.SetTrigger(triggerName);
            }
        }

        private static bool CanUseAnimator(Animator animator)
        {
            return animator != null && animator.isActiveAndEnabled &&
                animator.runtimeAnimatorController != null && animator.isInitialized;
        }

        private int GetCurrentStateHash(Animator animator)
        {
            if (!CanUseAnimator(animator))
            {
                return 0;
            }

            return animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex).fullPathHash;
        }

        private async UniTask WaitForBattleAnimationsToFinish(
            int playerStateHashBeforeBattle,
            int opponentStateHashBeforeBattle,
            CancellationToken cancellationToken)
        {
            await UniTask.WhenAll(
                WaitForAnimatorStateCycle(_playerAnimator, playerStateHashBeforeBattle, cancellationToken),
                WaitForAnimatorStateCycle(_opponentAnimator, opponentStateHashBeforeBattle, cancellationToken)
            );
        }

        private async UniTask WaitForAnimatorStateCycle(
        Animator animator,
        int previousStateHash,
        CancellationToken cancellationToken)
            {
                if (!CanUseAnimator(animator))
                {
                    return;
                }

                float elapsed = 0f;
                int enteredStateHash = 0;

                // 1. 새로운 애니메이션 State 진입 대기
                while (elapsed < animationEnterTimeout)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!CanUseAnimator(animator)) return;

                    if (!animator.IsInTransition(AnimationLayerIndex))
                    {
                        AnimatorStateInfo stateInfo =
                            animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);

                        if (stateInfo.fullPathHash != previousStateHash)
                        {
                            enteredStateHash = stateInfo.fullPathHash;
                            break;
                        }
                    }

                    elapsed += Time.deltaTime;

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }

                // 새로운 State에 진입하지 못했다면 종료
                if (enteredStateHash == 0)
                {
                    return;
                }

                // 2. 실제 애니메이션 재생 종료 대기
                elapsed = 0f;

                while (elapsed < animationMaxWaitTime)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!CanUseAnimator(animator)) return;

                    bool isInTransition =
                        animator.IsInTransition(AnimationLayerIndex);

                    AnimatorStateInfo stateInfo =
                        animator.GetCurrentAnimatorStateInfo(AnimationLayerIndex);

                    // 다른 State로 전환됐다면 종료
                    if (stateInfo.fullPathHash != enteredStateHash)
                    {
                        return;
                    }

                    // 애니메이션 재생 완료
                    if (!isInTransition && stateInfo.normalizedTime >= 1f)
                    {
                        break;
                    }

                    elapsed += Time.deltaTime;

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }

                // 3. 애니메이션 종료 후 추가 감상 시간
                if (elapsed < animationMaxWaitTime &&
                    winAnimationExtraTime > 0f)
                {
                    await UniTask.Delay(
                        TimeSpan.FromSeconds(winAnimationExtraTime),
                        cancellationToken: cancellationToken);
                }
            }

        #endregion

        #region RPSSelectUI

        private readonly Color _defaultColor = Color.white;
        private readonly Color _selectedColor = Color.red;

        private void ShowRPSSelectUI()
        {
            if (_rpsSelectCanvas != null)
                _rpsSelectCanvas.SetActive(true);

            if (_tutorial == null && _rpsPaperImage != null)
                _rpsPaperImage.gameObject.SetActive(true);

            ResetRPSColors();
        }

        private void HideRPSSelectUI()
        {
            if (_rpsSelectCanvas != null)
                _rpsSelectCanvas.SetActive(false);
        }

        private void SetHealthUIVisible(bool isVisible)
        {
            if (_gameHealthCanvas != null)
                _gameHealthCanvas.gameObject.SetActive(isVisible);
        }

        private void SetBattleUIVisible(bool isVisible)
        {
            SetHealthUIVisible(isVisible);

            if (_rpsSelectCanvas != null)
                _rpsSelectCanvas.SetActive(isVisible);
        }

        /// <summary>
        /// 승리/패배 연출 동안 화면의 전투 UI를 전부 감춘다.
        /// SetBattleUIVisible 은 체력바와 QWE 아이콘만 다뤄서
        /// 말풍선·카운트다운·봉인 경고·손 클로즈업이 연출 위에 남아 있었다.
        /// </summary>
        private void HideBattleUIForCinematic()
        {
            SetBattleUIVisible(false);

            if (_balloon != null) _balloon.SetActive(false);
            if (_roundStartUIScissors != null) _roundStartUIScissors.SetActive(false);
            if (_roundStartUIRock != null) _roundStartUIRock.SetActive(false);
            if (_roundStartUIPaper != null) _roundStartUIPaper.SetActive(false);
            if (_battleStartImage != null) _battleStartImage.gameObject.SetActive(false);
            if (_roundNumberImage != null) _roundNumberImage.gameObject.SetActive(false);
            if (_sealedWarningText != null) _sealedWarningText.gameObject.SetActive(false);
            if (_cameraCanvas != null) _cameraCanvas.SetActive(false);

            if (_uiManager != null) _uiManager.HideResultUI();
        }

        private void HighlightRPSSelection(HandType handType)
        {
            ResetRPSColors();

            var targetImage = handType switch
            {
                HandType.Rock => _rpsRockImage,
                HandType.Paper => _rpsPaperImage,
                HandType.Scissors => _rpsScissorsImage,
                _ => null
            };

            if (targetImage != null)
            {
                // 선택 중에는 색만 바꾸고 스케일은 원래대로 유지 (팝은 확정 시에만)
                targetImage.color = _selectedColor;
            }
        }

        /// <summary>
        /// 선택이 최종 확정됐을 때만 해당 아이콘을 원래 스케일의 1.2배로 팝 했다가 원래대로 복귀
        /// </summary>
        private void PlayRPSSelectionPop(HandType handType)
        {
            var targetImage = handType switch
            {
                HandType.Rock => _rpsRockImage,
                HandType.Paper => _rpsPaperImage,
                HandType.Scissors => _rpsScissorsImage,
                _ => null
            };

            if (targetImage == null) return;

            var rt = targetImage.rectTransform;
            var originalScale = GetRPSOriginalScale(handType);
            rt.DOKill();
            rt.localScale = originalScale;
            rt.DOScale(originalScale * 1.2f, 0.12f).SetLoops(2, LoopType.Yoyo);
        }


        private void ResetRPSColors()
        {
            // 색만 기본으로, 스케일은 씬에 배치된 원래 값으로 복원 (고정값 사용 안 함)
            ResetRPSImage(_rpsRockImage, _rpsRockOriginalScale);
            ResetRPSImage(_rpsPaperImage, _rpsPaperOriginalScale);
            ResetRPSImage(_rpsScissorsImage, _rpsScissorsOriginalScale);
        }

        private void ResetRPSImage(Image image, Vector3 originalScale)
        {
            if (image == null) return;
            image.color = _defaultColor;
            image.rectTransform.DOKill();
            image.rectTransform.localScale = originalScale;
        }

        /// <summary>
        /// 승패 결과에 따라 QWE 아이콘에 시각 피드백
        /// 이긴 손: 확대 + 초록, 진 손: 회색 축소
        /// </summary>
        private void HighlightRPSResult(GameResult result)
        {
            if (!_selectedHand.HasValue) return;

            Color winGlow = new Color(0.3f, 1f, 0.3f, 1f);
            Color loseGray = new Color(0.4f, 0.4f, 0.4f, 1f);

            var selectedImage = _selectedHand.Value switch
            {
                HandType.Rock => _rpsRockImage,
                HandType.Paper => _rpsPaperImage,
                HandType.Scissors => _rpsScissorsImage,
                _ => null
            };

            if (selectedImage == null) return;

            // 원래 스케일 기준으로 승/패 강조 (이긴 손 확대, 진 손 축소)
            var originalScale = GetRPSOriginalScale(_selectedHand.Value);
            var rt = selectedImage.rectTransform;
            rt.DOKill();

            if (result == GameResult.Win)
            {
                selectedImage.color = winGlow;
                rt.localScale = originalScale * 1.3f;
            }
            else if (result == GameResult.Lose)
            {
                selectedImage.color = loseGray;
                rt.localScale = originalScale * 0.8f;
            }
        }

        #endregion

        #region ResetAnimations

        private void ResetAllTriggers(Animator animator)
        {
            if (!CanUseAnimator(animator)) return;
            // The chicken has no Lose/Draw/Win2-4 parameters. Reset the actual
            // controller's triggers instead of sending every character's names to it.
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    animator.ResetTrigger(parameter.nameHash);
            }
        }

        private void ResetAnimations()
        {
            if (_playerAnimator != null)
            {
                ResetAllTriggers(_playerAnimator);
                if (_hasTyrannoOriginalPosition)
                {
                    _playerAnimator.transform.position = _tyrannoOriginalPosition;
                }

                if (CanUseAnimator(_playerAnimator))
                    _playerAnimator.CrossFadeInFixedTime("Idle", _idleBlendDuration, 0);
            }

            if (_opponentAnimator != null)
            {
                ResetAllTriggers(_opponentAnimator);
                if (CanUseAnimator(_opponentAnimator))
                    _opponentAnimator.CrossFadeInFixedTime("Idle", _idleBlendDuration, 0);
            }
        }

        #endregion

        #region UpdateHealthBars

        private void UpdateHealthBars()
        {
            if (_uiManager == null)
            {
                Debug.LogWarning("[UpdateHealthBars] _uiManager is null!");
                return;
            }

            var playerHealth = GetMaxHealthForStage(_currentStage, true) - _matchData.OpponentWins;
            var opponentHealth = GetMaxHealthForStage(_currentStage, false) - _matchData.PlayerWins;

            Debug.Log($"[UpdateHealthBars] stage={_currentStage}, playerHP={playerHealth}, opponentHP={opponentHealth}");
            _uiManager.UpdateHealthBars(playerHealth, opponentHealth);

            // 승리 점수 pip 갱신 (이긴 만큼 채워진 이미지 ON)
            _uiManager.UpdateVictoryScore(_matchData.PlayerWins, _matchData.OpponentWins);
        }

        #endregion

        #region HandleMatchEnd

        private async UniTask HandleMatchEnd(CancellationToken cancellationToken)
        {
            GameResult? winner = _matchData.GetWinner();
            
            if (winner.HasValue)
            {
                BattleHistoryManager.Instance?.CompleteMatch(winner.Value);
                PlaySfx(winner.Value == GameResult.Win ? SfxId.MatchVictory : SfxId.MatchDefeat);
            }

            await UniTask.Delay(2000, cancellationToken: cancellationToken);

            await ShowMatchResult(cancellationToken);

            if (SceneController.Instance != null)
            {
                SceneController.Instance.HandleTournamentResult(
                    winner == GameResult.Win, _currentStage);
            }
        }

        private async UniTask ShowMatchResult(CancellationToken cancellationToken)
        {
            _canInput = false;
            HideBattleUIForCinematic();
            SetHandCamerasEnabled(false);

            if (_matchResultView == null)
                _matchResultView = gameObject.AddComponent<MatchResultView>();

            // A recorded opponent hand is never locked, even when the player's
            // matching selection button is still locked during the tutorial.
            var handSprites = GetMatchResultHandSprites();
            await _matchResultView.ShowAsync(_matchRecord, _matchResultBackground, _matchResultFont,
                handSprites, handSprites, cancellationToken);
        }

        private Sprite[] GetMatchResultHandSprites()
        {
            return new[]
            {
                GetMatchResultHandSprite(HandType.Rock, _rpsRockImage),
                GetMatchResultHandSprite(HandType.Paper, _rpsPaperImage),
                GetMatchResultHandSprite(HandType.Scissors, _rpsScissorsImage)
            };
        }

        private Sprite GetMatchResultHandSprite(HandType hand, Image selectionImage)
        {
            Sprite icon = _uiManager != null ? _uiManager.GetPlayerHandSprite(hand) : null;
            return icon != null ? icon : selectionImage != null ? selectionImage.sprite : null;
        }

        #endregion
    }
}
