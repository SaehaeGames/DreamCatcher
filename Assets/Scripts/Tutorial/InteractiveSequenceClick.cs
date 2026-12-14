using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어가 지정된 UI 버튼을 클릭할 때까지 기다리는 튜토리얼 시퀀스.
/// 원본 버튼을 튜토리얼 오버레이 위에서도 누를 수 있도록 임시 정렬하고,
/// 단계가 끝나면 버튼의 부모·좌표·입력 컴포넌트를 시작 전 상태로 되돌림.
/// </summary>
public class InteractiveSequenceClick : InteractiveSequenceBase
{
    [Header("화살표 강조 ON/OFF")]
    [SerializeField] private bool highlightArrowOnOff;
    [SerializeField] private bool doClickBtn;
    [SerializeField] private ArrowDirection arrowDirection;

    [Header("클릭/드래그 대상-입력")]
    [SerializeField] private GameObject clickBtn;

    [Header("그림자 패널 사용-입력")]
    [SerializeField] private bool panelChange;
    [SerializeField] private int panelChangeNum;
    [SerializeField] private GameObject shadowPanal;
    [SerializeField] private Sprite[] shadowImages;

    [Header("분리된 씬 이동/그림자 설정")]
    [SerializeField] private bool useExplicitSettings;
    [SerializeField] private bool changeSceneOnComplete;
    [SerializeField] private SceneState nextSceneState = SceneState.None;
    [SerializeField] private bool showShadowPanel;
    [SerializeField] private int shadowImageIndex = -1;

    private const int TutorialSortingOrder = 100;

    // 기존 Scene 데이터의 panelChangeNum 값을 SceneState로 해석하기 위한 호환용 매핑.
    private static readonly SceneState[] LegacySceneStates =
    {
        SceneState.Main,
        SceneState.Making,
        SceneState.CollectionDream,
        SceneState.Store
    };

    // 실행 중 상태를 역할별 객체로 묶어, 시퀀스 필드가 서로 어떤 목적으로 쓰이는지 정리함.
    // 값 형식으로 보관해 시퀀스 컴포넌트마다 보조 객체를 추가 할당하지 않음.
    private RuntimeReferences runtime;
    private ButtonTransformSnapshot buttonTransform;
    private ButtonInputOverride buttonInput;
    private OverlayRuntimeState overlay;

    private int suspendedBottomBarMenu = -1;

    /// <summary>
    /// 클릭 대상과 공용 UI 참조를 준비하고, 튜토리얼용 강조 연출을 시작함.
    /// </summary>
    public override void Enter()
    {
        // 1. 클릭 대상과 클릭 완료 상태를 전달할 InteractiveButton을 검사함.
        if (!TryPrepareClickTarget())
        {
            // 클릭을 감지할 수 없으면 버튼 배치와 입력 설정을 변경하기 전에 초기화를 중단함
            return;
        }

        // 2. 현재 씬의 공용 UI·관리자 참조를 준비하고 이전 클릭 상태를 초기화함.
        ResolveRuntimeReferences();
        InitializeStepState();

        // 3. 일반 버튼 이동보다 튜토리얼 완료 저장이 먼저 처리되도록 BottomBar 이동을 잠시 중단함.
        SuspendBottomBarNavigation();

        // 4. Inspector 설정에 맞는 화살표 강조와 그림자 패널을 구성함.
        SetupTutorialVisuals();
    }

    /// <summary>
    /// 클릭 대상에 붙은 InteractiveButton이 클릭을 기록하면 다음 튜토리얼 단계로 이동함.
    /// </summary>
    public override void Execute()
    {
        if (runtime.InteractiveButton != null && runtime.InteractiveButton.GetButtonClicked())
        {
            // 다음 단계로 넘어가기 전에 씬 이동 설정을 파이프라인에 전달함
            pipeline.SetSceneState(GetNextSceneState());
            pipeline.MoveToNextSequence();
        }
    }

    /// <summary>
    /// 시퀀스가 임시로 바꾼 BottomBar 리스너, 버튼 입력 계층, Transform, 강조 UI를 모두 복구함.
    /// 중간 종료나 오브젝트 비활성화 뒤에도 다음 실행이 이전 상태의 영향을 받지 않게 하는 정리함.
    /// </summary>
    public override void Exit()
    {
        // 1. 일반 메뉴 이동과 원본 버튼의 입력 컴포넌트 설정을 복구함.
        RestoreBottomBarNavigation();
        buttonInput.Restore();

        // 2. 오버레이 아래로 옮긴 버튼의 부모·순서·RectTransform을 원래 값으로 되돌림.
        buttonTransform.Restore(clickBtn);

        // 3. 화살표·차단 패널·동적으로 생성한 그림자 패널을 정리함.
        ClearTutorialVisuals();
    }

