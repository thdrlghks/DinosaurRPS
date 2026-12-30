#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Core.Data;
using Core.Enums;
using Core.Interfaces;
using Cysharp.Threading.Tasks;
using Managers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UObject = UnityEngine.Object;

// Manual editor regression suite. Exercises the actual shortcut handler, not OS keyboard events.
// Breaks off every match before the winning score. Does not write, restore or delete PlayerPrefs.
public static class DinoHotkeyChecks
{
    const string Prefix = "DinoKeys.Probe.";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static string Output => Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".utmp", "DinoHotkeys");
    static bool Active => SessionState.GetBool(Prefix+"Active",false);
    static bool running;
    static CancellationTokenSource life;
    static double deadline;
    static bool background, had;
    static float maxDelta;
    static string history;
    static UnityEngine.Random.State rng;
    static int errors, warnings, passed;
    static Type driverType;
    static MethodInfo handler;
    static readonly List<string> visited = new List<string>();
    static string SceneName => SceneManager.GetActiveScene().name;
    static TournamentGameManager Manager => UObject.FindFirstObjectByType<TournamentGameManager>();
    static MatchData Match => Field<MatchData>(Manager,"_matchData");
    static T Field<T>(object o, string name) => (T)o.GetType().GetField(name,Instance).GetValue(o);
    static void Log(string text) => File.AppendAllText(Path.Combine(Output,"results.txt"), DateTime.Now.ToString("HH:mm:ss.fff ") + text + "\n");
    static void Check(bool ok,string message) { if(!ok) throw new InvalidOperationException(message+" ["+SceneName+", frame="+Time.frameCount+"]"); }
    static void Pass(string msg) { passed++; Log("PASS "+msg); }
    static string Snapshot() => string.Join("|",EditorSceneManager.GetSceneManagerSetup().Select(s=>(s.isActive?"A":"-")+(s.isLoaded?"L":"-")+s.path));
    [InitializeOnLoadMethod]
    static void Setup()
    {
        EditorApplication.playModeStateChanged -= Changed;
        if(Active) EditorApplication.playModeStateChanged += Changed;
    }
    [MenuItem("Tools/Dinosaur RPS/Run Debug Shortcut Checks")]
    public static void Run()
    {
        if(Active || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output,"results.txt"),"");
        File.WriteAllText(Path.Combine(Output,"unity.log"),"");
        SessionState.SetBool(Prefix+"OK",false);
        SessionState.SetString(Prefix+"Previous",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
        SessionState.SetString(Prefix+"Setup",Snapshot());
        try
        {
            if(PrefabStageUtility.GetCurrentPrefabStage()!=null || Enumerable.Range(0, SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Exit prefab mode and save any dirty scene first.");
            SceneAsset menu = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/00MainMenu.unity");
            if(menu==null) throw new FileNotFoundException("00MainMenu missing");
            SessionState.SetBool(Prefix+"Active",true);
            Setup();
            EditorSceneManager.playModeStartScene=menu;
            Log("BEGIN Unity "+Application.unityVersion+" before="+Snapshot()+" batch="+Application.isBatchMode);
            EditorApplication.EnterPlaymode();
        }
        catch(Exception e) { Log("FAIL "+e); Restore(); }
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!Active) return;
        if(state==PlayModeStateChange.EnteredPlayMode && !running) Execute().Forget();
        if(state==PlayModeStateChange.ExitingPlayMode) Cleanup();
        if(state==PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Restore;
    }
    static void Restore()
    {
        EditorApplication.playModeStateChanged -= Changed;
        var prev = SessionState.GetString(Prefix+"Previous","");
        EditorSceneManager.playModeStartScene = prev=="" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prev);
        bool restored=Snapshot()==SessionState.GetString(Prefix+"Setup","") && (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)??"")==prev;
        bool ok = SessionState.GetBool(Prefix+"OK",false) && restored;
        SessionState.EraseBool(Prefix+"Active");
        Log("RESTORED "+restored+" setup="+Snapshot()+" startScene="+prev);
        Log("FINISH "+(ok?"PASS":"FAIL"));
        Debug.Log("[Debug shortcuts] " + (ok ? "PASS" : "FAIL") + " - " + Output);
    }
    static void Observe(string msg,string stack,LogType type)
    {
        if(type==LogType.Log) return;
        if(type==LogType.Warning) warnings++; else errors++;
        File.AppendAllText(Path.Combine(Output,"unity.log"),$"{Time.frameCount} [{type}] {msg}\n{stack}\n");
    }
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        visited.Add(scene.name);
        Log("SCENE "+scene.name+" handle="+scene.handle);
    }
    static void Watchdog()
    {
        if(!running || EditorApplication.timeSinceStartup < deadline) return;
        Log("FAIL stalled in "+SceneName);
        Cleanup();
        EditorApplication.ExitPlaymode();
    }
    static void Cleanup()
    {
        if(!running) return;
        running=false;
        EditorApplication.update-=Watchdog;
        SceneManager.sceneLoaded-=Loaded;
        Application.logMessageReceived-=Observe;
        life.Cancel();
        Application.runInBackground=background;
        Time.maximumDeltaTime=maxDelta;
        UnityEngine.Random.state=rng;
    }
    static void Press(KeyCode code,bool shift=false)
    {
        var obj=UObject.FindFirstObjectByType(driverType);
        Check(obj!=null,"DinoDebugKeys not installed");
        Log("KEY "+(shift?"Shift+":"")+code+" "+SceneName+" frame="+Time.frameCount+" scale="+Time.timeScale);
        handler.Invoke(obj,new object[]{code,shift});
    }
    static async UniTask Frames(int n=1)
    {
        for(int i=0;i<n;i++) await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate,life.Token);
    }
    static async UniTask Until(Func<bool> condition,string action,double timeout=20)
    {
        double end=EditorApplication.timeSinceStartup+timeout;
        while(!condition())
        {
            Check(EditorApplication.timeSinceStartup < end,"Timeout "+action);
            await Frames();
        }
    }
    static async UniTask Arrive(string scene,int oldHandle)
    {
        await Until(()=> SceneName==scene && SceneManager.GetActiveScene().handle!=oldHandle && !SceneController.Instance.IsLoading(),"loading "+scene,45);
        await Frames(2);
        Check(SceneName==scene,"Unexpected transition past "+scene);
    }
    static async UniTask Jump(KeyCode key,string scene,bool shift=false)
    {
        int handle=SceneManager.GetActiveScene().handle;
        Press(key,shift);
        await Arrive(scene,handle);
        Pass((shift?"Shift+":"")+key+" → "+scene);
    }
    static async UniTask Battle()
    {
        await Until(()=>Manager!=null && Field<bool>(Manager,"_canInput"),"awaiting input",12);
    }
    // Re-sample the unchanged AI in test memory just for this first semi-final hand.
    sealed class FirstWin : IOpponentHandGenerator
    {
        readonly IOpponentHandGenerator source;
        internal FirstWin(IOpponentHandGenerator real){source=real;}
        public HandType GenerateOpponentHand(HandType hand,TournamentStage stage,bool wonOnce)
        {
            Check(stage==TournamentStage.SemiFinals && !wonOnce && hand==HandType.Rock,"first semi-final fixture");
            for(int i=0;i<128;i++)
            {
                var choice=source.GenerateOpponentHand(hand,stage,wonOnce);
                if(choice==HandType.Scissors) return choice;
            }
            throw new InvalidOperationException("No winning candidate from live generator");
        }
    }
    static async UniTask Clock()
    {
        Press(KeyCode.LeftBracket); await Frames(2);
        Check(Time.timeScale>0f && Time.timeScale<1f,"speed decrease");
        float slow=Time.timeScale;
        Press(KeyCode.RightBracket); await Frames(2);
        Check(Mathf.Approximately(Time.timeScale,1f),"speed increase from previous level");
        Press(KeyCode.RightBracket); await Frames(2);
        float fast=Time.timeScale;
        Check(fast>1f,"speed increase");
        Press(KeyCode.Backslash); await Frames(2);
        Check(Mathf.Approximately(Time.timeScale,1f),"speed reset");
        Pass("speed "+slow+" / 1 / "+fast+" / 1");
        Press(KeyCode.P); await Frames(3);
        double frozen = Time.timeAsDouble;
        await Frames(3);
        Check(GamePause.IsPaused && Time.timeScale==0f && Math.Abs(Time.timeAsDouble-frozen)<1e-6,"P pause");
        Press(KeyCode.Period);
        int forward=0;
        double last=frozen;
        for(int i=0;i<6;i++)
        {
            await Frames();
            if(Time.timeAsDouble-last>1e-6) forward++;
            last=Time.timeAsDouble;
        }
        Check(forward==1 && Time.timeScale==0f && GamePause.IsPaused,"step moved "+forward+" frames instead of one");
        Press(KeyCode.P); await Frames(3);
        Check(!GamePause.IsPaused && Mathf.Approximately(Time.timeScale,1f) && Time.timeAsDouble>last,"P resume");
        Pass("pause / period moved exactly one scaled frame / resume");
    }
    static async UniTask Test()
    {
        await Frames(3);
        Check(SceneName=="00MainMenu","unexpected initial scene");
        driverType=typeof(TournamentGameManager).Assembly.GetType("DinoDebugKeys",true);
        handler=driverType.GetMethod("HandleKey",Instance,null,new[]{typeof(KeyCode),typeof(bool)},null);
        Check(handler!=null,"HandleKey(KeyCode,bool) missing");
        await Jump(KeyCode.Alpha1,"Tutorial");
        await Battle();
        Check(!Manager.GetComponent<TutorialDirector>().PaperUnlocked,"tutorial W should be locked");
        await Jump(KeyCode.Alpha2,"QuarterFinals");
        await Battle();
        Check(Manager.GetComponent<TutorialDirector>().PaperUnlocked,"8강 W should be unlocked");
        await Jump(KeyCode.R,"QuarterFinals",true);
        await Battle();
        Check(Manager.GetComponent<TutorialDirector>().PaperUnlocked,"Shift+R lost 8강 W");
        Pass("tutorial lock and quarter-final paper restored");
        await Jump(KeyCode.Alpha4,"FinalRound");
        await Battle();
        await Clock();
        await Jump(KeyCode.Alpha3,"06Lava");
        await Battle();
        var m=Manager;
        var aiField=typeof(TournamentGameManager).GetField("_opponentAI",Instance);
        var real=(IOpponentHandGenerator)aiField.GetValue(m);
        aiField.SetValue(m,new FirstWin(real));
        typeof(TournamentGameManager).GetMethod("SelectHandFromKey",Instance).Invoke(m,new object[]{KeyCode.E});
        var start=Time.timeAsDouble;
        Press(KeyCode.Tab);
        await Until(()=>Match.TotalRounds==1,"Tab countdown",12);
        Check(Time.timeAsDouble-start<5 && Match.PlayerWins==1 && Match.HasPlayerWonOnce,"Tab countdown or round scoring");
        aiField.SetValue(m,real);
        Pass("Tab from countdown reaches first semi-final win in "+(Time.timeAsDouble-start).ToString("F3")+" game seconds");
        await Frames(2);
        start=Time.timeAsDouble;
        Press(KeyCode.Tab);
        await Until(()=>Manager!=null && Field<bool>(Manager,"_canInput"),"Tab presentation skip",12);
        Check(Time.timeAsDouble-start<5 && Match.TotalRounds==1,"Tab presentation to next round");
        Pass("Tab after hand selected reaches next input in "+(Time.timeAsDouble-start).ToString("F3")+" game seconds");
        await Jump(KeyCode.R,"06Lava",true);
        await Battle();
        Check(Match.PlayerWins==1 && Match.OpponentWins==0 && Match.HasPlayerWonOnce &&
            Match.GetPlayerHealth(TournamentStage.SemiFinals)==2 && Match.GetOpponentHealth(TournamentStage.SemiFinals)==1 &&
            BattleHistoryManager.Instance.CurrentMatch.TotalRounds==1 && BattleHistoryManager.Instance.CurrentMatch.Rounds[0].PlayerHand==HandType.Rock,
            "Shift+R should preserve the already completed round");
        Pass("Shift+R restores 1-0, 2/1 HP, first-win state and prior hand");
        await Jump(KeyCode.R,"06Lava");
        Check(Match.TotalRounds==0 && !Match.HasPlayerWonOnce && BattleHistoryManager.Instance.CurrentMatch.TotalRounds==0,"R should clear match");
        Pass("R resets match");
        await Jump(KeyCode.Alpha5,"VictoryAnimation");
        Check(UObject.FindFirstObjectByType<VideoSceneTransition>()!=null,"no victory video");
        await Jump(KeyCode.Tab,"00MainMenu");
        await Jump(KeyCode.Alpha6,"BadAnimation");
        await Jump(KeyCode.Alpha0,"00MainMenu");
        Press(KeyCode.Tab,true);
        await Frames(2);
        int before=visited.Count;
        int oldHandle=SceneManager.GetActiveScene().handle;
        SceneController.Instance.LoadScene("07End4");
        await Arrive("FinalRound",oldHandle);
        var path=string.Join(",",visited.Skip(before));
        Check(path=="07End4,08Start2,FinalRound","unexpected auto-skip chain "+path);
        Pass("Shift+Tab automatic chained skip "+path);
        await Jump(KeyCode.Alpha5,"VictoryAnimation");
        await Frames(8);
        Check(SceneName=="VictoryAnimation","explicit ending should survive auto-skip");
        await Jump(KeyCode.Alpha0,"00MainMenu");
        Press(KeyCode.Tab,true);
        await Frames(2);
        oldHandle=SceneManager.GetActiveScene().handle;
        SceneController.Instance.LoadScene("07End4");
        await Arrive("07End4",oldHandle);
        await Frames(8);
        Check(SceneName=="07End4" && !SceneController.Instance.IsLoading(),"auto-skip toggle off");
        Pass("manual ending bypass and Shift+Tab off");
        await Jump(KeyCode.Alpha0,"00MainMenu");
    }
    static async UniTask Execute()
    {
        running=true;
        life=new CancellationTokenSource();
        errors=warnings=passed=0;
        visited.Clear();
        background=Application.runInBackground;
        maxDelta=Time.maximumDeltaTime;
        rng=UnityEngine.Random.state;
        had=PlayerPrefs.HasKey("BattleHistory");
        history=PlayerPrefs.GetString("BattleHistory","");
        deadline=EditorApplication.timeSinceStartup+200;
        Application.logMessageReceived+=Observe;
        EditorApplication.update+=Watchdog;
        SceneManager.sceneLoaded+=Loaded;
        Application.runInBackground=true;
        Time.maximumDeltaTime=.08f;
        bool done=false;
        try { await Test(); done=true; }
        catch(Exception e) { Log("FAIL "+e); }
        finally
        {
            if(running)
            {
                bool unchanged=had==PlayerPrefs.HasKey("BattleHistory") && history==PlayerPrefs.GetString("BattleHistory","");
                Log($"SUMMARY passed={passed} errors={errors} warnings={warnings} historyUnchanged={unchanged}");
                SessionState.SetBool(Prefix+"OK",done && errors==0 && unchanged);
                Cleanup();
                EditorApplication.delayCall+=()=>{ if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); };
            }
        }
    }
}
#endif
