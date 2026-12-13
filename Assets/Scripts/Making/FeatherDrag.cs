using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>깃털을 장식 칸에 배치하고 남은 수량을 갱신한 뒤 튜토리얼에 완료를 통지함</summary>
public class FeatherDrag : MonoBehaviour, IDragHandler, IEndDragHandler, IBeginDragHandler
{
    public int featherNum;
    private Vector3 mousePos;
    private Transform startParent;
    public Sprite[] beadsImg;
    private int itemcnt = 0;
    private InteractiveDragObj tutorialDrag;

    // 장식 칸에 이미지와 제작 데이터를 모두 반영한 뒤 보내는 완료 신호
    public event Action PlacementCompleted;

    // 매니저
    // 제작 중인 배치와 인벤토리 보유량을 각각 관리함
    private DCCheckManager DCManager;
    //public FeatherNumDataManager FNDManager;
    FeatherDataManager featherData;

    // 제작시작여부 판단
    // 제작 도중 씬을 이동할 때 확인창이 필요한지 판단하는 UI 관리자
    private MakingUIManager makingUiManager;

    /// <summary>깃털을 드래그할 때 필요한 제작 화면과 보유량 데이터에 연결함</summary>
    private void OnEnable()
    {
        // 제작 씬에서 배치를 기록할 관리자와 공용 인벤토리 데이터를 다시 조회함
        DCManager = GameObject.FindWithTag("CreateManager").gameObject.GetComponent<DCCheckManager>();
        featherData = GameManager.instance.featherDataManager;
        makingUiManager = GameObject.FindGameObjectWithTag("CreateManager").GetComponent<MakingUIManager>();
        // 튜토리얼에서 지정한 장식 칸을 확인할 때 쓸 InteractiveDragObj를 조회함
        tutorialDrag = GetComponent<InteractiveDragObj>();
        //FNDManager = GameObject.FindWithTag("GameManager").gameObject.GetComponent<FeatherNumDataManager>();
    }
    // Start is called before the first frame update
    /// <summary>최초 보유량을 읽고 드래그가 끝나면 돌아갈 목록 칸을 저장함</summary>
    void Start()
    {
        //transform.SetAsFirstSibling();
        FeatherCntReset();
        // 드래그를 시작하면 부모가 바뀌므로 원래 목록 칸을 미리 저장함
        startParent = transform.parent;
    }

    /// <summary>해당 깃털의 보유량을 다시 읽어 제작 중 사용할 수량을 갱신함</summary>
    public void FeatherCntReset()
    {
        //InventoryInfo_Data _inventoryinfo_data = GameManager.instance.inventoryinfo_data;   //플레이어의 인벤토리 정보를 가져옴    
        // 제작 중 임시로 줄였던 수량을 실제 보유량으로 복원함
        itemcnt = featherData.GetFeatherCount(this.featherNum); //깃털의 수를 가져옴
        //Debug.Log("featherNum("+this.featherNum+") : " + itemcnt + "-itemcnt(FeatherCntReset)");
    }

    // 깃털 드래그 시작
    /// <summary>선택한 깃털을 드래그 전용 오브젝트 아래로 이동함</summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        
        // 목록 칸에서 벗어나 움직일 수 있도록 표시 중인 깃털의 부모를 변경함
        transform.SetParent(GameObject.FindGameObjectWithTag("FeatherDrag").transform);
    }

    // 깃털 드래그 중
    /// <summary>드래그 중인 깃털이 포인터를 따라가도록 위치를 갱신함</summary>
    public void OnDrag(PointerEventData eventData)
    {
        // 화면 좌표를 월드 좌표로 변환하고 깊이는 5로 고정함
        mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 5f;
        gameObject.transform.position = mousePos;
    }

    // 깃털 드래그 끝
    /// <summary>깃털을 원위치로 복귀시키고 허용된 장식 칸에 놓았을 때만 배치를 반영함</summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        // 배치 결과와 관계없이 목록에 쓰는 원본 이미지는 원래 칸으로 복귀함
        transform.SetParent(startParent);
        transform.localPosition = Vector3.zero;
        // 포인터를 놓은 곳이 장식 칸인 경우에만 배치 가능 여부를 확인함
        GameObject dropTarget = eventData.pointerCurrentRaycast.gameObject;
        if (dropTarget != null && dropTarget.CompareTag("Deco"))
        {
            int slot = dropTarget.GetComponent<FeatherDrop>().decoNum;
            // 튜토리얼에서 대상을 지정한 경우에만 해당 칸이 맞는지와 비어 있는지 확인함
            if (tutorialDrag != null && !tutorialDrag.CanPlaceFeatherOn(dropTarget, DCManager.HasFeatherAt(slot)))
            {
                return;
            }

            // 제작 확정 전에는 화면에 표시할 수량만 줄이고 실제 인벤토리 차감은 보류함
            itemcnt--;
            // 남은 깃털이 없으면 목록 칸 전체를 숨기고 한 개만 남으면 수량만 숨김 처리함
            if (itemcnt < 1)
            {
                this.transform.parent.gameObject.SetActive(false);
            }
            else if (itemcnt == 1)
            {
                startParent.transform.GetChild(0).gameObject.SetActive(false);
            }
            else if (itemcnt > 1)
            {
                Debug.Log(startParent.gameObject); //HighlightPref
                Debug.Log(startParent.transform.GetChild(0).gameObject); //Arrow
                startParent.transform.GetChild(0).gameObject.GetComponent<Text>().text = "X" + itemcnt;
            }
            // 제작 시작 알림
            // 다른 씬으로 이동할 때 확인창을 열도록 깃털 배치를 시작한 것으로 기록함
            makingUiManager.StartMakingFeather();

            // 깃털 데이터 저장
            // 다음 배치 판정과 완성품 생성에 사용할 깃털 번호를 기록함
            DCManager.UpdateFeather(slot, featherNum);
            // 해당장식 깃털 변경
            GameObject.FindGameObjectWithTag("AudioManager").GetComponent<EffectChange>().PlayEffect_MakingOrFeather();   //제작, 선긋기 효과음
            eventData.pointerCurrentRaycast.gameObject.transform.GetChild(3).GetComponent<Image>().sprite = this.gameObject.GetComponent<Image>().sprite;
            eventData.pointerCurrentRaycast.gameObject.transform.GetChild(3).gameObject.SetActive(true);
            // 장식 칸의 구슬 두 개에 현재 실 색상에 맞는 이미지를 적용함
            eventData.pointerCurrentRaycast.gameObject.transform.GetChild(1).gameObject.GetComponent<Image>().sprite = beadsImg[MakingUIManager.colorNumber];
            eventData.pointerCurrentRaycast.gameObject.transform.GetChild(2).gameObject.GetComponent<Image>().sprite = beadsImg[MakingUIManager.colorNumber];

            Debug.Log("FeatherCntReset item : " + itemcnt);
            // 튜토리얼이 실제 배치 결과로 진행 여부를 판단하도록 완료 이벤트를 전달함
            PlacementCompleted?.Invoke();
        }
    }
}
