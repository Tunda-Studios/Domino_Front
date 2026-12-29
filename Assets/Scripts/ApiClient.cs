using System;
using UnityEngine;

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

    private static Endpoints cachedEndpoints;

    private static string LoadUrl(bool local)
    {
        if (cachedEndpoints == null)
        {
            var asset = Resources.Load<TextAsset>("ApiEndpoints");
            if (!asset) throw new InvalidOperationException("Missing Resources/ApiEndpoints.json");
            cachedEndpoints = JsonUtility.FromJson<Endpoints>(asset.text);
        }
        string url = local ? cachedEndpoints?.local : cachedEndpoints?.production;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (local ? !uri.IsLoopback || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                   : uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || uri.HostNameType != UriHostNameType.Dns ||
                     !uri.Host.Contains(".") || !uri.IsDefaultPort) ||
            uri.AbsolutePath != "/" ||
            uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "")
            throw new InvalidOperationException("Invalid " + (local ? "local" : "production") + " URL in ApiEndpoints.json");
        return uri.GetLeftPart(UriPartial.Authority);
    }
}
