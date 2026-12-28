#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

public sealed class NorthAndroid : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 55;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (!WalkBuild.Building) return;
        string main = Path.Combine(path, "src/main");
        string dir = Path.Combine(main, "java/com/distance/listening");
        Directory.CreateDirectory(dir);
        string src = Path.Combine(Application.dataPath, "../Tools/Distance/NorthSensor.java");
        if (!File.Exists(src)) throw new BuildFailedException("Missing Tools/Distance/NorthSensor.java");
        File.Copy(src, Path.Combine(dir,"NorthSensor.java"), true);
        const string android = "http://schemas.android.com/apk/res/android";
        string file = Path.Combine(main,"AndroidManifest.xml");
        var xml = new XmlDocument();
        xml.Load(file);
        var ns = new XmlNamespaceManager(xml.NameTable);
        ns.AddNamespace("android", android);
        XmlElement root = xml.DocumentElement;
        foreach (var suffix in new[]{"COARSE","FINE"}) {
            string name="android.permission.ACCESS_"+suffix+"_LOCATION";
            if (root.SelectSingleNode("uses-permission[@android:name='"+name+"']",ns)!=null) continue;
            var permission = xml.CreateElement("uses-permission");
            permission.SetAttribute("name",android,name);
            root.PrependChild(permission);
        }
        XmlNode app = root.SelectSingleNode("application");
        if (app.SelectSingleNode("meta-data[@android:name='unityplayer.SkipPermissionsDialog']", ns)==null) {
            var skip = xml.CreateElement("meta-data");
            skip.SetAttribute("name",android,"unityplayer.SkipPermissionsDialog");
            skip.SetAttribute("value",android,"true");
            app.AppendChild(skip);
        }
        xml.Save(file);
    }
}
#endif
