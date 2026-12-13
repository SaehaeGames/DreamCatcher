using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>편지 위의 얼룩 한 개를 브러시 경로에 따라 지우고 진행률과 완료 여부를 관리함</summary>
public class StainEraser : MonoBehaviour
{
    [Header("얼룩")]
    [SerializeField] private Image stainImage;
    [SerializeField] private string stainSpritePath;

    [Header("지우개 설정")]
    [SerializeField, Min(1)]
    private int brushRadiusPixels = 60;

    [SerializeField, Range(0f, 1f)]
    private float eraseThreshold = 0.7f;

    // 얼룩이 설정 비율만큼 지워졌을 때 호출
    public event Action OnErased;

    private Texture2D eraseTexture;
    private Sprite runtimeSprite;
    private Color32[] pixels;

    private int originalPixelCount;
    private int remainingPixelCount;

    private bool isErased;
    private bool hasPreviousPosition;
    private Vector2 previousPosition;

    private bool canErase = false;

    /// <summary>원본의 불투명 또는 반투명 픽셀 중 지금까지 지운 픽셀의 비율</summary>
    public float ErasedRatio { get; private set; }

    /// <summary>얼룩이 처음 활성화될 때 원본 이미지를 준비하고 픽셀을 읽을 수 있는지 확인함</summary>
    private void Awake()
    {
        if (stainImage == null)
            stainImage = GetComponent<Image>();

        // 직접 연결된 스프라이트가 없을 때만 저장된 경로에서 원본을 로드함
        if (stainImage != null && stainImage.sprite == null && !string.IsNullOrEmpty(stainSpritePath))
            stainImage.sprite = Resources.Load<Sprite>(stainSpritePath);

        // 원본이 없거나 읽을 수 없으면 편집을 중단하고 빈 이미지가 남지 않도록 처리함
        if (stainImage == null || stainImage.sprite == null || !stainImage.sprite.texture.isReadable)
        {
            if (stainImage != null && stainImage.sprite == null)
                stainImage.enabled = false;

            Debug.LogError($"얼룩에 읽을 수 있는 Sprite가 필요합니다. ({stainSpritePath})", this);
            enabled = false;
        }
    }