    /// <summary>
    /// 런타임에 생성된 버튼을 클릭 대상으로 설정함.
    /// Inspector에서 지정한 버튼이 있다면 런타임 설정으로 대체함.
    /// </summary>
    public void SetClickTarget(GameObject target)
    {
        clickBtn = target;
    }

    /// <summary>
    /// 클릭 대상과 클릭 기록 컴포넌트가 준비되어 있는지 검사함.
    /// </summary>
    private bool TryPrepareClickTarget()
    {
        // 클릭 대상이 없으면 컴포넌트를 조회하기 전에 설정이 누락된 시퀀스 이름을 기록함
        if (clickBtn == null)
        {
            Debug.LogError($"[InteractiveSequenceClick] {gameObject.name}의 clickBtn이 설정되지 않았습니다.");
            return false;
        }

        // InteractiveButton은 실제 Button.onClick을 튜토리얼 진행 상태로 전달하는 역할을 함.
        runtime.InteractiveButton = clickBtn.GetComponent<InteractiveButton>();
        if (runtime.InteractiveButton != null)
        {
            return true;
        }

        Debug.LogError($"[InteractiveSequenceClick] {clickBtn.name}에 InteractiveButton이 없습니다.");
        return false;
    }

    /// <summary>
    /// TutorialManager가 TutorialContext에서 공용 참조를 가져옴.
    /// Context가 없는 구성도 실행할 수 있도록 씬 검색은 호환용 보조로 남겨 둠.
    /// </summary>
    private void ResolveRuntimeReferences()
    {
        // 1. TutorialManager가 캐시한 Context에서 대사창과 UI Canvas를 우선 가져옴.
        runtime.Context = TutorialContext.Get(this);
        // 컨텍스트 자체가 없을 때만 씬에서 대사창을 직접 검색함
        runtime.ScriptBox = runtime.Context != null
            ? runtime.Context.ScriptBox
            : FindAnyObjectByType<ScriptBox>();

        // 컨텍스트가 있어도 UI 캔버스 참조가 비어 있으면 태그로 검색함
        runtime.UiCanvas = runtime.Context != null ? runtime.Context.UiCanvas : null;
        if (runtime.UiCanvas == null)
        {
            runtime.UiCanvas = FindObjectWithTag(Constants.Tag_UICanvas);
        }

        // 2. Context가 없는 이전 씬 구성은 안전한 태그 검색으로 BottomBar를 보완함.
        runtime.BottomBar = runtime.Context != null ? runtime.Context.BottomBar : null;
        if (runtime.BottomBar == null)
        {
            GameObject bottomBarObject = FindObjectWithTag(Constants.Tag_BottomBar);
            if (bottomBarObject != null)
            {
                runtime.BottomBar = bottomBarObject.GetComponent<BottomBar>();
            }
        }
    }

    /// <summary>
    /// 이전 대사창을 닫고, 버튼의 클릭 기록을 초기화함.
    /// </summary>
    private void InitializeStepState()
    {
        // 부모 아래 첫 번째 자식인 경우에만 이전 대사창을 비활성화함
        if (transform.GetSiblingIndex() == 0 && runtime.ScriptBox != null)
        {
            runtime.ScriptBox.ScriptBoxOnOff(false);
        }

        // 같은 버튼을 연속으로 사용하는 단계에서도 새 클릭을 기다리도록 초기화함
        runtime.InteractiveButton.SetButtonClicked(false);
    }

    /// <summary>
    /// 현재 단계 설정에 따라 화살표 강조와 그림자 패널을 각각 준비함.
    /// </summary>
    private void SetupTutorialVisuals()
    {
        // 1. 화살표 강조 단계는 오버레이 연출과 원본 버튼 입력 계층을 함께 준비함.
        if (highlightArrowOnOff)
        {
            TutorialArrow arrow = SetupArrowHighlight();
            // 화살표와 입력 차단 패널이 준비된 경우에만 대상 버튼을 강조함
            if (arrow != null)
            {
                SetClickButtonToOverlay();
                // 버튼 내부에 대상 그래픽이 있으면 그 경계를, 없으면 버튼의 경계를 화살표 기준으로 사용함
                var graphic = clickBtn.GetComponent<UnityEngine.UI.Button>().targetGraphic;
                RectTransform target = graphic != null && graphic.transform.IsChildOf(clickBtn.transform)
                    ? graphic.rectTransform
                    : clickBtn.transform as RectTransform;
                arrow.Show(target, arrowDirection);
            }
        }

        // 2. 그림자 패널은 화살표 설정과 독립적으로 필요한 단계에서만 생성함.
        if (ShouldShowShadowPanel())
        {
            SetupShadowPanel();
        }
    }

