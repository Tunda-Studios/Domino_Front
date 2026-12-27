using UnityEngine;

public class DominoTableView : MonoBehaviour
{
    [Header("Anchors (set in Inspector)")]
    public RectTransform bottomHandAnchor;
    public RectTransform rightHandAnchor;
    public RectTransform topHandAnchor;
    public RectTransform leftHandAnchor;
    public RectTransform boardAnchor;

    [Header("Prefabs")]
    public GameObject dominoFacePrefab;
    public GameObject dominoBackPrefab;

    [Header("Default Skin")]
    public DominoSpriteDatabase defaultSkin;

    [Header("Glow Hints")]
    public RectTransform leftGlow;
    public RectTransform rightGlow;
    public float glowScaleMultiplier = 1.15f;

    [Header("Layout")]
    public float tileSpacing = 120f;

    [Header("Board Scaling")]
    public int shrinkStart = 5;
    public float minBoardScale = 0.6f;

    [Header("Board Layout")]
    public float rowSpacing = 1.2f;

    public int boardCenterIndex = -1;

    [Header("Pooling")]
    public DominoPool dominoPool;

    private void Start()
    {
        HideDropHints();
    }

    public void HideDropHints()
    {
        if (leftGlow != null)
            leftGlow.gameObject.SetActive(false);

        if (rightGlow != null)
            rightGlow.gameObject.SetActive(false);
    }

    public void HandleTileDragging(Vector2 screenPosition, Domino tile)
    {
        HideDropHints();
    }
}
