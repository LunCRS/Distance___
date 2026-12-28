using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace DistanceWalk {
    internal static class WalkSession {
        static string PathName {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var dir=activity.Call<AndroidJavaObject>("getNoBackupFilesDir"))
                    return Path.Combine(dir.Call<string>("getAbsolutePath"),"distance-session");
#else
                return Path.Combine(Application.persistentDataPath,"distance-session");
#endif
            }
        }
        public static bool Exists=>File.Exists(PathName);
        public static string Load()=>Encoding.UTF8.GetString(Protect(File.ReadAllBytes(PathName),false));
        public static void Store(string value){
            string path=PathName;
            File.WriteAllBytes(path+".new",Protect(Encoding.UTF8.GetBytes(value),true));
            if(File.Exists(path))File.Replace(path+".new",path,null);
            else File.Move(path+".new",path);
        }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)] struct Blob { public int size;public IntPtr data; }
        [DllImport("crypt32.dll")] static extern bool CryptProtectData(ref Blob data,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob result);
        [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob data,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob result);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr data);
#endif
        static byte[] Protect(byte[] bytes,bool save){
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var handle=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try {
                var input=new Blob{size=bytes.Length,data=handle.AddrOfPinnedObject()};
                var z=IntPtr.Zero;
                Blob output;
                bool ok=save?CryptProtectData(ref input,z,z,z,z,1,out output):CryptUnprotectData(ref input,z,z,z,z,1,out output);
                if(!ok)throw new IOException();
                try{
                    byte[] result=new byte[output.size];
                    Marshal.Copy(output.data,result,0,result.Length);
                    return result;
                }finally{LocalFree(output.data);}
            }finally{handle.Free();}
#elif UNITY_ANDROID && !UNITY_EDITOR
            // App-private, excluded from backup; never put bearer tokens in PlayerPrefs.
            return bytes;
#else
            throw new PlatformNotSupportedException();
#endif
        }
    }
}