    /// <summary>
    /// TutorialOverlay의 화살표 레이어와 BlockPanal을 켬.
    /// BlockPanal은 강조 대상 이외의 UI가 튜토리얼 진행 중 눌리는 것을 막음.
    /// </summary>
    private TutorialArrow SetupArrowHighlight()
    {
        // 1. Context를 우선 사용하고 없으면 태그로 TutorialOverlay를 찾음.
        overlay.Root = runtime.Context != null ? runtime.Context.TutorialOverlay : null;
        if (overlay.Root == null)
        {
            overlay.Root = FindObjectWithTag(Constants.Tag_TutorialOverlay);
        }

        if (overlay.Root == null)
        {
            Debug.LogError($"[InteractiveSequenceClick] {gameObject.name}에서 TutorialOverlay를 찾을 수 없습니다.");
            return null;
        }

        // 2. 이름이 고정된 화살표와 입력 차단 패널을 확인함.
        Transform arrowLayer = overlay.Root.transform.Find("ArrowImage");
        Transform blockTransform = overlay.Root.transform.Find("BlockPanal");
        if (arrowLayer == null || blockTransform == null)
        {
            Debug.LogError($"[InteractiveSequenceClick] {overlay.Root.name}에 ArrowImage 또는 BlockPanal이 없습니다.");
            return null;
        }

        // 꺼져 있는 화살표까지 검색해 활성화 전에 구성 요소를 확인함
        TutorialArrow arrow = arrowLayer.GetComponentInChildren<TutorialArrow>(true);
        if (arrow == null)
        {
            Debug.LogError("[InteractiveSequenceClick] ArrowImage의 TutorialArrow가 없습니다.");
            return null;
        }

        // 필수 참조를 모두 확인한 뒤 화살표와 차단 패널을 함께 활성화함
        overlay.ArrowLayer = arrowLayer.gameObject;
        overlay.Block = blockTransform.gameObject;
        overlay.ArrowLayer.SetActive(true);
        overlay.Block.SetActive(true);
        return arrow;
    }

    /// <summary>
    /// 원본 버튼의 상태를 먼저 저장한 뒤 튜토리얼 오버레이 위에서 입력받을 수 있게 만듦.
    /// 하단 탭과 doClickBtn이 켜진 단계는 독립적인 Canvas 정렬로 원래 배치를 유지함.
    /// </summary>
    private void SetClickButtonToOverlay()
    {
        // 1. 종료 시 복구할 원본 계층과 UI 배치 값을 저장함.
        buttonTransform.Capture(clickBtn);

        // 2. 하단 탭과 마스크를 함께 올려서 강조 중에도 화면 경계에서 탭을 자름.
        if (suspendedBottomBarMenu >= 0)
        {
            ContentFrameMask mask = clickBtn.GetComponentInParent<ContentFrameMask>();
            // 상위 마스크가 없으면 버튼에만 정렬 순서와 입력 설정을 적용함
            buttonInput.Apply(mask != null ? mask.gameObject : clickBtn, TutorialSortingOrder);
            return;
        }

        // doClickBtn이 켜져 있으면 기존 부모를 유지한 채 정렬과 입력 설정을 변경함
        if (doClickBtn)
        {
            buttonInput.Apply(clickBtn, TutorialSortingOrder);
            return;
        }

        // 3. 일부 이전 단계는 오버레이의 자식으로 위치가 바뀌는 방식으로 되어 있어 기존 동작을 유지함.
        clickBtn.transform.SetParent(overlay.Root.transform, true);
    }

