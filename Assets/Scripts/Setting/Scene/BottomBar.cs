using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>하단 메뉴의 배치와 선택 표시를 관리하고 허용된 탭의 씬 이동을 요청함</summary>
public class BottomBar : MonoBehaviour
{
    public GameObject[] Selects;
    public GameObject[] UnSelects;

    private GameSceneManager _gameSceneManager;
    private UnityAction[] navigationListeners;
    private bool[] navigationEnabled;
    private RectTransform barRect;
    private Canvas screenCanvas;
    private CanvasScaler screenScaler;
    private float bottomAnchoredY;

    private readonly SceneState[] sceneStates =
    {
        SceneState.Main,
        SceneState.Making,
        SceneState.CollectionDream,
        SceneState.Store
    };

    public enum SceneName
    {
        Main,
        Making,
        CollectionDream,
        Store
    }

    /// <summary>하단바의 기준 위치를 보관하고 메뉴별 클릭 동작을 준비함</summary>
    private void Awake()
    {
        // 아래쪽에 고정된 하단바만 안전 영역에 맞춰 보정하므로 초기 앵커와 위치를 확인함
        barRect = transform as RectTransform;
        if (barRect != null && barRect.anchorMin.y == 0f && barRect.anchorMax.y == 0f)
        {
            screenCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (screenCanvas != null)
            {
                screenScaler = screenCanvas.GetComponent<CanvasScaler>();
            }
            bottomAnchoredY = barRect.anchoredPosition.y;
        }

        // 버튼과 이동할 씬이 모두 있는 인덱스까지만 클릭을 처리함
        int menuCount = Mathf.Min(UnSelects.Length, sceneStates.Length);
        navigationListeners = new UnityAction[menuCount];
        navigationEnabled = new bool[menuCount];

        for (int i = 0; i < menuCount; i++)
        {
            // 클릭 시 각 버튼이 자신의 번호를 사용하도록 반복마다 별도 변수에 저장함
            int menu = i;
            navigationListeners[i] = () => ChangeScene(menu);
            navigationEnabled[i] = true;
        }
    }

    /// <summary>씬 전환 매니저를 연결하고 현재 씬에 맞춰 메뉴를 초기화함</summary>
    public void Start()
    {
        // 현재 탭을 선택 상태로 바꾸기 전에 메뉴의 이동 동작을 등록함
        _gameSceneManager = GameSceneManager.Instance;
        OnClickSetting();
        SetActiveCategory();
    }

