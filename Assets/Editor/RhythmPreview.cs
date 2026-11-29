#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using RhythmMilestone;

[InitializeOnLoad]
public static class RhythmPreview
{
    static double began,levelBegan;
    static int stage;
    static bool capturedLoading;
    static readonly BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static RhythmPreview() { EditorApplication.update+=Tick; }
    [MenuItem("Tools/Pulse/Preview Demo")]
    public static void Start()
    {
        SessionState.SetBool("PulsePreview",true);
        EditorApplication.delayCall+=()=> {
            EditorSceneManager.OpenScene("Assets/Scenes/RhythmPrototype.unity");
            var view=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
            view.Show(); view.Focus(); view.maximized=true;
            EditorApplication.isPlaying=true;
        };
    }
    static void Capture(string name)
    {
        string directory=Path.GetFullPath("Screenshots"); Directory.CreateDirectory(directory);
        ScreenCapture.CaptureScreenshot(Path.Combine(directory,name+".png"),1);
    }
    static void Tick()
    {
        if(!SessionState.GetBool("PulsePreview",false)||!EditorApplication.isPlaying) return;
        var game=Object.FindAnyObjectByType<RhythmGamePrototype>(); if(game==null) return;
        var type=game.GetType();
        bool Playing() => (bool)type.GetField("playing",Flags).GetValue(game);
        GameObject menu=(GameObject)type.GetField("menu",Flags).GetValue(game);
        double now=EditorApplication.timeSinceStartup;
        if(stage==0) { began=now; stage=1; }
        if(stage==1 && now-began>.7) { Capture("level-select"); stage=2; }
        if(stage==2 && now-began>1.5)
        {
            menu.GetComponentsInChildren<Button>()[1].onClick.Invoke();
            began=now; stage=3;
        }
        if(stage==3 && now-began>.4)
        {
            Capture("level-setup"); stage=4; began=now;
        }
        if(stage==4 && now-began>.15)
        {
            System.Array.Find(menu.GetComponentsInChildren<Button>(),button=>button.name=="Play").onClick.Invoke();
            var loader=(CanvasGroup)type.GetField("loadingGroup",Flags).GetValue(game);
            if(Playing() || !loader.gameObject.activeInHierarchy || menu.activeInHierarchy)
                throw new System.Exception("Loading screen did not cover the menu before starting playback");
            capturedLoading=false; began=now; stage=5;
        }
        if(stage==5 && !capturedLoading && !Playing() && now-began>.13)
        {
            Capture("level-loading"); capturedLoading=true;
        }
        if(stage==5 && Playing())
        {
            if((bool)type.GetField("tutorial",Flags).GetValue(game))
                throw new System.Exception("Basic selection failed");
            type.GetMethod("ShowMenu",Flags).Invoke(game,null);
            menu.GetComponentsInChildren<Button>()[0].onClick.Invoke();
            Debug.Log("PULSE MATH PREVIEW: both level-card click handlers passed.");
            stage=6;
        }
        if(stage==6 && Playing())
        {
            type.GetField("autoplay",Flags).SetValue(game,true);
            levelBegan=now; stage=7;
        }
        if(stage==7 && now-levelBegan>6.8) { Capture("tutorial-hold"); stage=8; }
        if(stage==8 && now-levelBegan>13.5) { Capture("math-tutorial"); stage=9; }
        if(stage==9 && (bool)type.GetField("finished",Flags).GetValue(game))
        {
            stage=10; began=now;
            Debug.Log("PULSE MATH PREVIEW: Tutorial runtime score="+type.GetField("score",Flags).GetValue(game));
        }
        if(stage==10 && now-began>.4)
        {
            Capture("tutorial-results"); stage=11;
        }
        if(stage==11 && now-began>1)
        {
            type.GetMethod("ShowMenu",Flags).Invoke(game,null);
            SessionState.SetBool("PulsePreview",false); stage=0;
            Debug.Log("PULSE MATH PREVIEW: captures complete; level selection ready.");
        }
    }
}
#endif