    /// <summary>
    /// BottomBar의 일반 씬 이동 리스너를 임시 제거함.
    /// Button.onClick이 Update보다 먼저 실행될 수 있으므로, 튜토리얼 완료 저장 전에 씬이 바뀔 수 있는 것을 방지하기 위함.
    /// </summary>
    private void SuspendBottomBarNavigation()
    {
        // 클릭 대상이 하단 탭이나 그 자식일 때만 해당 메뉴의 기본 동작을 제어함
        if (runtime.BottomBar == null || !runtime.BottomBar.TryGetMenuIndex(clickBtn, out int menu))
        {
            return;
        }

        // 종료 시 복구할 메뉴 번호를 보관하고 클릭 감지는 유지한 채 일반 씬 이동만 차단함
        suspendedBottomBarMenu = menu;
        runtime.BottomBar.onClickRemove(menu);
    }

    /// <summary>
    /// 시퀀스가 끝난 뒤 제거했던 BottomBar의 일반 씬 이동 리스너를 복구함.
    /// </summary>
    private void RestoreBottomBarNavigation()
    {
        // 하단바가 남아 있고 이동을 중단한 메뉴가 있을 때만 기본 씬 이동을 다시 허용함
        if (runtime.BottomBar != null && suspendedBottomBarMenu >= 0)
        {
            runtime.BottomBar.OnClickAdd(suspendedBottomBarMenu);
        }

        // 다음 단계에서 이전 메뉴를 다시 복구하지 않도록 미지정 상태로 초기화함
        suspendedBottomBarMenu = -1;
    }

    /// <summary>
    /// 선택된 그림자 이미지를 가진 패널을 UI Canvas 아래에 생성함.
    /// 인스턴스는 원본 프리팹을 수정하지 않으며 Exit에서 제거함.
    /// </summary>
    private void SetupShadowPanel()
    {
        // 1. 현재 설정 방식에서 사용할 이미지 인덱스와 필수 참조를 검사함.
        int imageIndex = GetShadowImageIndex();
        if (shadowPanal == null || runtime.UiCanvas == null || shadowImages == null
            || imageIndex < 0 || imageIndex >= shadowImages.Length)
        {
            Debug.LogError($"[InteractiveSequenceClick] {gameObject.name}의 그림자 패널 설정이 올바르지 않습니다.");
            return;
        }

        // 2. 원본 프리팹을 변경하지 않도록 UI Canvas 아래에 별도 인스턴스를 생성함.
        overlay.ShadowInstance = Instantiate(shadowPanal, runtime.UiCanvas.transform, false);
        Image shadowImage = overlay.ShadowInstance.GetComponent<Image>();
        if (shadowImage != null)
        {
            shadowImage.sprite = shadowImages[imageIndex];
            return;
        }

        // 3. Image가 없는 잘못된 인스턴스는 즉시 제거하여 빈 패널이 입력을 막지 않게 함.
        Debug.LogError("[InteractiveSequenceClick] 그림자 패널 프리팹에 Image가 없습니다.");
        Destroy(overlay.ShadowInstance);
        overlay.ShadowInstance = null;
    }

    /// <summary>
    /// 이 단계가 끝날 때 이동할 씬을 반환함.
    /// </summary>
    private SceneState GetNextSceneState()
    {
        // 씬 이동과 그림자를 따로 설정한 단계에서는 전환 여부와 목적지를 직접 확인함
        if (useExplicitSettings)
        {
            return changeSceneOnComplete ? nextSceneState : SceneState.None;
        }

        /// 기존 Scene 데이터는 panelChangeNum 배열 매핑으로 해석함.
        return panelChange && panelChangeNum >= 0 && panelChangeNum < LegacySceneStates.Length
            ? LegacySceneStates[panelChangeNum]
            : SceneState.None;
    }

    /// <summary>
    /// 그림자 패널 표시 여부를 확인함.
    /// </summary>
    private bool ShouldShowShadowPanel()
    {
        // 기존 설정에서는 panelChange 하나로 그림자 표시와 씬 이동을 함께 제어함
        return useExplicitSettings ? showShadowPanel : panelChange;
    }

    /// <summary>
    /// 그림자 이미지 인덱스를 반환함.
    /// </summary>
    private int GetShadowImageIndex()
    {
        // 기존 설정에서는 목적지 번호인 panelChangeNum을 그림자 번호로도 사용함
        return useExplicitSettings ? shadowImageIndex : panelChangeNum;
    }