    /// <summary>원본을 보존하면서 얼룩 영역의 픽셀을 편집할 수 있는 스프라이트를 생성함</summary>
    private void CreateEditableSprite()
    {
        // 텍스처 일부만 사용하는 스프라이트도 해당 영역의 크기에 맞춰 복사함
        Sprite sourceSprite = stainImage.sprite;
        Texture2D sourceTexture = sourceSprite.texture;
        Rect textureRect = sourceSprite.textureRect;

        int width = Mathf.RoundToInt(textureRect.width);
        int height = Mathf.RoundToInt(textureRect.height);

        // 원본에 영향을 주지 않고 알파 값을 바꿀 수 있도록 별도의 RGBA 텍스처를 생성함
        eraseTexture = new Texture2D(
            width,
            height,
            TextureFormat.RGBA32,
            false
        );

        eraseTexture.filterMode = FilterMode.Bilinear;
        eraseTexture.wrapMode = TextureWrapMode.Clamp;

        Color32[] sourcePixels = sourceTexture.GetPixels32();

        int startX = Mathf.RoundToInt(textureRect.x);
        int startY = Mathf.RoundToInt(textureRect.y);

        // 텍스처 전체를 쓰는 경우 GetPixels32가 반환한 복사본을 그대로 사용함
        if (width == sourceTexture.width && height == sourceTexture.height)
        {
            pixels = sourcePixels;
        }
        else
        {
            // 텍스처 일부만 쓰는 경우 원본의 행 너비와 시작 좌표를 기준으로 한 줄씩 복사함
            pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                Array.Copy(sourcePixels, (startY + y) * sourceTexture.width + startX, pixels, y * width, width);
        }

        // 원래 투명했던 여백을 제외한 픽셀 수를 진행률 계산의 기준으로 사용함
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > 0)
                originalPixelCount++;
        }

        remainingPixelCount = originalPixelCount;

        eraseTexture.SetPixels32(pixels);
        eraseTexture.Apply(false, false);

        // 교체 전후 배치를 유지하기 위해 피벗은 상대 좌표로 변환하고 원본의 단위당 픽셀 수를 사용함
        runtimeSprite = Sprite.Create(
            eraseTexture,
            new Rect(0, 0, width, height),
            sourceSprite.pivot / sourceSprite.rect.size,
            sourceSprite.pixelsPerUnit
        );

        stainImage.sprite = runtimeSprite;
    }

    /// <summary>화면 입력을 얼룩의 픽셀 좌표로 변환하고 직전 위치부터 현재 위치까지 지우기를 적용함</summary>
    public void EraseAtScreenPosition(
        Vector2 screenPosition,
        Camera eventCamera)
    {
        // 도구를 사용할 수 없거나 지우기가 끝난 얼룩은 처리 대상에서 제외함
        if (!canErase || isErased || !isActiveAndEnabled)
            return;

        RectTransform rectTransform = stainImage.rectTransform;

        // 이벤트 카메라를 기준으로 입력 위치를 얼룩의 로컬 좌표로 변환함
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform,
            screenPosition,
            eventCamera,
            out Vector2 localPosition))
        {
            return;
        }

        Rect rect = rectTransform.rect;

        // 얼룩 영역 안의 좌표가 0부터 1 사이에 오도록 왼쪽 아래를 기준으로 정규화함
        float u = (localPosition.x - rect.xMin) / rect.width;
        float v = (localPosition.y - rect.yMin) / rect.height;

        if (u < 0f || u > 1f || v < 0f || v > 1f)
        {
            // 영역 밖으로 나간 뒤 다시 들어올 때 이전 위치와 이어서 지우지 않도록 경로를 초기화함
            hasPreviousPosition = false;
            return;
        }

        // 터치가 이 얼룩의 사각형 안에 처음 들어왔을 때만 편집용 복사본을 생성함
        if (runtimeSprite == null)
            CreateEditableSprite();

        // 사각형 오른쪽과 위쪽 끝이 유효한 마지막 픽셀에 대응하도록 좌표를 계산함
        Vector2 currentPosition = new Vector2(
            u * (eraseTexture.width - 1),
            v * (eraseTexture.height - 1)
        );

        if (hasPreviousPosition)
        {
            float distance = Vector2.Distance(
                previousPosition,
                currentPosition
            );

            // 브러시 반경보다 촘촘하게 점을 찍어 빈틈을 방지
            // 브러시 반경의 절반을 기준으로 직전 입력과 현재 입력 사이의 보간 횟수를 계산함
            float spacing = Mathf.Max(1f, brushRadiusPixels * 0.5f);

            int steps = Mathf.Max(
                1,
                Mathf.CeilToInt(distance / spacing)
            );

            // 직전 위치를 제외하고 현재 위치까지 균등하게 나눈 지점마다 원형 브러시를 적용함
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;

                Vector2 point = Vector2.Lerp(
                    previousPosition,
                    currentPosition,
                    t
                );

                EraseCircle(
                    Mathf.RoundToInt(point.x),
                    Mathf.RoundToInt(point.y)
                );
            }
        }
        else
        {
            // 이어 그릴 위치가 없으면 현재 입력 지점 한 곳만 처리함
            EraseCircle(
                Mathf.RoundToInt(currentPosition.x),
                Mathf.RoundToInt(currentPosition.y)
            );
        }

        previousPosition = currentPosition;
        hasPreviousPosition = true;

        // 이번 입력으로 지운 픽셀을 한 번에 텍스처에 반영한 뒤 진행률을 확인함
        eraseTexture.SetPixels32(pixels);
        eraseTexture.Apply(false, false);

        CheckProgress();
    }

    /// <summary>브러시 원 안에 있는 픽셀을 투명하게 바꾸고 남은 픽셀 수를 갱신함</summary>
    private void EraseCircle(int centerX, int centerY)
    {
        // 제곱근 계산 없이 브러시 중심에서의 거리 제곱으로 원 내부를 판정함
        int radiusSquared = brushRadiusPixels * brushRadiusPixels;

        for (int y = -brushRadiusPixels; y <= brushRadiusPixels; y++)
        {
            for (int x = -brushRadiusPixels; x <= brushRadiusPixels; x++)
            {
                if (x * x + y * y > radiusSquared)
                    continue;

                int px = centerX + x;
                int py = centerY + y;

                // 브러시가 얼룩 가장자리에 걸치면 텍스처 범위를 벗어난 픽셀은 제외함
                if (px < 0 || px >= eraseTexture.width ||
                    py < 0 || py >= eraseTexture.height)
                    continue;

                int index = py * eraseTexture.width + px;

                // 이미 투명한 픽셀은 다시 계산하지 않는다.
                // 브러시가 겹치는 부분도 지운 픽셀 수에 한 번만 반영함
                if (pixels[index].a == 0)
                    continue;

                pixels[index].a = 0;
                remainingPixelCount--;
            }
        }
    }

    /// <summary>지운 픽셀의 비율이 기준에 도달하면 얼룩을 숨기고 완료 이벤트를 호출함</summary>
    private void CheckProgress()
    {
        // 처음부터 모든 픽셀이 투명하면 분모가 0이 되므로 계산을 생략함
        if (originalPixelCount <= 0)
            return;

        ErasedRatio =
            1f - (float)remainingPixelCount / originalPixelCount;

        // 완료 이벤트를 호출하기 전에 입력 경로를 끊고 해당 얼룩을 비활성화함
        if (ErasedRatio >= eraseThreshold)
        {
            isErased = true;
            hasPreviousPosition = false;

            stainImage.gameObject.SetActive(false);
            OnErased?.Invoke();
        }
    }

    /// <summary>도구의 사용 상태에 따라 이 얼룩에 대한 지우기 입력을 허용하거나 차단함</summary>
    public void SetCanErase(bool value)
    {
        canErase = value;

        // 지우개를 놓으면 다음 드래그는 새 입력으로 처리
        // 도구를 끄면 다음 입력에서 직전 좌표를 사용하지 않도록 표시함
        if (!value)
            hasPreviousPosition = false;
    }

    /// <summary>이 얼룩을 편집하기 위해 실행 중에 만든 리소스를 해제함</summary>
    private void OnDestroy()
    {
        // 여러 편지가 공유할 수 있는 원본은 유지하고 직접 생성한 스프라이트와 텍스처만 제거함
        if (runtimeSprite != null)
            Destroy(runtimeSprite);

        if (eraseTexture != null)
            Destroy(eraseTexture);
    }
}
