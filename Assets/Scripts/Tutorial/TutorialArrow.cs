using UnityEngine;

public enum ArrowDirection
{
    Down = 0,
    Up = 1
}

[RequireComponent(typeof(UnityEngine.UI.Image), typeof(Animator))]
public sealed class TutorialArrow : MonoBehaviour
{
    private const float Gap = 24f;
    private static readonly int Blink = Animator.StringToHash("blinkArrow");

    [SerializeField] private Sprite downSprite;
    [SerializeField] private Sprite upSprite;

    private readonly Vector3[] corners = new Vector3[4];
    private UnityEngine.UI.Image arrowImage;
    private Animator animator;
    private RectTransform arrowRect;
    private RectTransform arrowParent;
    private RectTransform target;
    private Camera targetCamera;
    private Camera overlayCamera;
    private ArrowDirection direction;
    private Vector2 nativeSize;

    private void Awake()
    {
        arrowImage = GetComponent<UnityEngine.UI.Image>();
        animator = GetComponent<Animator>();
        arrowRect = arrowImage.rectTransform;
        arrowParent = (RectTransform)arrowRect.parent;
    }

    private void OnEnable()
    {
        Canvas.willRenderCanvases += PositionArrow;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= PositionArrow;
        target = null;
        arrowImage.sprite = null;
        arrowImage.enabled = false;
    }

    public void Show(RectTransform target, ArrowDirection direction)
    {
        this.target = target;
        this.direction = direction;
        arrowImage.sprite = direction == ArrowDirection.Up ? upSprite : downSprite;

        if (arrowImage.sprite != null && target != null)
        {
            targetCamera = GetCanvasCamera(target);
            overlayCamera = GetCanvasCamera(arrowRect);
            arrowImage.SetNativeSize();
            nativeSize = arrowRect.rect.size;
            animator.Play(Blink, 0, 0f);
        }

        PositionArrow();
    }

    private void PositionArrow()
    {
        if (arrowImage.sprite == null || target == null || !target.gameObject.activeInHierarchy)
        {
            arrowImage.enabled = false;
            return;
        }

        // Project the button corners into the overlay even if the UI uses a different camera.
        target.GetWorldCorners(corners);
        Vector2 minimum = Vector2.positiveInfinity;
        Vector2 maximum = Vector2.negativeInfinity;
        foreach (Vector3 corner in corners)
        {
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(targetCamera, corner);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(arrowParent, screenPoint, overlayCamera, out Vector2 localPoint);
            minimum = Vector2.Min(minimum, localPoint);
            maximum = Vector2.Max(maximum, localPoint);
        }

        Rect safeArea = Screen.safeArea;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(arrowParent, safeArea.min, overlayCamera, out Vector2 safeMin);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(arrowParent, safeArea.max, overlayCamera, out Vector2 safeMax);

        float visibleLeft = Mathf.Max(minimum.x, safeMin.x);
        float visibleRight = Mathf.Min(maximum.x, safeMax.x);
        if (visibleLeft >= visibleRight || maximum.y <= safeMin.y || minimum.y >= safeMax.y)
        {
            arrowImage.enabled = false;
            return;
        }

        bool belowTarget = direction == ArrowDirection.Up;
        float edge = belowTarget ? minimum.y : maximum.y;
        float space = belowTarget ? edge - safeMin.y : safeMax.y - edge;
        float gap = Mathf.Clamp(space - nativeSize.y, 0f, Gap);
        float scale = Mathf.Clamp01(Mathf.Min((space - gap) / nativeSize.y, (safeMax.x - safeMin.x) / nativeSize.x));
        Vector2 halfSize = nativeSize * (scale * 0.5f);
        float centerX = Mathf.Clamp((visibleLeft + visibleRight) * 0.5f, safeMin.x + halfSize.x, safeMax.x - halfSize.x);
        float offsetY = gap + halfSize.y;

        arrowRect.localScale = new Vector3(scale, scale, 1f);
        arrowRect.localPosition = new Vector3(centerX, edge + (belowTarget ? -offsetY : offsetY));
        arrowImage.enabled = scale > 0f;
    }

    private static Camera GetCanvasCamera(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>()?.rootCanvas;
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }
}