    /// <summary>
    /// 화살표·차단 패널·동적 그림자 패널을 종료 상태로 되돌림.
    /// 기존 오버레이 오브젝트는 끄고, 이 시퀀스가 생성한 그림자 인스턴스만 파괴함.
    /// </summary>
    private void ClearTutorialVisuals()
    {
        // 1. 공용 화살표를 비활성화함.
        if (overlay.ArrowLayer != null)
        {
            overlay.ArrowLayer.SetActive(false);
        }

        // 2. 강조 대상 이외의 입력을 막던 BlockPanal을 끔.
        if (overlay.Block != null)
        {
            overlay.Block.SetActive(false);
        }

        // 3. 이 시퀀스가 직접 생성한 그림자 인스턴스만 파괴함.
        if (overlay.ShadowInstance != null)
        {
            Destroy(overlay.ShadowInstance);
        }

        // 다음 단계에서 이전 오버레이를 참조하지 않도록 저장한 참조를 초기화함
        overlay.Clear();
    }

    /// <summary>
    /// 태그가 비어 있거나 프로젝트에 등록되지 않은 경우에도 초기화 전체가 중단되지 않게 안전하게 검색함.
    /// </summary>
    private static GameObject FindObjectWithTag(string tag)
    {
        // 빈 태그를 Unity 검색 함수에 전달하지 않도록 사전에 검사함
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        try
        {
            return GameObject.FindGameObjectWithTag(tag);
        }
        catch (UnityException)
        {
            // 미등록 태그로 발생한 예외는 참조 누락으로 처리함
            return null;
        }
    }

    /// <summary>
    /// 씬에서 공유하는 참조를 한곳에 모은 실행 상태.
    /// Inspector 데이터가 아니므로 직렬화하지 않고 Enter마다 현재 씬 기준으로 다시 넣음.
    /// </summary>
    private struct RuntimeReferences
    {
        public TutorialContext Context;
        public ScriptBox ScriptBox;
        public GameObject UiCanvas;
        public BottomBar BottomBar;
        public InteractiveButton InteractiveButton;
    }

    /// <summary>
    /// 버튼을 오버레이 자식으로 옮기기 전에 저장하는 Transform 스냅샷.
    /// RectTransform의 앵커와 크기까지 저장해야 서로 다른 Canvas 아래로 이동해도 정확히 복원할 수 있음.
    /// </summary>
    private struct ButtonTransformSnapshot
    {
        private Transform parent;
        private int siblingIndex;
        private RectTransform rectTransform;
        private Vector2 anchorMin;
        private Vector2 anchorMax;
        private Vector2 pivot;
        private Vector2 anchoredPosition;
        private Vector2 sizeDelta;
        private Vector3 localScale;
        private Quaternion localRotation;
        private bool captured;

        /// <summary>
        /// 대상 버튼의 현재 부모 순서와 UI 배치 값을 한 번의 복구 단위로 저장함.
        /// </summary>
        public void Capture(GameObject target)
        {
            // 부모가 바뀌기 전에 형제 순서와 부모 기준 회전 및 배율을 저장함
            Transform targetTransform = target.transform;
            parent = targetTransform.parent;
            siblingIndex = targetTransform.GetSiblingIndex();
            rectTransform = targetTransform as RectTransform;
            localScale = targetTransform.localScale;
            localRotation = targetTransform.localRotation;
            captured = true;

            if (rectTransform == null)
            {
                return;
            }

            // 서로 다른 캔버스 사이를 이동해도 위치와 크기를 복구하도록 앵커와 피벗까지 저장함
            anchorMin = rectTransform.anchorMin;
            anchorMax = rectTransform.anchorMax;
            pivot = rectTransform.pivot;
            anchoredPosition = rectTransform.anchoredPosition;
            sizeDelta = rectTransform.sizeDelta;
        }

        /// <summary>
        /// 저장한 부모·순서·RectTransform 값을 대상 버튼에 다시 적용함.
        /// </summary>
        public void Restore(GameObject target)
        {
            // 강조를 적용하지 않았거나 대상이 이미 제거된 경우에는 복구를 생략함
            if (!captured || target == null)
            {
                return;
            }

            // 부모 기준으로 저장한 값을 적용하기 전에 원래 계층부터 복구함
            Transform targetTransform = target.transform;
            targetTransform.SetParent(parent, false);

            if (parent != null)
            {
                // 부모에 다시 붙인 뒤 유효한 범위로 보정하여 원래 UI 그리기 순서에 되돌림.
                targetTransform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
            }

            targetTransform.localScale = localScale;
            targetTransform.localRotation = localRotation;

            if (rectTransform != null)
            {
                // 버튼의 위치와 크기를 결정하는 기준인 앵커와 피벗을 먼저 복원함
                rectTransform.anchorMin = anchorMin;
                rectTransform.anchorMax = anchorMax;
                rectTransform.pivot = pivot;
                rectTransform.anchoredPosition = anchoredPosition;
                rectTransform.sizeDelta = sizeDelta;
            }

            captured = false;
        }
    }

