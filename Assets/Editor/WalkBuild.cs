using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using DistanceMusic;
using DistanceWalk;
using DistanceNorth;
using Library=DistanceMusic.Library;


public static class WalkBuild {
    const string Dir="Assets/DistanceMusic/";
    public const string ScenePath="Assets/Scenes/Walk.unity";
    public static bool Building { get; private set; }
    static void Check(bool ok,string message){if(!ok)throw new BuildFailedException(message);}
    static T Asset<T>(string name) where T:UnityEngine.Object {
        var a=AssetDatabase.LoadAssetAtPath<T>(name.StartsWith("../")?"Assets/"+name.Substring(3):Dir+name);
        Check(a!=null,"Missing "+name);return a;
    }
    [MenuItem("Distance/Walk/Create Scene")]
    public static void Create(){
        if(File.Exists(ScenePath))return;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,Application.isBatchMode?NewSceneMode.Single:NewSceneMode.Additive);
        try{
            var go=new GameObject("Distance / Walk");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            var camera=go.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;camera.cullingMask=0;
            var ears=new GameObject("Listener");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ears,scene);
            var room=go.AddComponent<WalkRoom>();
            room.ears=ears.AddComponent<AudioListener>();
            ears.AddComponent<SteamAudio.SteamAudioListener>();
            room.pcm=Asset<TextAsset>("Instruments.bytes");
            room.repertoire=Asset<TextAsset>("Repertoire.json");
            room.body=Asset<Font>("../DistanceWalk/ResourceHanRoundedCN-Regular.ttf");
            room.serif=room.body;
            room.voiceFont=Asset<Font>("../DistanceWalk/ResourceHanRoundedCN-Light.ttf");
            
            room.voices=Asset<TextAsset>("../DistanceWalk/Voices.json");
            Check(EditorSceneManager.SaveScene(scene,ScenePath),"Scene save");
        }finally{if(!Application.isBatchMode)EditorSceneManager.CloseScene(scene,true);}
    }

    [MenuItem("Distance/Walk/Verify")]
    public static void Verify(){
        Create();
        var db=Library.Read(Asset<TextAsset>("Repertoire.json"));
        var book=JsonUtility.FromJson<ScriptBook>(Asset<TextAsset>("../DistanceWalk/Voices.json").text);
        var bank=new Bank(db,Asset<TextAsset>("Instruments.bytes").bytes);
        Check(book.lines.Length==64&&book.actors.Length==8,"Walk book");
        var body=Asset<Font>("../DistanceWalk/ResourceHanRoundedCN-Regular.ttf");
        var chars=Directory.GetFiles("Assets/DistanceWalk","*.cs").Concat(new[]{"Assets/DistanceWalk/Voices.json","Assets/DistanceMusic/JourneyCities.cs","Assets/DistanceNorth/CityCatalog.cs"})
            .SelectMany(f=>File.ReadAllText(f)).Distinct().Where(c=>c>127&&!char.IsWhiteSpace(c));
        foreach(var c in chars)Check(body.HasCharacter(c),"Missing character "+c);
        Check(!File.Exists("Assets/DistanceWalk/Resources/Murmur.bytes"),"Unexpected narration bank");
        var notes=new float[4096];
        for(int n=0;n<book.lines.Length;n++){
            var l=new Lamp{line=n,actor=n%8,place=JourneyCities.All[n%40].Id};
            var s=book.Compose(db,l);var score=book.Write(s,l,24000,0);
            Check(score.hits.Length>20&&score.hits.All(e=>e.sample<db.samples.Length&&e.frame>=0&&e.rate>0),"Music "+n);
            foreach(var c in JourneyCities.All){
                var pair=l.Copy();pair.place=c.Id;var z=book.Compose(db,pair);
                Check(s.song.root==z.song.root&&s.song.mode==z.song.mode&&s.song.line==z.song.line&&s.bpm==z.bpm,"Place changed phrase");
            }
            var line=book.Theme(l);
            Check(s.song.mode==0&&s.song.root==60,"Person key "+n);
            if(line.also!=null)Check(line.also.All(i=>i>=0&&i<64&&i!=n),"Companions "+n);
            Check(line.py.Length==line.w.Length-1&&line.syllables.Length==line.py.Length,"Timings "+n);
            var clip=Whisper.Spoken(book,l);
            var data=new float[clip.samples];
            Check(clip.frequency==Whisper.Rate&&data.Length>4000&&clip.GetData(data,0),"Voice "+n);
            Check(data.All(x=>Math.Abs(x)<1)&&data.Any(x=>Math.Abs(x)>.025f),"Voice amplitude "+n);
            UnityEngine.Object.DestroyImmediate(clip);
            if(n<8){
                var reply=Whisper.Spoken(book,l,true);
                Check(reply.samples>4000&&reply.samples<data.Length,"Reply "+n);
                UnityEngine.Object.DestroyImmediate(reply);
            }
            var p=new Performance(bank,s,24000,-1,db.Find(l.place).index,arrange:r=>book.Write(s,l,24000,r)){running=true};
            p.Render(notes,1);Check(notes.All(x=>!float.IsNaN(x))&&notes.Any(x=>Math.Abs(x)>.0001f),"Audio "+n);
        }
        foreach(var c in JourneyCities.All){
            var l=new Lamp{cityOnly=true,place=c.Id};
            var score=book.Compose(db,l);
            Check(score.song.id==c.Id&&l.Label==c.Name&&book.Text(l)==""&&book.Write(score,l,24000,0).hits.Length>0,"City "+c.Name);
        }
        Check(AudioSettings.GetSpatializerPluginName()=="Steam Audio Spatializer","Missing Steam Audio");
        Debug.Log("WALK PASS 64 scores and voices, 2560 mappings, fonts, HRTF");
    }
    public static void Windows(){
        Verify();Build(BuildTarget.StandaloneWindows64,"Builds/WalkPC100/Distance.exe");
    }
    [MenuItem("Distance/Walk/Build Android APK")]
    public static void Android(){
        Verify();
        Check(EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android,"Switch to Android first");
        Build(BuildTarget.Android,"Builds/Distance-Walk-1.0.0.apk");
    }
    static void Build(BuildTarget target,string path){
        var group=NamedBuildTarget.Android;
        string original=PlayerSettings.GetApplicationIdentifier(group),product=PlayerSettings.productName,version=PlayerSettings.bundleVersion;
        int code=PlayerSettings.Android.bundleVersionCode;
        var screenMode=PlayerSettings.fullScreenMode;
        var orientation=PlayerSettings.defaultInterfaceOrientation;
        try{
            Building=true;
            if(target==BuildTarget.StandaloneWindows64)PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.productName="Distance Classroom";
            PlayerSettings.bundleVersion="1.0.0";PlayerSettings.Android.bundleVersionCode=16;
            PlayerSettings.SetApplicationIdentifier(group,"com.distance.listening.classroom");
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.Portrait;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},target=target,locationPathName=path,options=BuildOptions.None});
            Check(result.summary.result==BuildResult.Succeeded,"Music player build failed");
        }finally{
            Building=false;
            PlayerSettings.fullScreenMode=screenMode;
            PlayerSettings.defaultInterfaceOrientation=orientation;
            PlayerSettings.SetApplicationIdentifier(group,original);PlayerSettings.productName=product;
            PlayerSettings.bundleVersion=version;PlayerSettings.Android.bundleVersionCode=code;
        }
    }
}
