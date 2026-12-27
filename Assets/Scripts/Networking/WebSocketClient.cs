using System.Collections;
using System.Collections.Generic;
using NativeWebSocket;
using UnityEngine;



public class WebSocketClient : MonoBehaviour
{
    public event System.Action<DominoGame> OnGameReceived;
    
    private WebSocket ws;

    // Start is called before the first frame update
    async void Start()
    {
        

        var uri = ApiClient.SocketUri(ApiClient.ActiveUrl);
        if (ApiClient.LocalPort is int port && uri.Uri.IsLoopback) uri.Port = port;
        ws = new WebSocket(uri.ToString());
        Debug.Log(ws);
        ws.OnOpen += () => Debug.Log("WS connected");
        ws.OnError += (e) => Debug.LogError("WS error: " + e);
        ws.OnClose += (e) => Debug.Log("WS closed: " + e);

        ws.OnMessage += (bytes) =>
        {
            string json = System.Text.Encoding.UTF8.GetString(bytes);
            DominoGame game = JsonUtility.FromJson<DominoGame>(json);
            if (game == null) return;
            OnGameReceived?.Invoke(game);

        };

        await ws.Connect();


    }

#if !UNITY_WEBGL || UNITY_EDITOR
    void Update()
    {
        ws?.DispatchMessageQueue();
    }
#endif

    async void OnApplicationQuit()
    {
        if (ws != null)
            await ws.Close();
    }
}
