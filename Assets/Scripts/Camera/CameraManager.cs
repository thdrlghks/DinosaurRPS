using Cysharp.Threading.Tasks;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;


public class CameraManager : MonoBehaviour
{
    [System.Serializable]
    public class AnimationCameraBinding
    {
        public string triggerName;
        public CinemachineCamera camera;
        public bool moveAlongSpline = true;
        [Min(0.05f)] public float moveDuration = 1.2f;
    }

    bool isStartBattle = true;

    [Header("Win Spline Slowdown")]
    [SerializeField, Range(0f, 1f)]
    private float _winSplineSlowdownStart = 0.5f;

    [SerializeField, Range(0f, 1f)]
    private float _winSplineSlowdownEnd = 0.65f;

    [SerializeField, Range(0.01f, 1f)]
    private float _winSplineSlowSpeed = 0.2f;

    [SerializeField] private bool _playIntroOnStart = true;
    private Coroutine _introSequence;
    private bool _introZoomOutAllowed;
    public CinemachineCamera introPlayerCam;
    public CinemachineCamera introEnemyCam;
    public CinemachineCamera introZoomOutCam;
    public CinemachineCamera enemyWinCam;
    public CinemachineCamera playerWinCam;
    public AnimationCameraBinding[] playerWinAnimationCameras;
    public AnimationCameraBinding[] enemyWinAnimationCameras;
    public CinemachineCamera idleCam;
    public CinemachineCamera frontCam;
    public CinemachineCamera sideCam;
    [Range(1.2f, 1.8f)] public float resultCameraHoldDuration = 1.5f;
    [Min(0.05f)] public float defaultWinCameraMoveDuration = 1.2f;

    [Header("�ð� ����")]
    public float waitBeforeStart = 3.1f;   // ���� ��� �ð�
    public float introDuration = 2.0f;    // �� ��Ʈ�� �̵� �ð�
    public float zoomOutDuration = 2.5f;  // �ܾƿ� ���� �ð�

    public float holdBeforeZoomOut = 0f;

    [Tooltip("줌아웃하면서 간판에서 경기장 쪽으로 옮길 시선 오프셋")]
    [SerializeField] private Vector3 _introZoomOutLookOffset = new Vector3(-6.5f, -3.5f, 0f);
    private CinemachineRotationComposer _introZoomOutComposer;
    private Vector3 _introZoomOutOriginalTargetOffset;

    public CameraShake cameraShake;

    [Header("카메라 전환 페이드")]
    [Tooltip("화면 페이드용 검은 Image (CanvasGroup 필요 없음, 풀스크린 Image)")]
    public Image fadeOverlay;
    [Range(0.05f, 0.5f)] public float fadeDuration = 0.15f;

    [Header("결과 카메라 이동 위치")]
    public Vector3 resultCamPosition = new Vector3(-5.76f, 2.57f, -0.18f);
    public Vector3 resultCamRotation = new Vector3(15.708f, 90.049f, -0.013f);
    [Range(0.3f, 2f)] public float resultCamMoveDuration = 0.8f;

    [Header("줌아웃 풀-푸시 (보 이후 카메라 연출)")]
    [Tooltip("줌아웃 시작 시 FOV를 얼마나 넓힐지 (넓힘 = 뒤로 빠지는 느낌)")]
    [Range(0f, 10f)] public float zoomOutPullFOV = 4f;

    private Camera _mainCamera;

    private float waitTime = 0.8f;
    public bool IntroPaperShotReady { get; private set; }
    public bool IntroSequenceComplete { get; private set; }

    void Start()
    {
        _mainCamera = Camera.main;
        isStartBattle = true;
        if (_playIntroOnStart)
            BeginIntroSequence();
        else
            SwitchCamera(idleCam);
    }

    public void BeginIntroSequence(bool skipInitialWait = false, bool waitForChant = false)
    {
        if (_introSequence != null) StopCoroutine(_introSequence);
        if (skipInitialWait) isStartBattle = false;
        _introZoomOutAllowed = !waitForChant;
        IntroPaperShotReady = false;
        IntroSequenceComplete = false;
        _introSequence = StartCoroutine(PlayFullIntroSequence());
    }

    public void AllowIntroZoomOut() => _introZoomOutAllowed = true;

