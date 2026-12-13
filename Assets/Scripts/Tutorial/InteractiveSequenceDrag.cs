using UnityEngine;

/// <summary>
/// 지정한 오브젝트의 유효한 드래그 완료를 기다리며 화살표와 입력 대상의 표시 계층을 임시로 조정함.
/// 단계가 끝나면 드래그 대상과 판정 대상의 부모·형제 순서, 오버레이 UI를 모두 복구함.
/// </summary>
public class InteractiveSequenceDrag : InteractiveSequenceBase
{
    [Header("화살표 강조 ON/OFF")]
    [SerializeField] private bool highlightArrowOnOff;
    [SerializeField] private ArrowDirection arrowDirection;

    [Header("클릭/드래그 대상-입력")]
    [SerializeField] private GameObject dragObj;

    private DragRuntimeState runtime;

    /// <summary>
    /// 드래그 판정 컴포넌트와 공용 UI를 준비하고 현재 설정에 맞는 입력 계층을 구성함.
    /// </summary>
    public override void Enter()
    {
        // 1. 재실행 시 이전 참조를 비우고 드래그 대상 설정을 검사함.
        runtime = default;
        if (!TryResolveDragTarget())
        {
            return;
        }

        // 2. TutorialContext에서 공용 오버레이와 Canvas 참조를 가져옴.
        ResolveSharedReferences();

        // 3. 이전 드래그 완료 상태를 초기화하고 대상 오브젝트의 원래 계층을 저장함.
        runtime.DragHandler.SetObjectDragged(false);
        runtime.DragObjectHierarchy.Capture(dragObj.transform);

        // 4. 화살표 사용 여부에 따라 판정 대상을 오버레이 또는 UI Canvas 아래에 배치함.
        if (highlightArrowOnOff)
        {
            TutorialArrow arrow = SetupArrowHighlight();
            if (arrow == null)
            {
                return;
            }

            // 입력 차단 패널 위로 드래그 오브젝트와 드롭 대상을 함께 옮긴 뒤 화살표를 표시함
            dragObj.transform.SetParent(runtime.ArrowLayer.transform, true);
            runtime.DragHandler.SetTargetParent(runtime.ArrowLayer.transform);
            arrow.Show(dragObj.transform as RectTransform, arrowDirection);
            return;
        }

        if (runtime.UiCanvas == null)
        {
            Debug.LogError($"[InteractiveSequenceDrag] {gameObject.name}: UI Canvas를 찾을 수 없습니다.");
            return;
        }

        // 강조를 생략한 단계에서는 드래그 오브젝트를 그대로 두고 드롭 대상만 캔버스로 이동함
        runtime.DragHandler.SetTargetParent(runtime.UiCanvas.transform);
    }

    /// <summary>
    /// 유효한 드래그가 완료되면 다음 튜토리얼 시퀀스로 진행함.
    /// </summary>
    public override void Execute()
    {
        if (HasCompletedDrag())
        {
            // 씬 이동 없이 단계를 전환하도록 다음 씬을 None으로 지정함
            pipeline.SetSceneState(SceneState.None);
            pipeline.MoveToNextSequence();
        }
    }

    /// <summary>
    /// 드래그 상태, 대상 계층, 화살표와 입력 차단 패널을 시작 전 상태로 복구함.
    /// </summary>
    public override void Exit()
    {
        // 1. 드롭 판정을 위해 옮긴 타겟들과 완료 상태를 초기화함.
        if (runtime.DragHandler != null)
        {
            runtime.DragHandler.SetObjectDragged(false);
            runtime.DragHandler.ClearTargetConfiguration();
        }

        // 2. 오버레이로 옮긴 실제 드래그 오브젝트를 원래 부모와 형제 순서로 되돌림.
        runtime.DragObjectHierarchy.Restore();

        // 3. 이 단계가 사용한 강조 UI를 끔.
        if (runtime.ArrowLayer != null)
        {
            runtime.ArrowLayer.SetActive(false);
        }

        // 강조 중에 차단했던 배경 UI의 입력을 다시 허용함
        if (runtime.BlockPanel != null)
        {
            runtime.BlockPanel.SetActive(false);
        }

        // 4. 파괴되거나 비활성화될 수 있는 씬 참조를 다음 실행에 남기지 않도록 함.
        runtime = default;
    }

    /// <summary>
    /// 드래그 대상에 완료 상태를 기록할 InteractiveDragObj가 있는지 검사함.
    /// </summary>
    private bool TryResolveDragTarget()
    {
        // 드래그 대상 누락과 판정 컴포넌트 누락을 구분해 설정 오류를 보고함
        if (dragObj == null)
        {
            Debug.LogError($"[InteractiveSequenceDrag] {gameObject.name}의 dragObj가 설정되지 않았습니다.");
            return false;
        }

        // 입력 결과를 확인할 때 매번 컴포넌트를 검색하지 않도록 참조를 보관함
        runtime.DragHandler = dragObj.GetComponent<InteractiveDragObj>();
        if (runtime.DragHandler != null)
        {
            return true;
        }

        Debug.LogError($"[InteractiveSequenceDrag] {dragObj.name}에 InteractiveDragObj가 없습니다.");
        return false;
    }

