using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class DominoTileUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private Image tileImage;
    public TMP_Text debugLabel;
    [SerializeField] private Image highlightBorder;

    public int _left;
    public int _right;

    private RectTransform rect;
    private Canvas canvas;

    private Vector2 startPosition;

    private bool selected = false;
    public DominoTableView table;

    public void Setup(int left, int right, DominoSpriteDatabase skin)
    {
        _left = left;
        _right = right;

        if (skin != null)
        {
            Sprite sprite = skin.GetTileSprite(left, right) ?? skin.GetTileSprite(right, left);
            if (tileImage != null)
            {
                tileImage.sprite = sprite;
                tileImage.transform.localScale = Vector3.one;
            }
        }

        if (debugLabel != null)
            debugLabel.text = $"{left}|{right}";
    }

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        if (tileImage == null)
            tileImage = GetComponent<Image>();
    }

    public void setSelected(bool value)
    {
        selected = value;
        if (highlightBorder != null)
            highlightBorder.enabled = value;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (rect != null)
            startPosition = rect.anchoredPosition;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (rect != null && canvas != null)
            rect.anchoredPosition += eventData.delta / canvas.scaleFactor;

        if (table != null)
        {
            Domino tile = new Domino(_left, _right);
            table.HandleTileDragging(eventData.position, tile);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        ReturnToHand();
        if (table != null)
            table.HideDropHints();
    }

    public void ReturnToHand()
    {
        if (rect != null)
            rect.anchoredPosition = startPosition;
    }
}