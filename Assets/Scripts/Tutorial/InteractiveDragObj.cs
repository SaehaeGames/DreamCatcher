using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 튜토리얼에서 지정한 오브젝트의 드래그 성공 여부를 감지함.
/// 실제 이동과 먹이 배치는 기존 드래그 컴포넌트가 담당하고 이 클래스는 튜토리얼 완료 여부만 기록함.
/// </summary>
public class InteractiveDragObj : MonoBehaviour, IBeginDragHandler, IEndDragHandler
{
    [Header("드롭 판정 대상")]
    [SerializeField] private GameObject[] targets;

    private FeedDrag feedDrag;
    private FeatherDrag featherDrag;
    private TargetParentSnapshot[] targetSnapshots;
    private bool objectDraged;
    private bool isTargetConfigured;

    /// <summary>
    /// 먹이 드래그 컴포넌트가 있으면 실제 배치 완료 이벤트를 구독함.
    /// </summary>
    private void Awake()
    {
        // 먹이는 횃대 배치의 성공과 실패를 모두 전달받아 처리함
        feedDrag = GetComponent<FeedDrag>();
        if (feedDrag != null)
        {
            feedDrag.PlacementCompleted += OnFeedPlacementCompleted;
        }

        // 깃털은 장식 칸에 실제로 배치된 뒤 발생하는 이벤트를 사용함
        featherDrag = GetComponent<FeatherDrag>();
        if (featherDrag != null)
        {
            featherDrag.PlacementCompleted += OnFeatherPlacementCompleted;
        }
    }

    /// <summary>
    /// 첫 실행에서 이전 완료 상태가 남지 않도록 초기화함.
    /// </summary>
    private void Start()
    {
        // 첫 드래그가 성공할 때까지 시퀀스 진행을 보류함
        objectDraged = false;
    }

    /// <summary>
    /// 오브젝트 파괴 시 FeedDrag 이벤트 구독을 해제함.
    /// </summary>
    private void OnDestroy()
    {
        // Awake에서 구독한 컴포넌트가 남아 있는 경우에만 해당 연결을 해제함
        if (feedDrag != null)
        {
            feedDrag.PlacementCompleted -= OnFeedPlacementCompleted;
        }

        if (featherDrag != null)
        {
            featherDrag.PlacementCompleted -= OnFeatherPlacementCompleted;
        }
    }

    /// <summary>
    /// 새 드래그가 시작되면 이전 완료 상태를 지우고 튜토리얼 대상 설정 여부를 확인함.
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 1. 같은 오브젝트의 이전 드래그 결과를 초기화함.
        objectDraged = false;

