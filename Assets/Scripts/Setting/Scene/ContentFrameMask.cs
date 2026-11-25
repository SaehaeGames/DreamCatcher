using UnityEngine;
using UnityEngine.UI;

public sealed class ContentFrameMask : RectMask2D
{
    private RectTransform rootRect;
    private CanvasScaler rootScaler;

    protected override void OnCanvasHierarchyChanged()
    {
        rootRect = null;
        base.OnCanvasHierarchyChanged();
    }

    protected override void OnTransformParentChanged()
    {
        rootRect = null;
        base.OnTransformParentChanged();
    }

    public override void PerformClipping()
    {
        if (TryGetContentRect(out Rect content))
        {
            // Match the centered artwork without moving the mask object or its children.
            Rect bounds = canvasRect;
            Vector4 contentPadding = new Vector4(
                content.xMin - bounds.xMin,
                content.yMin - bounds.yMin,
                bounds.xMax - content.xMax,
                bounds.yMax - content.yMax);
            if (padding != contentPadding)
            {
                padding = contentPadding;
            }
        }

        base.PerformClipping();
    }

    public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!isActiveAndEnabled || !TryGetContentRect(out Rect content))
        {
            return true;
        }

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rootRect, screenPoint, eventCamera, out Vector2 point) && content.Contains(point);
    }

    private bool TryGetContentRect(out Rect content)
    {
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

        content = rootRect.rect;
        if (rootScaler != null && rootScaler.isActiveAndEnabled &&
            rootScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
            rootScaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
        {
            Vector2 size = Vector2.Min(content.size, rootScaler.referenceResolution);
            content = new Rect(content.center - size * 0.5f, size);
        }

        return true;
    }
}
