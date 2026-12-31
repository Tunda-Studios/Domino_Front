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
#else
    public static string ActiveUrl
    {
        get
        {
#if UNITY_STANDALONE
            string server = DominoSession.Option("-dominoServer");
            if (Uri.TryCreate(server, UriKind.Absolute, out var remote) &&
                remote.Scheme == Uri.UriSchemeHttps && remote.UserInfo == "")
                return SessionUrl(server);
#endif
            return SelectUrl(Application.isEditor || Debug.isDebugBuild,
                DominoSession.Option("-dominoHost"), DominoSession.Option("-dominoPort"));
        }
    }

    static string SelectUrl(bool development, string host, string port)
    {
        bool overridePort = int.TryParse(port, out int number) && number > 0 && number <= 65535;
        if (!development && !overridePort && string.IsNullOrEmpty(host)) return ProductionUrl;
        var local = new UriBuilder(LoadUrl(true));
        if (!string.IsNullOrEmpty(host))
        {
            if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
                throw new InvalidOperationException("Expected a loopback host without a port.");
            local.Host = host;
            if (!local.Uri.IsLoopback) throw new InvalidOperationException("Local development requires loopback.");
        }
        if (overridePort) local.Port = number;
        return SessionUrl(local.Uri.GetLeftPart(UriPartial.Authority));
    }
#endif
    // Local launch overrides select a server, not a new guest profile.
    internal static string ProfileOrigin(string endpoint)
    {
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        return endpoint;
#else
        var origin = new Uri(endpoint);
        if (!origin.IsLoopback || origin.Scheme != Uri.UriSchemeHttp) return endpoint;
        return SessionUrl(LoadUrl(true));
#endif
    }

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
        // The local development server may listen on IPv4 only. Keep explicit IPs and TLS names intact.
        if (uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp && uri.HostNameType == UriHostNameType.Dns)
            uri = new UriBuilder(uri) { Host = System.Net.IPAddress.Loopback.ToString() }.Uri;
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