        // 2. 시퀀스가 타겟을 준비하지 않았다면 경고 로그를 남김.
        if (!isTargetConfigured)
        {
            Debug.LogWarning($"[InteractiveDragObj] {gameObject.name}: 드래그 타겟이 준비되지 않았습니다.");
        }
    }

    /// <summary>
    /// 외부 시퀀스가 드래그 완료 상태를 설정함.
    /// </summary>
    public void SetObjectDragged(bool isDragged)
    {
        // 단계 진입과 종료 시 시퀀스가 false를 넘겨 이전 성공 기록을 초기화함
        objectDraged = isDragged;
    }

    /// <summary>
    /// 현재 드래그가 유효한 배치로 끝났는지 반환함.
    /// </summary>
    public bool GetObjectDraged()
    {
        // 시퀀스가 매 프레임 확인할 수 있도록 결과를 유지함
        return objectDraged;
    }

    /// <summary>
    /// 드롭 판정 대상들을 임시 부모 아래로 옮기고 원래 부모와 형제 순서를 저장함.
    /// </summary>
    public void SetTargetParent(Transform temporaryParent)
    {
        // 1. 이전 단계에서 남은 부모 변경이 있으면 먼저 복구함.
        RestoreTargets();

        // 2. 필수 설정을 검사하고 대상 수만큼 스냅샷 공간을 준비함.
        if (temporaryParent == null || targets == null || targets.Length == 0)
        {
            Debug.LogError($"[InteractiveDragObj] {gameObject.name}: 드래그 타겟 설정값이 없습니다.");
            isTargetConfigured = false;
            return;
        }

        // 대상 배열과 같은 인덱스에 복원 정보를 저장해 빈 항목이 있어도 대응 관계를 유지함
        targetSnapshots = new TargetParentSnapshot[targets.Length];
        int configuredTargetCount = 0;

        // 3. 각 대상의 원래 계층 정보를 저장한 뒤 입력 오버레이 아래로 옮김.
        for (int i = 0; i < targets.Length; i++)
        {
            GameObject target = targets[i];
            if (target == null)
            {
                continue;
            }

            // 부모가 바뀌어도 드롭 영역이 이동하지 않도록 월드 좌표를 유지함
            targetSnapshots[i].Capture(target.transform);
            target.transform.SetParent(temporaryParent, true);
            configuredTargetCount++;
        }

        // 실제로 이동한 대상이 하나 이상 있을 때만 설정 완료로 판정함
        isTargetConfigured = configuredTargetCount > 0;
    }

    /// <summary>
    /// 임시로 옮긴 드롭 판정 대상들을 원래 부모와 형제 순서로 되돌림.
    /// </summary>
    public void RestoreTargets()
    {
        if (targetSnapshots == null)
        {
            return;
        }

        // 1. 저장된 모든 대상의 계층을 복구함.
        for (int i = 0; i < targetSnapshots.Length; i++)
        {
            // 비어 있던 칸은 각 항목의 Restore에서 제외함
            targetSnapshots[i].Restore();
        }

        // 2. 복구한 스냅샷을 비워 다음 단계에서 이전 참조를 재사용하지 않게 함.
        targetSnapshots = null;
    }

    /// <summary>
    /// 대상 부모를 복구하고 현재 튜토리얼의 드래그 판정을 비활성화함.
    /// </summary>
    public void ClearTargetConfiguration()
    {
        RestoreTargets();
        // 단계가 끝나면 일반 제작에서 깃털을 놓을 수 있도록 배치 제한을 해제함
        isTargetConfigured = false;
    }

    /// <summary>
    /// 드래그가 끝난 위치 또는 FeedDrag의 실제 횃대 배치 결과로 성공 여부를 확정함.
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        // 먹이와 깃털은 각 배치 완료 이벤트에서 성공 여부를 기록함.
        if (feedDrag != null || featherDrag != null)
        {
            // 포인터 위치로 실제 배치 결과를 덮어쓰지 않도록 위치 검사를 생략함
            return;
        }

        // 일반 UI 드래그는 포인터가 대상 또는 그 자식 계층 위에서 끝났는지 검사함.
        // 실패 후 다시 시도할 수 있도록 임시 부모는 시퀀스 Exit까지 유지함.
        GameObject droppedObject = eventData != null
            ? eventData.pointerCurrentRaycast.gameObject
            : null;
        // 드래그를 끝낸 위치에 입력을 받은 오브젝트가 없으면 실패로 처리함
        objectDraged = IsDroppedOnAnyTarget(droppedObject);

        if (targets == null || targets.Length == 0)
        {
            Debug.LogError($"[InteractiveDragObj] {gameObject.name}: 드롭 판정 대상이 없습니다.");
        }
    }

    /// <summary>
    /// FeedDrag가 실제 횃대 배치를 끝냈을 때 전달한 결과를 튜토리얼 완료 상태에 반영함.
    /// </summary>
    private void OnFeedPlacementCompleted(bool succeeded)
    {
        // 횃대에 닿았더라도 실제로 먹이를 놓지 못했다면 실패로 기록함
        objectDraged = succeeded;
    }

    /// <summary>튜토리얼에서 지정한 장식 칸에 깃털을 놓을 수 있는지 판정함</summary>
    public bool CanPlaceFeatherOn(GameObject dropTarget, bool occupied)
    {
        // 대상 설정 전에는 일반 제작을 허용하고 설정 후에는 지정된 빈 칸만 허용함
        return !isTargetConfigured || (!occupied && IsDroppedOnAnyTarget(dropTarget));
    }

    /// <summary>깃털 배치 완료 이벤트가 현재 튜토리얼 단계에 해당하는지 기록함</summary>
    private void OnFeatherPlacementCompleted()
    {
        // 일반 제작 중에 발생한 배치 이벤트가 튜토리얼을 진행시키지 않도록 구분함
        objectDraged = isTargetConfigured;
    }

    /// <summary>
    /// 드롭된 오브젝트가 등록된 대상 중 하나와 같은 계층에 속하는지 검사함.
    /// </summary>
    private bool IsDroppedOnAnyTarget(GameObject droppedObject)
    {
        if (targets == null)
        {
            return false;
        }

        // 여러 칸 중 하나라도 대상과 일치하면 나머지 검사를 생략함
        for (int i = 0; i < targets.Length; i++)
        {
            if (IsTargetOrChild(droppedObject, targets[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 두 오브젝트가 동일하거나 서로 부모·자식 관계인지 확인함.
    /// </summary>
    private static bool IsTargetOrChild(GameObject droppedObject, GameObject target)
    {
        if (droppedObject == null || target == null)
        {
            return false;
        }

        // 입력을 받은 자식 UI와 그 상위의 판정 영역을 양방향으로 비교함
        Transform droppedTransform = droppedObject.transform;
        Transform targetTransform = target.transform;
        return droppedTransform == targetTransform
            || droppedTransform.IsChildOf(targetTransform)
            || targetTransform.IsChildOf(droppedTransform);
    }

    /// <summary>
    /// 오버레이 아래로 이동한 드롭 판정 대상의 원래 계층을 복구하기 위한 값 형식 스냅샷.
    /// </summary>
    private struct TargetParentSnapshot
    {
        private Transform target;
        private Transform parent;
        private int siblingIndex;
        private bool captured;

        /// <summary>
        /// 대상 Transform과 현재 부모·형제 순서를 저장함.
        /// </summary>
        public void Capture(Transform targetTransform)
        {
            // 다른 부모로 옮기면 형제 순서가 달라지므로 이동 전에 저장함
            target = targetTransform;
            parent = targetTransform.parent;
            siblingIndex = targetTransform.GetSiblingIndex();
            captured = true;
        }

        /// <summary>
        /// 저장된 대상의 부모와 형제 순서를 원래 값으로 복구함.
        /// </summary>
        public void Restore()
        {
            // 저장한 정보가 없거나 복원 전에 대상이 파괴된 경우는 제외함
            if (!captured || target == null)
            {
                return;
            }

            // 월드 좌표를 유지하며 현재 자식 수에 맞춰 형제 순서를 복원함
            target.SetParent(parent, true);
            if (parent != null)
            {
                target.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
            }

            captured = false;
        }
    }
}
