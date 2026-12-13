using UnityEngine;
using UnityEngine.UI;

/// <summary>게임 배경 밖의 검은 여백에서 하위 UI의 표시와 터치를 함께 제한함</summary>
public sealed class ContentFrameMask : RectMask2D
{
    private RectTransform rootRect;
    private CanvasScaler rootScaler;

    /// <summary>캔버스 계층이 바뀌면 마스크의 기준 좌표계를 갱신하도록 준비함</summary>
    protected override void OnCanvasHierarchyChanged()
    {
        // 다음 영역 계산에서 새 루트 캔버스와 배율 설정을 함께 조회하도록 참조를 초기화함
        rootRect = null;
        base.OnCanvasHierarchyChanged();
    }

    /// <summary>다른 부모로 이동한 마스크의 클리핑 기준을 재설정함</summary>
    protected override void OnTransformParentChanged()
    {
        // 이전 부모의 좌표계를 버린 뒤 RectMask2D의 부모 변경 처리를 실행함
        rootRect = null;
        base.OnTransformParentChanged();
    }

    /// <summary>중앙 배경의 경계에 맞춰 자식 UI가 보이는 범위를 제한함</summary>
    public override void PerformClipping()
    {
        if (TryGetContentRect(out Rect content))
        {
            // Match the centered artwork without moving the mask object or its children.
            // 마스크와 배경의 네 변 사이 거리를 왼쪽, 아래, 오른쪽, 위 순서로 계산함
            Rect bounds = canvasRect;
            Vector4 contentPadding = new Vector4(
                content.xMin - bounds.xMin,
                content.yMin - bounds.yMin,
                bounds.xMax - content.xMax,
                bounds.yMax - content.yMax);
            // 자식의 위치는 유지하고 경계가 달라질 때만 마스크 여백을 변경함
            if (padding != contentPadding)
            {
                padding = contentPadding;
            }
        }

        base.PerformClipping();
    }

    /// <summary>터치 지점이 마스크로 잘리지 않은 게임 영역 안에 있는지 판정함</summary>
    public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        // 마스크가 꺼졌거나 영역을 계산할 수 없는 경우 이 필터에서는 입력을 허용함
        if (!isActiveAndEnabled || !TryGetContentRect(out Rect content))
        {
            return true;
        }

        // 표시 범위와 같은 좌표계로 터치 지점을 변환해 검은 여백의 입력을 차단함
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rootRect, screenPoint, eventCamera, out Vector2 point) && content.Contains(point);
    }

    /// <summary>루트 캔버스의 로컬 좌표로 게임 배경이 차지하는 사각형을 계산함</summary>
    private bool TryGetContentRect(out Rect content)
    {
        // 첫 계산과 계층 변경 직후에만 루트 캔버스의 구성 요소를 조회함
        if (rootRect == null)
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            rootRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;
            rootScaler = rootCanvas != null ? rootCanvas.GetComponent<CanvasScaler>() : null;
        }

        if (rootRect == null)
        {
            content = default;
            return false;
        }

        // 기본 범위는 캔버스 전체이며 Expand 모드에서만 기준 해상도를 넘는 여백을 제외함
        content = rootRect.rect;
        if (rootScaler != null && rootScaler.isActiveAndEnabled &&
            rootScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
            rootScaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
        {
            // 가로와 세로를 따로 제한한 뒤 줄어든 영역을 중앙에 정렬함
            Vector2 size = Vector2.Min(content.size, rootScaler.referenceResolution);
            content = new Rect(content.center - size * 0.5f, size);
        }

        return true;
    }
}
