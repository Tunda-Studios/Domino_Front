using UnityEngine;

public class FixedViewCamera : MonoBehaviour
{
    public float referenceWidth = 1920f;
    public float referenceHeight = 1080f;

    private Camera cam;
    private int lastW, lastH;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        UpdateSize();
    }

    void Update()
    {
        if (Screen.width != lastW || Screen.height != lastH)
            UpdateSize();
    }

    void UpdateSize()
    {
        lastW = Screen.width;
        lastH = Screen.height;
        float targetAspect = referenceWidth / referenceHeight;
        float windowAspect = (float)Screen.width / Screen.height;

        float scale = targetAspect / windowAspect;

        cam.orthographicSize = referenceHeight / 200f * Mathf.Max(1f, scale);
    }
}
