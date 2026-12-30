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
        [Range(-65f, 65f)] public float orbitDegrees;
        [System.NonSerialized] public Vector3 startingPosition;
        [System.NonSerialized] public Quaternion startingRotation;
        [System.NonSerialized] public bool hasStartPose;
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

    // The animation supplies the clock. No detached camera task can outlive a round.
    public readonly struct VictoryShot
    {
        private readonly CinemachineSplineDolly _dolly;
        private readonly AnimationCameraBinding _binding;
        private readonly Vector3 _focus;
        private readonly Camera _live;
        private readonly Vector3 _liveOffset;
        private readonly float _turn, _distance, _height;
        private readonly float _start, _end, _speed;

        internal VictoryShot(AnimationCameraBinding binding, CinemachineSplineDolly dolly,
            Vector3 focus, float start, float end, float speed)
        {
            this = default;
            _binding = binding;
            _dolly = dolly;
            _focus = focus;
            _start = start;
            _end = end;
            _speed = speed;
        }

        // The lava stage uses a regular Camera. Start exactly where the rise ended,
        // use the same animation clock as the dollies and never move its parent.
        public static VictoryShot FromLiveCamera(Camera camera, string trigger, Vector3 focus)
        {
            if (camera == null) return default;
            return trigger switch
            {
                "Win" => new VictoryShot(camera, focus, 48f, 7.3f, 0.65f),
                "Win2" => new VictoryShot(camera, focus, -42f, 7.6f, 1.05f),
                "Win3" => new VictoryShot(camera, focus, -58f, 7.5f, 3.2f),
                _ => default
            };
        }

        private VictoryShot(Camera camera, Vector3 focus, float turn, float distance, float height)
        {
            this = default;
            _live = camera;
            _focus = focus;
            _liveOffset = camera.transform.position - focus;
            _turn = turn;
            _distance = distance;
            _height = height;
        }

        public void Sample(float progress)
        {
            if (_live != null)
            {
                float t = Mathf.SmoothStep(0f, 1f, progress);
                Vector3 flat = Vector3.ProjectOnPlane(_liveOffset, Vector3.up);
                if (flat.sqrMagnitude < 0.0001f) return;
                Vector3 offset = Quaternion.AngleAxis(_turn * t, Vector3.up) *
                    flat.normalized * Mathf.Lerp(flat.magnitude, _distance, t)
                    + Vector3.up * Mathf.Lerp(_liveOffset.y, _height, t);
                _live.transform.SetPositionAndRotation(_focus + offset, Quaternion.LookRotation(-offset));
                return;
            }
            if (_binding == null || _binding.camera == null) return;
            if (_dolly != null)
            {
                _dolly.CameraPosition = MapWinProgress(progress, _start, _end, _speed);
            }
            else if (!_binding.moveAlongSpline && _binding.orbitDegrees != 0f)
            {
                var turn = Quaternion.AngleAxis(
                    _binding.orbitDegrees * Mathf.SmoothStep(0f, 1f, progress), Vector3.up);
                _binding.camera.transform.SetPositionAndRotation(
                    _focus + turn * (_binding.startingPosition - _focus),
                    turn * _binding.startingRotation);
            }
        }
    }

    // Stretch the slow segment, then normalize the whole path to the available time.
    internal static float MapWinProgress(float progress, float start, float end, float speed)
    {
        progress = Mathf.Clamp01(progress);
        start = Mathf.Clamp01(start);
        end = Mathf.Clamp01(end);
        speed = Mathf.Clamp(speed, 0.01f, 1f);
        if (end <= start || speed >= 1f || progress == 0f || progress == 1f) return progress;
        float span = (end - start) / speed;
        float time = progress * (1f + span - (end - start));
        if (time <= start) return time;
        if (time < start + span) return start + (time - start) * speed;
        return Mathf.Clamp01(end + (time - start - span));
    }

    public VictoryShot BeginWinShot(string triggerName, Vector3 focus)
    {
        var binding = FindBindingForTrigger(playerWinAnimationCameras, triggerName);
        if (binding == null)
        {
            SwitchCamera(playerWinCam != null ? playerWinCam : idleCam);
            RestoreCinemachine();
            return default;
        }

        var dolly = binding.moveAlongSpline
            ? binding.camera.GetComponent<CinemachineSplineDolly>() : null;
        if (binding.moveAlongSpline && dolly == null)
            Debug.LogWarning($"Missing spline dolly on {binding.camera.name}. Using a fixed shot.", this);
        if (!binding.hasStartPose)
        {
            binding.startingPosition = binding.camera.transform.position;
            binding.startingRotation = binding.camera.transform.rotation;
            binding.hasStartPose = true;
        }

        var shot = new VictoryShot(binding, dolly, focus, _winSplineSlowdownStart,
            _winSplineSlowdownEnd, triggerName == "Win" ? _winSplineSlowSpeed : 1f);
        shot.Sample(0f);
        SwitchCamera(binding.camera);
        RestoreCinemachine();
        return shot;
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

    public async UniTask MoveToResultPosition(CancellationToken cancellationToken = default)
    {
        if (_isMovingToResult) return;
        _isMovingToResult = true;

        try
        {
            if (_mainCamera == null) _mainCamera = Camera.main;

            if (_mainCamera == null) return;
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

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                if (_mainCamera == null) return;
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
        if (_mainCamera == null) return;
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

