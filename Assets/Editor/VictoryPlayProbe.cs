#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Core.Enums;
using Core.Data;
using Cysharp.Threading.Tasks;
using Managers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Manual Play Mode fixture. Never saves a scene, asset, match, or preference.
public static class VictoryPlayProbe
{
    const string Key = "Dino.VictoryPlayProbe.Manual";
    static string Output => Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".utmp", "VictoryPlayResults");
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] Scenes = { "Tutorial", "QuarterFinals", "06Lava", "FinalRound" };
    static readonly string[] Wins = { "Win", "Win2", "Win3" };
    static readonly Type ManagerType = typeof(TournamentGameManager);
    static string folder;
    static int errors, warnings;
    static bool running;
    static float oldScale, oldDelta;
    static bool oldBackground;
    static double deadline;
    static CancellationTokenSource lifetime;
    static TournamentGameManager loaded;
    static UnityEngine.Random.State randomBefore;
    static string LogFile => Path.Combine(folder, "results.txt");
    static void Log(string msg) => File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss.fff ") + msg + "\n");
    static void Require(bool v, string reason) { if (!v) throw new InvalidOperationException(reason); }

    [MenuItem("Tools/Dinosaur RPS/Run 12 Victory Checks")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || SessionState.GetBool(Key,false)) return;
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) { Debug.LogWarning("Exit Prefab Mode first."); return; }
        var setup = EditorSceneManager.GetSceneManagerSetup();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) { Debug.LogWarning("Save dirty scenes before victory checks."); return; }
        if (setup.Length == 0 || setup.Any(s => string.IsNullOrEmpty(s.path)))
        { Debug.LogWarning("Open a saved scene before running victory checks."); return; }
        if (EditorSceneManager.playModeStartScene != null)
        { Debug.LogWarning("A Play Mode start scene is set. Clear it before this isolated fixture."); return; }
        Directory.CreateDirectory(Output);
        folder = Path.Combine(Output, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(Output,"latest.txt"), folder);
        Log("MANUAL 4 scenes x 3 single-candidate draws, five in-motion samples and bone bounds. Actual ProcessRound with in-memory score only, no match history writes.");
        SessionState.SetString(Key+"Folder", folder);
        SessionState.SetString(Key+"Scenes", string.Join("\n",setup.Select(s =>
            (s.isActive?"1":"0")+(s.isLoaded?"1":"0")+s.path)));
        SessionState.SetBool(Key,true);
        Install();
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        catch { RestoreScenes(); throw; }
    }

    [InitializeOnLoadMethod]
    static void Install()
    {
        if (!SessionState.GetBool(Key,false)) return;
        folder = SessionState.GetString(Key+"Folder","");
        EditorApplication.playModeStateChanged -= Mode;
        EditorApplication.playModeStateChanged += Mode;
    }
    static void Mode(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key,false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode && !running) Execute().Forget();
        if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
        if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += RestoreScenes;
    }
    static void RestoreScenes()
    {
        if (!SessionState.GetBool(Key,false) || EditorApplication.isPlaying) return;
        var scenes = SessionState.GetString(Key+"Scenes","").Split('\n').Select(s =>
            new SceneSetup { path=s.Substring(2),isActive=s[0]=='1',isLoaded=s[1]=='1' }).ToArray();
        try
        {
            for (int i=0;i<SceneManager.sceneCount;i++)
                Require(!SceneManager.GetSceneAt(i).isDirty,"Scene changed by user. Automatic restore stopped.");
            EditorSceneManager.RestoreSceneManagerSetup(scenes);
            Log("RESTORED "+string.Join(", ",scenes.Select(s=>s.path)));
        }
        finally
        {
            SessionState.EraseBool(Key);
            SessionState.EraseString(Key+"Scenes");
            SessionState.EraseString(Key+"Folder");
            EditorApplication.playModeStateChanged -= Mode;
        }
    }
    static void Watchdog()
    {
        if (!running || EditorApplication.timeSinceStartup < deadline) return;
        Log("FAIL watchdog expired. Keep the Game tab visible during capture.");
        Cleanup();
        EditorApplication.ExitPlaymode();
    }
    static void Cleanup()
    {
        if (!running) return;
        running=false;
        EditorApplication.update -= Watchdog;
        SceneManager.sceneLoaded -= Isolate;
        Application.logMessageReceived -= Observe;
        lifetime.Cancel();
        Time.timeScale=oldScale;
        Time.maximumDeltaTime=oldDelta;
        Application.runInBackground=oldBackground;
        UnityEngine.Random.state=randomBefore;
    }
    static void Observe(string msg,string stack,LogType type)
    {
        if(type==LogType.Log) return;
        if(type==LogType.Warning) warnings++; else errors++;
        File.AppendAllText(Path.Combine(folder,"unity.log"),$"{Time.frameCount} [{type}] {msg}\n{stack}\n");
    }
    static void Isolate(Scene scene,LoadSceneMode mode)
    {
        foreach(var root in scene.GetRootGameObjects())
            foreach(var m in root.GetComponentsInChildren<TournamentGameManager>(true))
            {
                // sceneLoaded runs after Awake but before Start. Do not launch TournamentIntro.
                m.enabled=false;
                loaded=m;
                var guide=m.GetComponent<TutorialDirector>();
                if (guide!=null) guide.enabled=false;
            }
    }
    static T Get<T>(TournamentGameManager m,string key) => (T)ManagerType.GetField(key,Flags).GetValue(m);
    static object Call(TournamentGameManager m,string key,params object[] args) =>
        ManagerType.GetMethod(key,Flags).Invoke(m,args);
    static async UniTask Execute()
    {
        oldScale=Time.timeScale; oldDelta=Time.maximumDeltaTime; oldBackground=Application.runInBackground;
        randomBefore=UnityEngine.Random.state;
        bool had=PlayerPrefs.HasKey("BattleHistory");
        string history=PlayerPrefs.GetString("BattleHistory","");
        errors=warnings=0;
        lifetime=new CancellationTokenSource();
        var token=lifetime.Token;
        running=true;
        int passed=0;
        try
        {
            deadline=EditorApplication.timeSinceStartup+90;
            EditorApplication.update+=Watchdog;
            Application.logMessageReceived+=Observe;
            SceneManager.sceneLoaded+=Isolate;
            Application.runInBackground=true;
            Time.timeScale=3f;
            Time.maximumDeltaTime=.08f;
            Log("PLAY "+Application.unityVersion+" timeScale=3 (1 during victory), maximumDeltaTime=0.08");
            foreach(var scene in Scenes) foreach(var win in Wins)
            {
                token.ThrowIfCancellationRequested();
                int before=errors;
                deadline=EditorApplication.timeSinceStartup+90;
                Log($"BEGIN {scene}/{win}");
                try
                {
                    await Test(scene,win,token);
                    Require(before==errors,"Unity reported runtime errors");
                    passed++;
                    Log($"PASS {scene}/{win}");
                }
                catch(OperationCanceledException) when(token.IsCancellationRequested) { throw; }
                catch(Exception ex) { Log($"FAIL {scene}/{win} {ex}"); }
            }
            bool unchanged=had==PlayerPrefs.HasKey("BattleHistory") && history==PlayerPrefs.GetString("BattleHistory","");
            bool success=unchanged && passed==12 && errors==0;
            Log($"FINISH {(success?"PASS":"FAIL")} passed={passed}/12 errors={errors} warnings={warnings} historyUnchanged={unchanged}");
        }
        catch(Exception ex) { Log("ABORT "+ex); }
        finally
        {
            if(running)
            {
                Cleanup();
                EditorApplication.delayCall+=()=>{ if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); };
            }
        }
    }

    static void Capture(string dir,string name)
    {
        Texture2D image=ScreenCapture.CaptureScreenshotAsTexture();
        Require(image!=null && image.width>0 && image.height>0,"Screen capture failed");
        try { File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG()); }
        finally { UnityEngine.Object.Destroy(image); }
    }
    static async UniTask Frame(CancellationToken token)
    {
        await UniTask.Yield(PlayerLoopTiming.Update, token);
        await UnityEngine.Awaitable.EndOfFrameAsync(token);
    }
    static async UniTask Test(string scene,string win,CancellationToken token)
    {
        string dir=Path.Combine(folder,scene+"_"+win);
        Directory.CreateDirectory(dir);
        loaded=null;
        var load=SceneManager.LoadSceneAsync("Assets/Scenes/"+scene+".unity",LoadSceneMode.Single);
        Require(load!=null,"Scene not in active build list");
        while(!load.isDone) await UniTask.Yield(PlayerLoopTiming.Update,token);
        var m=loaded;
        Require(m!=null && !m.enabled && m.gameObject.scene.name==scene,"Could not isolate manager before Start");
        Require(Get<object>(m,"_matchRecord")==null,"Unexpected game loop");
        var a=Get<Animator>(m,"_playerAnimator");
        var choices=Get<string[]>(m,"_playerWinTriggers");
        Require(choices.Contains(win) && !choices.Contains("Win4"),"Invalid production trigger list");
        ManagerType.GetField("_playerWinTriggers",Flags).SetValue(m,new[]{win});
        var stage=Get<TournamentStage>(m,"_currentStage");
        var data=new MatchData();
        data.SetStage(stage);
        ManagerType.GetField("_matchData",Flags).SetValue(m,data);
        Get<UIManager>(m,"_uiManager")?.InitializeHealthBars(stage);
        Time.timeScale=3f;
        Call(m,"HideBattleUIForCinematic");
        foreach(var field in new[]{"_startBackGround","_playerCanvas","_opponentCanvas"})
            Get<GameObject>(m,field)?.SetActive(false);
        Call(m,"SwitchToIdleCamera");
        do { await Frame(token); } while (Time.timeSinceLevelLoad<2.5f);
        var camera=Camera.main;
        Require(camera!=null && a!=null && a.isInitialized && a.HasState(0,Animator.StringToHash(win)),
            "Missing main camera or requested animator state");
        var bones=a.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r=>r.bones)
            .Where(b=>b!=null && b!=a.transform).Distinct().ToArray();
        if(bones.Length==0) bones=a.GetComponentsInChildren<Transform>(true).Where(t=>t!=a.transform).ToArray();
        Require(bones.Length>0,"No bone transforms found");
        var camHome=camera.transform.position;
        var rotHome=camera.transform.rotation;
        var actorHome=a.transform.position;
        Capture(dir,"00-before");
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(token);
        using var csv=new StreamWriter(Path.Combine(dir,"frames.csv"));
        csv.WriteLine("frame,seconds,stateHash,shortNameHash,clip,normalized,blend,camX,camY,camZ,qX,qY,qZ,qW,boneDeltaDegrees,movingBones,actorY,boneStepDegrees");
        try
        {
            float start=Time.time;
            // Choose a reproducible winning draw with the unmodified scene opponent.
            // Rewind only that draw so ProcessRound performs the real AI call and judging.
            Require(BattleHistoryManager.Instance==null || BattleHistoryManager.Instance.CurrentMatch==null,
                "Active match history would be affected");
            bool tutorial=stage==TournamentStage.Qualifiers;
            var cam=Get<CameraManager>(m,"_camController");
            var hand=HandType.Rock;
            for(int attempt=0;;attempt++)
            {
                Require(attempt<100,"Could not arrange a winning draw");
                var seed=UnityEngine.Random.state;
                if((HandType)Call(m,"GenerateOpponentHand",hand)!=HandType.Scissors) continue;
                UnityEngine.Random.state=seed;
                break;
            }
            var task=((UniTask<bool>)Call(m,"ProcessRound",hand,cts.Token)).AsTask();
            Require(data.PlayerWins==1,"Expected a winning round");
            bool sideShot=false, riseCaptured=false;
            var thresholds=new[]{.1f,.25f,.5f,.75f,.9f};
            float end = win == "Win" ? 0.916f : win == "Win2" ? 0.5f : 0.875f;
            var frameNames=new[]{"10-early","25-quarter","50-middle","75-quarter","90-late"};
            float pathLength=0;
            int outside=0;
            Vector3? previousCam=null;
            float minX=1,minY=1,maxX=0,maxY=0;
            int captures=0,seen=0,moved=0;
            float maxAngle=0,maxShift=0,maxRotation=0,peak=0;
            Quaternion[] reference=null, previous=null;
            float[] firstTimes=new float[5];
            int endFrames=0;
            while(endFrames<30)
            {
                await Frame(token);
                Require(m!=null && a!=null && camera!=null,"Scene unexpectedly unloaded");
                var state=a.GetCurrentAnimatorStateInfo(0);
                bool blend=a.IsInTransition(0);
                bool target=state.shortNameHash==Animator.StringToHash(win);
                float progress=state.normalizedTime/end;
                var pos=camera.transform.position;
                var rot=camera.transform.rotation;
                float delta=0, step=0; int changed=0;
                if(target)
                {
                    seen++;
                    if(reference==null)
                    {
                        reference=bones.Select(b=>b.localRotation).ToArray();
                        previous=(Quaternion[])reference.Clone();
                    }
                    for(int i=0;i<bones.Length;i++)
                    {
                        float d=Quaternion.Angle(reference[i],bones[i].localRotation);
                        step=Mathf.Max(step,Quaternion.Angle(previous[i],bones[i].localRotation));
                        previous[i]=bones[i].localRotation;
                        delta=Mathf.Max(delta,d);
                        if(d>1f) changed++;
                    }
                    maxAngle=Mathf.Max(maxAngle,delta); moved=Math.Max(moved,changed);
                    maxShift=Mathf.Max(maxShift,Vector3.Distance(pos,camHome));
                    maxRotation=Mathf.Max(maxRotation,Quaternion.Angle(rot,rotHome));
                    peak=Mathf.Max(peak,state.normalizedTime);
                    if(!blend && progress>.055f && progress<.99f)
                    {
                        if(previousCam.HasValue) pathLength+=Vector3.Distance(previousCam.Value,pos);
                        previousCam=pos;
                        bool clipped=false;
                        foreach(var bone in bones)
                        {
                            var uv=camera.WorldToViewportPoint(bone.position);
                            if(uv.z<=0 || uv.x<0 || uv.y<0 || uv.x>1 || uv.y>1) clipped=true;
                            minX=Mathf.Min(minX,uv.x); maxX=Mathf.Max(maxX,uv.x);
                            minY=Mathf.Min(minY,uv.y); maxY=Mathf.Max(maxY,uv.y);
                        }
                        if(clipped) outside++;
                    }
                    if(captures<thresholds.Length && progress>=thresholds[captures])
                    {
                        firstTimes[captures]=state.normalizedTime;
                        Capture(dir,frameNames[captures++]);
                    }
                }
                var clips=a.GetCurrentAnimatorClipInfo(0);
                string clip=clips.Length>0 && clips[0].clip!=null ? clips[0].clip.name.Replace(',','_') : "";
                csv.WriteLine(FormattableString.Invariant($"{Time.frameCount},{Time.time-start:F4},{state.fullPathHash},{state.shortNameHash},{clip},{state.normalizedTime:F5},{blend},{pos.x},{pos.y},{pos.z},{rot.x},{rot.y},{rot.z},{rot.w},{delta:F3},{changed},{a.transform.position.y},{step:F4}"));
                if(!riseCaptured && Mathf.Abs(a.transform.position.y-actorHome.y)>.5f)
                {
                    riseCaptured=true;
                    Time.timeScale=1;
                    Capture(dir,"05-rise");
                }
                if(tutorial && cam!=null && cam.sideCam!=null && cam.sideCam.Priority.Value==20)
                {
                    if(!sideShot) { sideShot=true; Log("CHICKEN side camera reached"); }
                    if(++endFrames>=12) break;
                }
                if(task.IsCompleted) { Require(task.GetAwaiter().GetResult(),"Round unexpectedly ended"); endFrames++; }
                if(Time.time-start>45f) throw new TimeoutException("ProcessRound exceeded 45 game seconds");
            }
            if(tutorial)
            {
                // Tutorial chains directly to the chicken rather than returning to idle.
                // Stop before the result dialog or transition to 02TutorialEnd.
                Require(sideShot,"Chicken shot did not activate");
                Capture(dir,"99-chicken");
                cts.Cancel();
                try { await task; } catch (OperationCanceledException) { }
            }
            else Capture(dir,"99-restored");
            float distance=Vector3.Distance(camera.transform.position,camHome);
            float angle=Quaternion.Angle(camera.transform.rotation,rotHome);
            float actorDelta=Vector3.Distance(a.transform.position,actorHome);
            Log(FormattableString.Invariant($"DATA {scene}/{win} seen={seen} movingBones={moved}/{bones.Length} maxBoneDeg={maxAngle:F2} maxCamShift={maxShift:F3} maxCamDeg={maxRotation:F2} peak={peak:F3} captures={captures} normalized={firstTimes[0]:F3},{firstTimes[2]:F3},{firstTimes[4]:F3} returnPos={distance:F3} returnRot={angle:F2} actorDelta={actorDelta:F4}"));
            Log(FormattableString.Invariant($"CAM {scene}/{win} travel={pathLength:F2} outside={outside} x={minX:F3}..{maxX:F3} y={minY:F3}..{maxY:F3}"));
            Require(pathLength>.1f,"Camera stayed stationary throughout the dance");
            Require(outside==0,"A tracked bone left the camera frame");
            Require(camera.transform.Find("Lava Victory Fill")==null,"Victory light not released");
            Require(seen>=5 && captures==thresholds.Length,"Incomplete animator or screenshot coverage");
            Require(moved>0 && maxAngle>1,"No visible bone rotation");
            Require(maxShift>.01f || maxRotation>.1f,"No camera motion detected");
            if(!tutorial)
            {
                Require(actorDelta<.01f,"Actor did not return home");
                Require(distance<.01f && angle<.1f,"Camera did not return home");
            }
            if(scene!="06Lava" && !tutorial)
            {
                var controller=Get<CameraManager>(m,"_camController");
                Require(controller!=null && controller.idleCam!=null && controller.idleCam.Priority.Value==20,
                    "Idle camera did not regain priority");
            }
            Require(Get<object>(m,"_matchRecord")==null,"Unexpected match created");
        }
        finally { cts.Cancel(); }
    }
}
#endif
