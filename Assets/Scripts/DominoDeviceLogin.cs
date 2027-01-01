using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

// Only the device credential is persisted. Never save a password or a bearer token.
internal static class DominoDeviceLogin
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern string DominoReadLogin(string name);
    [DllImport("__Internal")] static extern int DominoWriteLogin(string name,string token);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public int size; public IntPtr data; }
    [DllImport("crypt32.dll")] static extern bool CryptProtectData(ref Blob input,IntPtr description,ref Blob entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob result);
    [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob input,IntPtr description,ref Blob entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob result);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr data);

    static byte[] Protect(string name,byte[] bytes,bool encrypt)
    {
        var scope=Encoding.UTF8.GetBytes(name);
        var data=GCHandle.Alloc(bytes,GCHandleType.Pinned);
        var context=GCHandle.Alloc(scope,GCHandleType.Pinned);
        Blob output=default;
        try{
            var input=new Blob{size=bytes.Length,data=data.AddrOfPinnedObject()};
            var entropy=new Blob{size=scope.Length,data=context.AddrOfPinnedObject()};
            bool ok=encrypt
                ? CryptProtectData(ref input,IntPtr.Zero,ref entropy,IntPtr.Zero,IntPtr.Zero,1,out output)
                : CryptUnprotectData(ref input,IntPtr.Zero,ref entropy,IntPtr.Zero,IntPtr.Zero,1,out output);
            if(!ok)throw new InvalidOperationException("Windows credential storage unavailable.");
            var result=new byte[output.size];
            Marshal.Copy(output.data,result,0,result.Length);
            return result;
        }finally{
            if(output.data!=IntPtr.Zero)LocalFree(output.data);
            context.Free();
            data.Free();
        }
    }
#endif

    internal static string Scope(string endpoint,string profile)
    {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR || UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return "DominoLogin."+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint+"|"+profile))).Replace("-","");
#else
        return null;
#endif
    }

    internal static string Read(string key)
    {
        if(key==null)return null;
#if UNITY_IOS && !UNITY_EDITOR
        return DominoReadLogin(key);
#elif UNITY_ANDROID && !UNITY_EDITOR
        using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
        using(var store=new AndroidJavaClass("com.tundastudios.domino.DominoDeviceLogin"))
            return store.CallStatic<string>("read",activity,key);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string encrypted=PlayerPrefs.GetString(key,"");
        return encrypted=="" ? null : Encoding.UTF8.GetString(Protect(key,Convert.FromBase64String(encrypted),false));
#else
        return null;
#endif
    }

    internal static bool Write(string key,string value)
    {
        if(key==null)return false;
        try{
#if UNITY_IOS && !UNITY_EDITOR
            return DominoWriteLogin(key,value??"")!=0;
#elif UNITY_ANDROID && !UNITY_EDITOR
            using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var store=new AndroidJavaClass("com.tundastudios.domino.DominoDeviceLogin"))
                return store.CallStatic<bool>("write",activity,key,value??"");
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(string.IsNullOrEmpty(value))PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key,Convert.ToBase64String(Protect(key,Encoding.UTF8.GetBytes(value),true)));
            PlayerPrefs.Save();
            return true;
#else
            return false;
#endif
        }catch(Exception){return false;}
    }
}
