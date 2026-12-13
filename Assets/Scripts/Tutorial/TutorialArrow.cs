using UnityEngine;

/// <summary>대상 버튼을 가리키는 화살표 끝의 방향</summary>
public enum ArrowDirection
{
    Down = 0,
    Up = 1
}

/// <summary>튜토리얼과 퀘스트에서 대상 UI의 위치를 따라가는 공용 화살표</summary>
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

    /// <summary>화살표의 표시와 위치 계산에 필요한 구성 요소를 보관함</summary>
    private void Awake()
    {
        // 화살표의 최종 위치는 부모 오버레이의 로컬 좌표로 지정함
        arrowImage = GetComponent<UnityEngine.UI.Image>();
        animator = GetComponent<Animator>();
        arrowRect = arrowImage.rectTransform;
        arrowParent = (RectTransform)arrowRect.parent;
    }

    /// <summary>화살표가 활성화된 동안 캔버스 렌더 직전에 위치를 갱신함</summary>
    private void OnEnable()
    {
        // 레이아웃과 화면 크기 변경을 반영할 수 있도록 렌더 직전 이벤트에 등록함
        Canvas.willRenderCanvases += PositionArrow;
    }

    /// <summary>화살표 추적을 종료하고 이전 단계의 표시 상태를 초기화함</summary>
    private void OnDisable()
    {
        // 비활성 상태에서 위치 계산을 중단하고 다음 단계까지 남을 수 있는 그림을 제거함
        Canvas.willRenderCanvases -= PositionArrow;
        target = null;
        arrowImage.sprite = null;
        arrowImage.enabled = false;
    }

    /// <summary>새로 가리킬 대상과 방향을 지정하고 깜박임을 처음부터 재생함</summary>
    public void Show(RectTransform target, ArrowDirection direction)
    {
        // 같은 화살표 오브젝트를 공유하므로 단계마다 방향에 맞는 그림으로 교체함
        this.target = target;
        this.direction = direction;
        arrowImage.sprite = direction == ArrowDirection.Up ? upSprite : downSprite;

        if (arrowImage.sprite != null && target != null)
        {
            // 대상과 화살표가 서로 다른 캔버스에 있을 수 있어 변환용 카메라를 각각 구함
            targetCamera = GetCanvasCamera(target);
            overlayCamera = GetCanvasCamera(arrowRect);
            // 이전 단계에서 축소한 비율이 다음 단계의 크기 계산에 누적되지 않도록 원본 크기를 기록함
            arrowImage.SetNativeSize();
            nativeSize = arrowRect.rect.size;
            animator.Play(Blink, 0, 0f);
        }

        PositionArrow();
    }

    /// <summary>대상의 보이는 부분을 기준으로 안전 영역 안에서 화살표의 위치와 크기를 계산함</summary>
    private void PositionArrow()
    {
        // 대상이 잠시 숨겨진 동안에도 추적은 유지하고 화살표 이미지만 비활성화함
        if (arrowImage.sprite == null || target == null || !target.gameObject.activeInHierarchy)
        {
            arrowImage.enabled = false;
            return;
        }

        // Project the button corners into the overlay even if the UI uses a different camera.
        // 대상의 네 모서리를 화면 좌표를 거쳐 오버레이 좌표로 변환하고 외곽 범위를 구함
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

        // 대상과 경계를 비교하기 위해 기기의 안전 영역도 같은 로컬 좌표로 변환함
        Rect safeArea = Screen.safeArea;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(arrowParent, safeArea.min, overlayCamera, out Vector2 safeMin);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(arrowParent, safeArea.max, overlayCamera, out Vector2 safeMax);

        // 안전 영역과 겹치는 가로 구간을 구하고 대상이 완전히 벗어나면 표시를 중단함
        float visibleLeft = Mathf.Max(minimum.x, safeMin.x);
        float visibleRight = Mathf.Min(maximum.x, safeMax.x);
        if (visibleLeft >= visibleRight || maximum.y <= safeMin.y || minimum.y >= safeMax.y)
        {
            arrowImage.enabled = false;
            return;
        }

        // 위쪽 화살표는 버튼 아래에, 아래쪽 화살표는 버튼 위에 배치함
        bool belowTarget = direction == ArrowDirection.Up;
        float edge = belowTarget ? minimum.y : maximum.y;
        float space = belowTarget ? edge - safeMin.y : safeMax.y - edge;
        // 세로 공간이 부족하면 간격부터 줄이고 남은 폭과 높이에 맞춰 원본 비율로 축소함
        float gap = Mathf.Clamp(space - nativeSize.y, 0f, Gap);
        float scale = Mathf.Clamp01(Mathf.Min((space - gap) / nativeSize.y, (safeMax.x - safeMin.x) / nativeSize.x));
        Vector2 halfSize = nativeSize * (scale * 0.5f);
        // 보이는 구간의 중앙을 기준으로 화살표 양 끝이 안전 영역 안에 오도록 보정함
        float centerX = Mathf.Clamp((visibleLeft + visibleRight) * 0.5f, safeMin.x + halfSize.x, safeMax.x - halfSize.x);
        float offsetY = gap + halfSize.y;

        arrowRect.localScale = new Vector3(scale, scale, 1f);
        arrowRect.localPosition = new Vector3(centerX, edge + (belowTarget ? -offsetY : offsetY));
        arrowImage.enabled = scale > 0f;
    }

    /// <summary>대상 캔버스의 화면 좌표 변환에 사용할 카메라를 반환함</summary>
    private static Camera GetCanvasCamera(RectTransform rect)
    {
        // 화면 오버레이에서는 카메라 없이 좌표를 변환하므로 null을 전달함
        Canvas canvas = rect.GetComponentInParent<Canvas>()?.rootCanvas;
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }
}