    /// <summary>
    /// 원본 버튼을 오버레이보다 높은 정렬 순서에서 클릭 가능하게 만드는 임시 입력 상태.
    /// 기존 컴포넌트는 설정만 저장·복원하고, 이 시퀀스가 추가한 컴포넌트만 제거함.
    /// </summary>
    private struct ButtonInputOverride
    {
        private Canvas canvas;
        private GraphicRaycaster raycaster;
        private bool addedCanvas;
        private bool addedRaycaster;
        private bool originalOverrideSorting;
        private int originalSortingOrder;
        private bool originalCanvasEnabled;
        private bool originalRaycasterEnabled;

        /// <summary>
        /// 대상에 Canvas와 GraphicRaycaster가 없으면 임시로 추가하고, 있으면 기존 설정을 보관한 뒤 덮어씀.
        /// </summary>
        public void Apply(GameObject target, int sortingOrder)
        {
            // 기존 캔버스의 설정은 따로 기록하고 임시 캔버스만 종료 시 제거하도록 구분함
            canvas = target.GetComponent<Canvas>();
            addedCanvas = canvas == null;
            if (addedCanvas)
            {
                canvas = target.AddComponent<Canvas>();
            }
            else
            {
                originalCanvasEnabled = canvas.enabled;
                originalOverrideSorting = canvas.overrideSorting;
                originalSortingOrder = canvas.sortingOrder;
            }

            // 독립 캔버스에서도 버튼을 누를 수 있도록 GraphicRaycaster를 확보함
            raycaster = target.GetComponent<GraphicRaycaster>();
            addedRaycaster = raycaster == null;
            if (addedRaycaster)
            {
                raycaster = target.AddComponent<GraphicRaycaster>();
            }
            else
            {
                originalRaycasterEnabled = raycaster.enabled;
            }

            // 독립 Canvas가 오버레이보다 먼저 Raycast를 받도록 활성화하고 정렬 순서를 높임.
            canvas.enabled = true;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            raycaster.enabled = true;
        }

        /// <summary>
        /// 임시 컴포넌트는 제거하고 원래 존재하던 컴포넌트에는 저장해 둔 설정을 복구함.
        /// </summary>
        public void Restore()
        {
            // 캔버스에 의존하는 임시 레이캐스터를 먼저 제거함
            if (raycaster != null && addedRaycaster)
            {
                UnityEngine.Object.Destroy(raycaster);
            }

            if (canvas != null)
            {
                if (addedCanvas)
                {
                    UnityEngine.Object.Destroy(canvas);
                }
                else
                {
                    // 기존 캔버스에는 강조 직전의 활성 상태와 정렬 설정을 복원함
                    canvas.enabled = originalCanvasEnabled;
                    canvas.overrideSorting = originalOverrideSorting;
                    canvas.sortingOrder = originalSortingOrder;
                }
            }

            // 기존 레이캐스터가 원래 비활성 상태였다면 다시 입력을 받지 않도록 복원함
            if (raycaster != null && !addedRaycaster)
            {
                raycaster.enabled = originalRaycasterEnabled;
            }

            // 다음 강조 대상을 위해 임시 컴포넌트의 참조와 추가 여부를 초기화함
            canvas = null;
            raycaster = null;
            addedCanvas = false;
            addedRaycaster = false;
        }
    }

    /// <summary>
    /// 현재 시퀀스가 사용 중인 오버레이 오브젝트를 묶은 실행 상태.
    /// </summary>
    private struct OverlayRuntimeState
    {
        public GameObject Root;
        public GameObject ArrowLayer;
        public GameObject Block;
        public GameObject ShadowInstance;

        /// <summary>
        /// 파괴되거나 비활성화된 오브젝트 참조가 다음 실행에 남지 않도록 실행 상태를 비움.
        /// </summary>
        public void Clear()
        {
            // 공용 오브젝트의 수명은 유지하고 이 단계가 보관한 참조만 해제함
            Root = null;
            ArrowLayer = null;
            Block = null;
            ShadowInstance = null;
        }
    }
}