    IEnumerator PlayFullIntroSequence()
    {
        IntroSequenceComplete = false;
        // 1. start
        if (isStartBattle)
        {
            yield return new WaitForSeconds(waitBeforeStart);
            isStartBattle=false;
        }

        // 2. player
        cameraShake.StartDinoSteps(introPlayerCam);
        yield return StartCoroutine(MoveAlongSpline (introPlayerCam, introDuration));
        yield return new WaitForSeconds(waitTime);

        // 3. enemy
        cameraShake.StartDinoSteps(introEnemyCam);
        yield return StartCoroutine(MoveAlongSpline(introEnemyCam, introDuration));
        yield return new WaitForSeconds(waitTime);

        // "보"는 천하제일동물대회 앞 구도에서 보여 주고, 줌아웃은 구호가 끝난 뒤 시작한다.
        if (introZoomOutCam != null)
        {
            var splineDolly = introZoomOutCam.GetComponent<CinemachineSplineDolly>();
            if (splineDolly != null) splineDolly.CameraPosition = 0f;
            UpdateIntroZoomOutFraming(0f);
            SwitchCamera(introZoomOutCam);

            // Cinemachine이 새 구도를 반영하고 블렌드를 마친 뒤 표시를 허용한다.
            yield return null;
            var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (brain != null) yield return new WaitUntil(() => !brain.IsBlending);
        }
        IntroPaperShotReady = true;

        yield return new WaitUntil(() => _introZoomOutAllowed);
        if (holdBeforeZoomOut > 0f) yield return new WaitForSeconds(holdBeforeZoomOut);
        yield return StartCoroutine(MoveAlongSpline(introZoomOutCam, zoomOutDuration));
        IntroSequenceComplete = true;
        
    }

