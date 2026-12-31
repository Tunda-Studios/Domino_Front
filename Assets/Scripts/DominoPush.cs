using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public sealed partial class LocalDominoTable
{
    string registeredPushToken, registeredPushUser;
    bool pushRegistering;
    float nextPushPoll;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
    bool pushPermissionRequested;
#endif

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern void DominoRequestPushPermission();

    [DllImport("__Internal")]
    static extern string DominoGetPushToken();
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
    static volatile string androidPushToken;
    bool androidChannelCreated, androidTokenFetching, androidFirebaseUnavailable;
    float nextAndroidTokenRetry;

    sealed class AndroidFcmTokenListener : AndroidJavaProxy
    {
        readonly Action<string> onDone;

        public AndroidFcmTokenListener(Action<string> onDone)
            : base("com.google.android.gms.tasks.OnCompleteListener")
        {
            this.onDone = onDone;
        }

        // Invoked by Play Services Task on completion.
        public void onComplete(AndroidJavaObject task)
        {
            string token = null;
            try
            {
                if (task != null && task.Call<bool>("isSuccessful"))
                    token = task.Call<string>("getResult");
            }
            catch (Exception) { }
            finally
            {
                onDone?.Invoke(token);
            }
        }
    }

    static int AndroidSdkInt()
    {
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                return version.GetStatic<int>("SDK_INT");
        }
        catch (Exception)
        {
            return 0;
        }
    }

    void CreateAndroidNotificationChannel()
    {
        if (androidChannelCreated) return;
        androidChannelCreated = true;
        try
        {
            if (AndroidSdkInt() < 26) return;
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return;
                using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "notification"))
                {
                    if (manager == null) return;
                    using (var channel = new AndroidJavaObject("android.app.NotificationChannel", "domino_turns", "Turn Alerts", 4))
                    {
                        channel.Call("setDescription", "Alerts when it is your turn to play.");
                        manager.Call("createNotificationChannel", channel);
                    }
                }
            }
        }
        catch (Exception) { }
    }

    void TryFetchAndroidFcmToken()
    {
        if (androidTokenFetching || androidFirebaseUnavailable || !string.IsNullOrEmpty(androidPushToken)) return;
        androidTokenFetching = true;
        try
        {
            using (var fcmClass = new AndroidJavaClass("com.google.firebase.messaging.FirebaseMessaging"))
            using (var instance = fcmClass.CallStatic<AndroidJavaObject>("getInstance"))
            using (var tokenTask = instance?.Call<AndroidJavaObject>("getToken"))
            {
                if (tokenTask == null)
                {
                    androidTokenFetching = false;
                    return;
                }
                tokenTask.Call<AndroidJavaObject>("addOnCompleteListener", new AndroidFcmTokenListener(token =>
                {
                    if (!string.IsNullOrEmpty(token)) androidPushToken = token;
                    androidTokenFetching = false;
                }));
            }
        }
        catch (Exception)
        {
            // Firebase Messaging is optional; fail silently when not bundled.
            androidTokenFetching = false;
            androidFirebaseUnavailable = true;
        }
    }
#endif

    void RequestPushRegistration()
    {
        if (Session?.SignedIn != true) return;
        nextPushPoll = 0f;
#if UNITY_IOS && !UNITY_EDITOR
        if (!pushPermissionRequested)
        {
            pushPermissionRequested = true;
            DominoRequestPushPermission();
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        CreateAndroidNotificationChannel();
        if (!pushPermissionRequested)
        {
            pushPermissionRequested = true;
            if (AndroidSdkInt() >= 33 && !UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS"))
                UnityEngine.Android.Permission.RequestUserPermission("android.permission.POST_NOTIFICATIONS");
        }
        TryFetchAndroidFcmToken();
#endif
    }

    void PollPushToken()
    {
        if (Session?.SignedIn != true || pushRegistering) return;
        if (Time.unscaledTime < nextPushPoll) return;
        nextPushPoll = Time.unscaledTime + 2f;

        string token = null;
        string platform = null;
#if UNITY_IOS && !UNITY_EDITOR
        token = DominoGetPushToken();
        platform = "ios";
#elif UNITY_ANDROID && !UNITY_EDITOR
        if (string.IsNullOrEmpty(androidPushToken) && !androidTokenFetching && !androidFirebaseUnavailable && Time.unscaledTime >= nextAndroidTokenRetry)
        {
            nextAndroidTokenRetry = Time.unscaledTime + 30f;
            TryFetchAndroidFcmToken();
        }
        token = androidPushToken;
        platform = "android";
#endif
        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(platform)) return;
        string userId = Session.User;
        if (string.IsNullOrEmpty(userId)) return;
        if (registeredPushUser == userId && registeredPushToken == token) return;

        RegisterPushTokenAsync(Session, userId, token, platform);
    }

    async void RegisterPushTokenAsync(DominoSession session, string userId, string token, string platform)
    {
        pushRegistering = true;
        try
        {
            bool ok = await session.RegisterPushToken(token, platform);
            if (ok && this && Session == session)
            {
                registeredPushUser = userId;
                registeredPushToken = token;
            }
        }
        catch (Exception) { }
        finally
        {
            pushRegistering = false;
        }
    }
}