    /// <summary>
    /// TutorialContext의 캐시를 우선 사용하고 이전 씬 구성은 태그 검색으로 지원함.
    /// </summary>
    private void ResolveSharedReferences()
    {
        // 현재 단계의 공용 캔버스와 오버레이를 각각 조회함
        runtime.Context = TutorialContext.Get(this);
        runtime.UiCanvas = runtime.Context != null ? runtime.Context.UiCanvas : null;
        runtime.Overlay = runtime.Context != null ? runtime.Context.TutorialOverlay : null;

        // 공유 참조가 없는 항목만 씬에서 태그로 검색함
        if (runtime.UiCanvas == null)
        {
            runtime.UiCanvas = FindObjectWithTag(Constants.Tag_UICanvas);
        }

        if (runtime.Overlay == null)
        {
            runtime.Overlay = FindObjectWithTag(Constants.Tag_TutorialOverlay);
        }
    }

    /// <summary>
    /// TutorialOverlay의 화살표와 차단 패널을 찾아 현재 단계의 강조 연출을 시작함.
    /// </summary>
    private TutorialArrow SetupArrowHighlight()
    {
        // 1. 공용 오버레이와 이름이 고정된 자식 오브젝트를 확인함.
        if (runtime.Overlay == null)
        {
            Debug.LogError($"[InteractiveSequenceDrag] {gameObject.name}: TutorialOverlay를 찾을 수 없습니다.");
            return null;
        }

        Transform arrowLayer = runtime.Overlay.transform.Find("ArrowImage");
        // 차단 패널은 오버레이에 지정된 BlockPanal 표기로 검색함
        Transform blockTransform = runtime.Overlay.transform.Find("BlockPanal");
        if (arrowLayer == null || blockTransform == null)
        {
            Debug.LogError($"[InteractiveSequenceDrag] {runtime.Overlay.name}: ArrowImage 또는 BlockPanal이 없습니다.");
            return null;
        }

        // 강조를 시작하기 전에는 화살표가 꺼져 있을 수 있어 비활성 자식도 포함함
        TutorialArrow arrow = arrowLayer.GetComponentInChildren<TutorialArrow>(true);
        if (arrow == null)
        {
            Debug.LogError("[InteractiveSequenceDrag] ArrowImage의 TutorialArrow가 없습니다.");
            return null;
        }

        // 단계 종료 시 비활성화할 두 오브젝트를 저장하고 배경 입력을 차단함
        runtime.ArrowLayer = arrowLayer.gameObject;
        runtime.BlockPanel = blockTransform.gameObject;
        runtime.BlockPanel.SetActive(true);
        runtime.ArrowLayer.SetActive(true);
        return arrow;
    }

    /// <summary>
    /// InteractiveDragObj가 기록한 실제 드래그 완료 여부를 반환함.
    /// </summary>
    private bool HasCompletedDrag()
    {
        // 판정 컴포넌트가 없거나 드래그를 다시 시도하는 동안에는 다음 단계로의 진행을 보류함
        return runtime.DragHandler != null && runtime.DragHandler.GetObjectDraged();
    }

    /// <summary>
    /// 태그가 비어 있는 경우에 검색함.
    /// </summary>
    private static GameObject FindObjectWithTag(string tag)
    {
        // 태그가 비어 있거나 공백뿐이면 검색을 생략하고 null을 반환함
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        try
        {
            // 유효한 태그로 활성 오브젝트를 검색함
            return GameObject.FindGameObjectWithTag(tag);
        }
        catch (UnityException)
        {
            // 등록되지 않은 태그의 예외도 검색 실패로 처리함
            return null;
        }
    }

    /// <summary>
    /// 실행 중 사용하는 씬 참조와 임시 UI 상태를 역할별로 묶은 값 형식 상태.
    /// </summary>
    private struct DragRuntimeState
    {
        public TutorialContext Context;
        public GameObject UiCanvas;
        public GameObject Overlay;
        public GameObject ArrowLayer;
        public GameObject BlockPanel;
        public InteractiveDragObj DragHandler;
        public TransformHierarchySnapshot DragObjectHierarchy;
    }

    /// <summary>
    /// 오버레이 아래로 이동한 실제 드래그 오브젝트를 원래 계층으로 되돌리기 위한 스냅샷.
    /// </summary>
    private struct TransformHierarchySnapshot
    {
        private Transform target;
        private Transform parent;
        private int siblingIndex;
        private bool captured;

        /// <summary>
        /// 대상과 현재 부모·형제 순서를 저장함.
        /// </summary>
        public void Capture(Transform targetTransform)
        {
            // 오버레이로 옮긴 뒤에도 기존 UI의 표시 순서를 되찾을 수 있도록 형제 인덱스를 기록함
            target = targetTransform;
            parent = targetTransform.parent;
            siblingIndex = targetTransform.GetSiblingIndex();
            captured = true;
        }

        /// <summary>
        /// 저장한 부모와 형제 순서를 대상에 다시 적용함.
        /// </summary>
        public void Restore()
        {
            // 계층 저장 전에 단계 진입이 중단되었거나 대상이 파괴되었다면 복원을 생략함
            if (!captured || target == null)
            {
                return;
            }

            // 월드 좌표를 유지하며 부모를 복구하고 현재 자식 수에 맞춰 형제 순서를 제한함
            target.SetParent(parent, true);
            if (parent != null)
            {
                target.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
            }

            captured = false;
        }
    }
}