    /// <summary>화면 크기와 안전 영역에 따라 하단바의 세로 위치를 보정함</summary>
    private void LateUpdate()
    {
        // 화면 픽셀을 기준으로 계산하므로 월드 공간 캔버스는 제외함
        if (screenCanvas == null || screenCanvas.renderMode == RenderMode.WorldSpace) return;

        // 캔버스 하단을 원점으로 삼아 기기 안전 영역까지의 거리를 계산함
        Rect canvasPixels = screenCanvas.pixelRect;
        float scale = screenCanvas.scaleFactor;
        float safeInset = Mathf.Max(0f, Screen.safeArea.yMin - canvasPixels.yMin);
        float contentInset = 0f;
        if (screenScaler != null &&
            screenScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
            screenScaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
        {
            // Expand adds equal margins above and below the centered artwork on tall screens.
            // 캔버스 높이에서 배율을 적용한 배경 높이를 빼고 절반을 하단 여백으로 사용함
            contentInset = (canvasPixels.height - screenScaler.referenceResolution.y * scale) * 0.5f;
        }

        // 보정량이 누적되지 않도록 두 여백 중 큰 값을 캔버스 단위로 바꿔 초기 위치에 더함
        Vector2 position = barRect.anchoredPosition;
        float targetY = bottomAnchoredY + Mathf.Max(contentInset, safeInset) / scale;
        if (Mathf.Approximately(position.y, targetY)) return;

        position.y = targetY;
        barRect.anchoredPosition = position;
    }

    /// <summary>선택한 메뉴의 이동 권한을 확인한 뒤 대응하는 씬으로 전환을 요청함</summary>
    private void ChangeScene(int menu)
    {
        // 튜토리얼이 이동을 막은 버튼은 다른 클릭 동작을 유지하고 씬 이동만 생략함
        if (!IsValidMenu(menu) || !navigationEnabled[menu]) return;

        // 초기화 시점에 매니저를 찾지 못한 경우 실제 클릭 시점에 다시 조회함
        if (_gameSceneManager == null)
        {
            _gameSceneManager = GameSceneManager.Instance;
        }

        if (_gameSceneManager != null)
        {
            _gameSceneManager.ChangeSceneState(sceneStates[menu]);
        }
    }

    /// <summary>모든 탭을 선택 전 상태로 초기화함</summary>
    public void ResetCategory()
    {
        // 이전에 선택했던 탭도 다시 누를 수 있도록 이동 버튼을 활성화하고 선택 표시를 해제함
        for (int i = 0; i < Selects.Length; i++)
        {
            UnSelects[i].gameObject.SetActive(true);
            Selects[i].gameObject.SetActive(false);
        }
    }

    /// <summary>현재 씬의 탭만 선택 상태로 표시함</summary>
    public void SetActiveCategory()
    {
        // 이전 탭의 선택 표시를 먼저 지워 두 탭이 동시에 선택되는 상황을 방지함
        ResetCategory();

        string sceneName = SceneManager.GetActiveScene().name;
        switch (sceneName)
        {
            case "Main":
                Selects[(int)SceneName.Main].SetActive(true);
                UnSelects[(int)SceneName.Main].SetActive(false);
                break;
            case "Making":
                Selects[(int)SceneName.Making].SetActive(true);
                UnSelects[(int)SceneName.Making].SetActive(false);
                break;
            case "Store":
                Selects[(int)SceneName.Store].SetActive(true);
                UnSelects[(int)SceneName.Store].SetActive(false);
                break;
            default:
                // 꿈 도감과 새 도감은 하단의 도감 탭 하나를 공유함
                Selects[(int)SceneName.CollectionDream].SetActive(true);
                UnSelects[(int)SceneName.CollectionDream].SetActive(false);
                break;
        }
    }

    /// <summary>씬 이동이 허용된 하단 메뉴에 클릭 리스너를 연결함</summary>
    public void OnClickSetting()
    {
        if (navigationListeners == null) return;

        // 메뉴를 다시 설정할 때도 튜토리얼에서 잠근 탭은 제외함
        for (int i = 0; i < navigationListeners.Length; i++)
        {
            if (navigationEnabled[i])
            {
                AddNavigationListener(i);
            }
        }
    }

    /// <summary>지정한 메뉴의 기본 씬 이동을 일시적으로 차단함</summary>
    public void onClickRemove(int menu)
    {
        if (!IsValidMenu(menu)) return;

        // 버튼에 등록된 튜토리얼 이벤트를 보존하고 이동 허용 상태만 변경함
        navigationEnabled[menu] = false;
    }

    /// <summary>잠가 둔 메뉴의 기본 씬 이동을 다시 허용함</summary>
    public void OnClickAdd(int menu)
    {
        if (!IsValidMenu(menu)) return;

        // 기존 리스너가 다음 클릭에서 이동을 처리하도록 차단 상태만 해제함
        navigationEnabled[menu] = true;
    }

    /// <summary>강조 대상이 속한 하단 메뉴를 찾아 인덱스를 반환함</summary>
    public bool TryGetMenuIndex(GameObject target, out int menu)
    {
        // 대상이 메뉴와 무관하거나 버튼 초기화 전이면 실패 값인 -1을 유지함
        menu = -1;
        if (target == null || navigationListeners == null) return false;

        for (int i = 0; i < navigationListeners.Length; i++)
        {
            if (UnSelects[i] == null) continue;

            // 버튼 자체와 그 안의 아이콘을 같은 메뉴로 판정함
            Transform menuTransform = UnSelects[i].transform;
            if (target == UnSelects[i] || target.transform.IsChildOf(menuTransform))
            {
                menu = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>메뉴 버튼에 씬 이동 리스너를 한 번만 등록함</summary>
    private void AddNavigationListener(int menu)
    {
        Button button = GetMenuButton(menu);
        if (button == null) return;

        // 다른 동작을 지우지 않도록 이 하단바가 만든 리스너만 교체함
        button.onClick.RemoveListener(navigationListeners[menu]);
        button.onClick.AddListener(navigationListeners[menu]);
    }

    /// <summary>메뉴 번호에 해당하는 이동 버튼을 조회함</summary>
    private Button GetMenuButton(int menu)
    {
        // 씬 이동은 선택 표시가 아닌 미선택 상태의 버튼에서 처리함
        if (!IsValidMenu(menu) || UnSelects[menu] == null) return null;
        return UnSelects[menu].GetComponent<Button>();
    }

    /// <summary>이동 동작이 준비된 메뉴 번호인지 판정함</summary>
    private bool IsValidMenu(int menu)
    {
        // 버튼 수와 목적지 수를 함께 반영한 리스너 배열을 기준으로 범위를 검사함
        return navigationListeners != null && menu >= 0 && menu < navigationListeners.Length;
    }

    /// <summary>하단바가 제거될 때 메뉴별 씬 이동 리스너를 해제함</summary>
    private void OnDestroy()
    {
        if (navigationListeners == null) return;

        // 씬 종료 중 버튼이 먼저 파괴될 수 있어 남아 있는 버튼만 정리함
        for (int i = 0; i < navigationListeners.Length; i++)
        {
            Button button = GetMenuButton(i);
            if (button != null)
            {
                button.onClick.RemoveListener(navigationListeners[i]);
            }
        }
    }
}