    IEnumerator MoveAlongSpline(CinemachineCamera cam, float duration)
    {
        if (cam == null) yield break;
        SwitchCamera(cam);
        var splineDolly = cam.GetComponent<CinemachineSplineDolly>();
        var settings = cam.GetComponent<CameraMoveSettings>(); // Ŀ��

        if (splineDolly != null)
        {
            splineDolly.CameraPosition = 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;

                float t = elapsed / duration;

                float curveValue = t;

                if (settings != null)
                    curveValue = settings.moveCurve.Evaluate(t);
                //Debug.Log($"CurveValue: {curveValue}");
                splineDolly.CameraPosition = curveValue;
                if (cam == introZoomOutCam) UpdateIntroZoomOutFraming(curveValue);

                yield return null;
            }
            splineDolly.CameraPosition = 1f;
            if (cam == introZoomOutCam) UpdateIntroZoomOutFraming(1f);
        }
    }

    private void UpdateIntroZoomOutFraming(float progress)
    {
        if (introZoomOutCam == null) return;
        if (_introZoomOutComposer == null)
        {
            _introZoomOutComposer = introZoomOutCam.GetComponent<CinemachineRotationComposer>();
            if (_introZoomOutComposer == null) return;
            _introZoomOutOriginalTargetOffset = _introZoomOutComposer.TargetOffset;
        }

        // "보"에서는 간판을 유지하고, 뒤로 빠질수록 닭과 티라노가 보이게 내려다본다.
        _introZoomOutComposer.TargetOffset = _introZoomOutOriginalTargetOffset
            + _introZoomOutLookOffset * Mathf.SmoothStep(0f, 1f, progress);
    }

    private async UniTask MoveAlongSplineAsync(
    CinemachineCamera cam,
    float duration,
    CancellationToken cancellationToken)
    {
        if (cam == null)
        {
            return;
        }

        var splineDolly =
            cam.GetComponent<CinemachineSplineDolly>();

        var settings =
            cam.GetComponent<CameraMoveSettings>();

        if (splineDolly == null)
        {
            return;
        }

        splineDolly.CameraPosition = 0f;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            cancellationToken.ThrowIfCancellationRequested();

            elapsed += Time.deltaTime;

            float t =
                Mathf.Clamp01(elapsed / duration);

            float curveValue = t;

            if (settings != null)
            {
                curveValue =
                    settings.moveCurve.Evaluate(t);
            }

            splineDolly.CameraPosition = curveValue;

            await UniTask.Yield(
                PlayerLoopTiming.Update,
                cancellationToken);
        }

        splineDolly.CameraPosition = 1f;
    }

    public async UniTask PlayWinSplineCamera(
        string triggerName,
        float animationDuration,
        CancellationToken cancellationToken)
    {
        // Trigger에 맞는 카메라 Binding 찾기
        AnimationCameraBinding binding =
            FindBindingForTrigger(
                playerWinAnimationCameras,
                triggerName);

        // 못 찾으면 기본 승리 카메라
        if (binding == null || binding.camera == null)
        {
            SwitchCamera(playerWinCam);
            return;
        }

        // 해당 승리 카메라 활성화
        SwitchCamera(binding.camera);

        // A fixed victory shot intentionally has no spline dolly.
        if (!binding.moveAlongSpline) return;

        // 해당 카메라의 Spline Dolly 가져오기
        CinemachineSplineDolly splineDolly =
            binding.camera.GetComponent<CinemachineSplineDolly>();

        if (splineDolly == null)
        {
            Debug.LogWarning(
                $"[PlayWinSplineCamera] " +
                $"{binding.camera.name}에 CinemachineSplineDolly가 없습니다.");

            return;
        }

        // Spline 시작점으로 초기화
        splineDolly.CameraPosition = 0f;

        if (binding.moveAlongSpline)
        {
            float elapsed = 0f;

            while (elapsed < animationDuration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                float t = Mathf.Clamp01(elapsed / animationDuration);

                float speedMultiplier = 1f;

                if (triggerName == "Win")
                {
                    if (t >= _winSplineSlowdownStart &&
                        t <= _winSplineSlowdownEnd)
                    {
                        speedMultiplier = _winSplineSlowSpeed;
                    }
                }

                splineDolly.CameraPosition = t;

                elapsed += Time.deltaTime * speedMultiplier;

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken
                );
            }

            splineDolly.CameraPosition = 1f;
        }
    }

    private static AnimationCameraBinding FindBindingForTrigger(
    AnimationCameraBinding[] bindings,
    string triggerName)
    {
        if (bindings != null)
        {
            for (int i = 0; i < bindings.Length; i++)
            {
                AnimationCameraBinding binding = bindings[i];

                if (binding != null &&
                    binding.camera != null &&
                    binding.triggerName == triggerName)
                {
                    return binding;
                }
            }
        }

        return null;
    }

    public void SwitchCamera(CinemachineCamera targetCam)
    {
        if (targetCam == null)
        {
            return;
        }

        SetCameraPriority(introPlayerCam, 10);
        SetCameraPriority(introEnemyCam, 10);
        SetCameraPriority(introZoomOutCam, 10);
        SetCameraPriority(enemyWinCam, 10);
        SetCameraPriority(playerWinCam, 10);
        SetCameraPriority(idleCam, 10);
        SetCameraPriority(frontCam, 10);
        SetCameraPriority(sideCam, 10);
        SetBindingPriorities(playerWinAnimationCameras, 10);
        SetBindingPriorities(enemyWinAnimationCameras, 10);

        SetCameraPriority(targetCam, 20);
    }

    public void SwitchWinCamera(bool playerWon, string triggerName)
    {
        var bindings = playerWon ? playerWinAnimationCameras : enemyWinAnimationCameras;
        var fallbackCam = playerWon ? playerWinCam : enemyWinCam;
        var selectedCam = FindCameraForTrigger(bindings, triggerName, fallbackCam);
        Debug.Log($"[SwitchWinCamera] playerWon={playerWon}, trigger='{triggerName}', " +
                  $"selected={(selectedCam != null ? selectedCam.name : "null")}, " +
                  $"isFallback={selectedCam == fallbackCam}");
        SwitchCamera(selectedCam);
    }

    private static CinemachineCamera FindCameraForTrigger(
        AnimationCameraBinding[] bindings,
        string triggerName,
        CinemachineCamera fallbackCam)
    {
        if (bindings != null)
        {
            for (int i = 0; i < bindings.Length; i++)
            {
                var binding = bindings[i];
                if (binding != null &&
                    binding.camera != null &&
                    binding.triggerName == triggerName)
                {
                    return binding.camera;
                }
            }
        }

        return fallbackCam;
    }

    private static void SetBindingPriorities(AnimationCameraBinding[] bindings, int priority)
    {
        if (bindings == null)
        {
            return;
        }

        for (int i = 0; i < bindings.Length; i++)
        {
            if (bindings[i] != null)
            {
                SetCameraPriority(bindings[i].camera, priority);
            }
        }
    }

    private static void SetCameraPriority(CinemachineCamera camera, int priority)
    {
        if (camera != null)
        {
            camera.Priority = priority;
        }
    }
    public async Task PlayWinCamera()
    {
        SwitchCamera(playerWinCam);
        await Task.Delay((int)(resultCameraHoldDuration * 1000f));
        SwitchCamera(idleCam);
    }

    public async Task PlayLoseCamera()
    {
        SwitchCamera(enemyWinCam);
        await Task.Delay((int)(resultCameraHoldDuration * 1000f));
        SwitchCamera(idleCam);
    }
    public async Task PlayIdleCamera()
    {
        SwitchCamera(idleCam);
        await Task.Delay((int)(resultCameraHoldDuration * 1000f));
    }

    private bool _isMovingToResult = false;

    public async Task MoveToResultPosition()
    {
        if (_isMovingToResult) return;
        _isMovingToResult = true;

        try
        {
            if (_mainCamera == null) _mainCamera = Camera.main;

            var brain = _mainCamera.GetComponent<CinemachineBrain>();
            if (brain != null) brain.enabled = false;

            Vector3 startPos = _mainCamera.transform.position;
            Quaternion startRot = _mainCamera.transform.rotation;
            Quaternion targetRot = Quaternion.Euler(resultCamRotation);

            float elapsed = 0f;
            while (elapsed < resultCamMoveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / resultCamMoveDuration);

                _mainCamera.transform.position = Vector3.Lerp(startPos, resultCamPosition, t);
                _mainCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);

                await Task.Yield();
            }

            _mainCamera.transform.position = resultCamPosition;
            _mainCamera.transform.rotation = targetRot;
        }
        finally
        {
            _isMovingToResult = false;
        }
    }
    
    public void RestoreCinemachine()
    {
        if (_mainCamera == null) _mainCamera = Camera.main;
        var brain = _mainCamera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        if (brain != null) brain.enabled = true;
    }
    public async Task RestartSequence()
    {
        await Task.Delay(100);

        StopAllCoroutines();
        BeginIntroSequence(skipInitialWait: true);
    }

}

