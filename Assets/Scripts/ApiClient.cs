using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public class ApiClient : MonoBehaviour
{
    [Serializable]
    private class Endpoints
    {
        public string local = "";
        public string production = "";
    }

    public string BaseUrl => ActiveUrl;
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
    // Installed mobile clients always use the production origin, including development builds.
    public static string ActiveUrl => ProductionUrl;
    internal static int? LocalPort => null;
#else
    public static string ActiveUrl => LoadUrl(Application.isEditor || Debug.isDebugBuild || LocalPort.HasValue);

    internal static int? LocalPort =>
        int.TryParse(DominoSession.Option("-dominoPort"), out int port) && port > 0 && port <= 65535
            ? port : (int?)null;

#endif
    public static string ProductionUrl => LoadUrl(false);

    internal static string SessionUrl(string url)
    {
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        if (!string.Equals(url, ProductionUrl, StringComparison.Ordinal))
            throw new InvalidOperationException("Mobile sessions require the configured production origin.");
#endif
        var uri = new Uri(url, UriKind.Absolute);
        if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            throw new InvalidOperationException("Remote sessions require HTTPS.");
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    internal static UriBuilder SocketUri(string url)
    {
        var uri = new UriBuilder(SessionUrl(url));
        uri.Scheme = uri.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
        return uri;
    }

    private static string LoadUrl(bool local)
    {
        var asset = Resources.Load<TextAsset>("ApiEndpoints");
        if (!asset) throw new InvalidOperationException("Missing Resources/ApiEndpoints.json");
        var endpoints = JsonUtility.FromJson<Endpoints>(asset.text);
        string url = local ? endpoints?.local : endpoints?.production;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (local ? !uri.IsLoopback || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                   : uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || uri.HostNameType != UriHostNameType.Dns ||
                     !uri.Host.Contains(".") || !uri.IsDefaultPort) ||
            uri.AbsolutePath != "/" ||
            uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "")
            throw new InvalidOperationException("Invalid " + (local ? "local" : "production") + " URL in ApiEndpoints.json");
        return uri.GetLeftPart(UriPartial.Authority);
    }

    [SerializeField] public string userId;            


    public void SetUserId(string newUserId)
    {
        userId = newUserId;
    }

    public async Task<string> Get(string path)
    {
        var url = $"{BaseUrl}{path}";
        using (var req = UnityWebRequest.Get(url))
        {
            req.SetRequestHeader("X-User-Id", userId);
           
            req.redirectLimit = 0;
            var op = req.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"GET {url} failed: {req.result} - {req.error} - {req.downloadHandler.text}");
                return null;
            }

            return req.downloadHandler.text;
        }
    }

    public async Task<string> Post(string path, string jsonBody)
    {
        var url = $"{BaseUrl}{path}";
        using (var req = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody ?? "{}");
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("X-User-Id", userId);

            req.redirectLimit = 0;
            var op = req.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"POST {url} failed: {req.result} - {req.error} - {req.downloadHandler.text}");
                return null;
            }

            return req.downloadHandler.text;
        }
    }

    //  PUT
    public async Task<string> Put(string path, string jsonBody)
    {
        var url = $"{BaseUrl}{path}";
        // UnityWebRequest.Put sets method + upload handler, but we override to ensure JSON
        using (var req = UnityWebRequest.Put(url, jsonBody ?? "{}"))
        {
            req.method = "PUT"; // make sure it�s actually PUT
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("X-User-Id", userId);

            req.redirectLimit = 0;
            var op = req.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"PUT {url} failed: {req.result} - {req.error} - {req.downloadHandler.text}");
                return null;
            }

            return req.downloadHandler.text;
        }
    }

    //  DELETE 
    public async Task<string> Delete(string path)
    {
        var url = $"{BaseUrl}{path}";
        using (var req = UnityWebRequest.Delete(url))
        {
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("X-User-Id", userId);

            req.redirectLimit = 0;
            var op = req.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"DELETE {url} failed: {req.result} - {req.error} - {req.downloadHandler.text}");
                return null;
            }

            return req.downloadHandler.text;
        }
    }
}
