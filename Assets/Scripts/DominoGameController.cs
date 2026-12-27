using UnityEngine;

public class DominoGameController : MonoBehaviour
{
    [Header("Refs")]
    public ApiClient apiClient;
    [SerializeField] private WebSocketClient webSocketClient;
    public DominoTableView tableView;

    public bool offlineMode = false;

    public static DominoGameController Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        var demo = tableView.GetComponent<DominoTableTest>();
        if (demo) demo.enabled = false;
        // The themed table owns its transport, including reconnects and offline play.
        if (webSocketClient) webSocketClient.enabled = false;
        tableView.enabled = false;
    }

    private void Start()
    {
        var canvas = tableView.GetComponentInParent<Canvas>();
        gameObject.AddComponent<LocalDominoTable>().Open((RectTransform)canvas.transform,
            offlineMode ? null : apiClient.BaseUrl);
    }
}
