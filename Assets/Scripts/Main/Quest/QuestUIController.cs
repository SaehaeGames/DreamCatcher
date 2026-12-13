using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>퀘스트 종류에 맞는 편지와 납품 목록을 표시하고 카론 아이템 입력을 처리함</summary>
public class QuestUIController : MonoBehaviour,
    IPointerDownHandler,
    IDragHandler,
    IPointerUpHandler
{
    //퀘스트 배경 이미지를 바꾸는 스크립트
    [Header("[Letter UI]")]
    public GameObject letters;

    [Header("[Quest UI]")]
    public GameObject wallPaper;    //배경 이미지 오브젝트
    // 첫 번째 자식부터 제목, 본문, 발신자 순으로 배치한 텍스트 영역
    public GameObject contentTexts;       //텍스트 오브젝트
    public GameObject questPanel;   //퀘스트 패널
    public GameObject deliveryView;     //납품 오브젝트
    public GameObject deliveryButton;
    public GameObject charonItemButton;
    public GameObject stains;
    public GameObject repeatQuestDreamCaterList;
    private StainEraser[] stainErasers;
    public GameObject magnifier;

    // 지우개 커서
    [Header("[Eraser Cursor]")]
    public RectTransform eraserCursor;
    // 손가락이 지우는 지점을 가리지 않도록 커서 표시에만 적용하는 화면 좌표 보정값
    public Vector2 cursorOffset = new Vector2(35f, 45f);

    // 투명 입력 영역
    // 포션 사용 중 터치와 드래그를 받는 투명 영역
    public GameObject eraserInputArea;

    [Space]
    [Header("[Quest Resource")]
    // 메인 퀘스트, 반복 퀘스트, 카론 편지 순으로 사용하는 편지지 배열
    public Sprite[] wallPapers;  //배경 이미지들(0: 흰식, 1: 노란색, 2: 검정색)
    public Sprite potion;
    public Sprite paperweight;
    public List<Sprite> threads;
    public List<Sprite> feathers;
    private Color deactiveItemColor = new Color(0f, 0f, 0f, 157f / 255f);
    private Color activeItemColor = Color.white;
    private Color itemUsingColor = new Color(100f / 255f, 100f / 255f, 100f / 255f, 1f);

    [Space]
    [Header("[Managers]")]
    public GameObject managers;
    private PlayerDataManager playerDataManager;
    private RepeatQuestDataManager repeatQuestDataManager;

    private bool isItemActive = false;
    private CharonItem charonItem = CharonItem.None;

    /// <summary>편지에 쓰일 얼룩과 반복 퀘스트 데이터를 찾고 지우개 입력을 초기화함</summary>
    private void Awake()
    {
        // 특정 편지를 열어야 나타나는 비활성 얼룩까지 검색 대상에 포함함
        stainErasers = stains.GetComponentsInChildren<StainEraser>(true);

        // 포션을 사용하기 전에는 편지 위에서 지우개가 터치를 가로채지 않도록 설정함
        eraserInputArea.SetActive(false);
        eraserCursor.gameObject.SetActive(false);
        repeatQuestDataManager = GameManager.instance.repeatQuestDataManager;
    }

    /// <summary>흰색 편지지에 메인 퀘스트를 표시하고 진행 단계에 맞춰 납품과 아이템 사용을 설정함</summary>
    public void OpenWhiteWallPaper()
    {
        managers.GetComponent<QuestManager>().SetCurrentQuestType(QuestType.MainQuest);

        //퀘스트 창을 흰색 편지지, 검정 글씨로 바꾸고 퀘스트 패널을 여는 함수
        // 다른 편지에서 사용한 납품 목록과 얼룩을 숨기고 본문을 표시함
        contentTexts.SetActive(true);   //메시지 오브젝트 활성화
        deliveryView.SetActive(false);  //납품 오브젝트 비활성화
        stains.SetActive(false);

        wallPaper.GetComponent<Image>().sprite = wallPapers[0]; //배경 이미지를 바꾼다

        int textCnt = contentTexts.transform.childCount;
        for (int i = 0; i < textCnt; i++)
        {
            contentTexts.transform.GetChild(i).gameObject.GetComponent<Text>().color = new Color(0, 0, 0);    //글씨 색을 바꾼다
        }

        // 흰 편지의 알림 해제 대상은 MainQuest이며 내용도 현재 메인 퀘스트 기준으로 갱신함
        questPanel.SetActive(true); //퀘스트창 열기
        letters.GetComponent<LetterUIController>().CloseNotice(QuestType.MainQuest);    //카론퀘스트 알림 끄기
        UpdateQuestContents();

        // 퀘스트 시작 전과 납품 완료 후에는 납품 버튼을 비활성화함
        QuestFlowState questFlowState = managers.GetComponent<QuestManager>().GetCurrentQuestFlowState();

        if (questFlowState == QuestFlowState.DeliveryCompleted
            || questFlowState == QuestFlowState.BeforeStart)
        {
            deliveryButton.SetActive(false);
        }
        else
        {
            deliveryButton.SetActive(true);
        }

        // 퀘스트별 특별 처리
        playerDataManager = GameManager.instance.playerDataManager;
        if (playerDataManager.GetCurrentMainQuestIndex() == 7)
        {
            // 얼룩이 있는 편지에는 포션을 표시하되 수령한 경우에만 사용을 허용함
            stains.SetActive(true);
            charonItemButton.SetActive(true);
            charonItemButton.GetComponent<Image>().sprite = potion;
            if (playerDataManager.HasReceiveCharonItem(CharonItem.Potion))
            {
                charonItem = CharonItem.Potion;
                charonItemButton.GetComponent<Image>().color = activeItemColor;
                charonItemButton.GetComponent<Button>().enabled = true;
            }
            else
            {
                charonItemButton.GetComponent<Image>().color = deactiveItemColor;
                charonItemButton.GetComponent<Button>().enabled = false;
            }
        }
        else if(playerDataManager.GetCurrentMainQuestIndex() == 15)
        {
            // 번역이 필요한 편지에서는 문진 수령 여부에 따라 버튼 색과 입력 상태를 설정함
            charonItemButton.SetActive(true);
            charonItemButton.GetComponent<Image>().sprite = paperweight;
            if (playerDataManager.HasReceiveCharonItem(CharonItem.Paperweight))
            {
                charonItem = CharonItem.Paperweight;
                charonItemButton.GetComponent<Image>().color = activeItemColor;
                charonItemButton.GetComponent<Button>().enabled = true;
            }
            else
            {
                charonItemButton.GetComponent<Image>().color = deactiveItemColor;
                charonItemButton.GetComponent<Button>().enabled = false;
            }
        }
        else
        {
            // 도구를 쓰지 않는 편지에서는 아이템 버튼 자체를 비활성화함
            charonItemButton.SetActive(false);
        }   
    }

    /// <summary>노란색 편지지에 반복 퀘스트의 첫 안내문 또는 납품 목록을 표시함</summary>
    public void OpenYellowWallPaper()
    {
        managers.GetComponent<QuestManager>().SetCurrentQuestType(QuestType.RepeatQuest);
        //퀘스트 창을 노란색 편지지, 검정 글씨로 바꾸고 퀘스트 패널을 여는 함수
        repeatQuestDataManager = GameManager.instance.repeatQuestDataManager;
        if (repeatQuestDataManager.GetHasReadFirstLetter())
        {
            // 퀘스트 생성
            // 이미 받은 의뢰는 다시 생성하지 않고 진행 중인 납품 목록을 유지함
            if (!repeatQuestDataManager.GetQuestInProgress())
            {
                // 새로운 반복 퀘스트 생성
                // 새 의뢰는 납품할 드림캐쳐를 먼저 정한 뒤 수락 처리함
                managers.GetComponent<QuestManager>()
                    .GenerateRepeatQuestDreamCatchers();

                // 반복 퀘스트 수락 처리
                managers.GetComponent<QuestManager>()
                    .AcceptRepeatQuest();
            }

            // 첫 편지를 읽은 뒤에는 본문을 숨기고 납품 목록과 버튼을 표시함
            contentTexts.SetActive(false);   //메시지 오브젝트 활성화
            deliveryView.SetActive(true);  //납품 오브젝트 비활성화
            deliveryButton.SetActive(true);
        }
        else
        {
            // 첫 안내문을 읽기 전에는 본문만 표시함
            contentTexts.SetActive(true);   //메시지 오브젝트 활성화
            deliveryView.SetActive(false);  //납품 오브젝트 비활성화
            deliveryButton.SetActive(false);
        }
        
        // 반복 퀘스트에서는 메인 퀘스트용 도구와 지우개 입력을 차단함
        charonItemButton.SetActive(false);
        stains.SetActive(false);
        eraserInputArea.SetActive(false);
        HideEraserCursor();

        wallPaper.GetComponent<Image>().sprite = wallPapers[1]; //배경 이미지를 바꾼다

        int textCnt = contentTexts.transform.childCount;
        for (int i = 0; i < textCnt; i++)
        {
            contentTexts.transform.GetChild(i).gameObject.GetComponent<Text>().color = new Color(0, 0, 0);    //글씨 색을 바꾼다
        }

        // 편지를 표시하고 반복 퀘스트 알림을 해제한 상태로 저장함
        questPanel.SetActive(true); //퀘스트창 열기
        UpdateQuestContents();
        letters.GetComponent<LetterUIController>().CloseNotice(QuestType.RepeatQuest);    //퀘스트 알림 끄기
        playerDataManager = GameManager.instance.playerDataManager;
        playerDataManager.Save(); // QuestNoice 저장용
    }

    /// <summary>검은색 편지지에 카론의 편지를 열고 알림을 해제함</summary>
    public void OpenBlackWallPaper()
    {
        //퀘스트 창을 검정색 편지지, 흰색 글씨로 바꾸고 퀘스트 패널을 여는 함수
        managers.GetComponent<QuestManager>().SetCurrentQuestType(QuestType.Charon);

        // 카론 편지에는 납품 목록과 얼룩이 없으므로 본문만 표시할 수 있게 전환함
        contentTexts.SetActive(true);   //메시지 오브젝트 활성화
        deliveryView.SetActive(false);  //납품 오브젝트 비활성화
        charonItemButton.SetActive(false);
        stains.SetActive(false);
        eraserInputArea.SetActive(false);
        HideEraserCursor();

        wallPaper.GetComponent<Image>().sprite = wallPapers[2]; //배경 이미지를 바꾼다

        int textCnt = contentTexts.transform.childCount;
        for (int i = 0; i < textCnt; i++)
        {
            contentTexts.transform.GetChild(i).gameObject.GetComponent<Text>().color = new Color(255, 255, 255);    //글씨 색을 바꾼다
        }

        questPanel.SetActive(true); //퀘스트창 열기

        UpdateQuestContents();

        // 납품 없이 읽는 편지이므로 납품 버튼을 숨기고 카론 알림만 해제함
        deliveryButton.SetActive(false); //납품 버튼 비활성화
        letters.GetComponent<LetterUIController>().CloseNotice(QuestType.Charon);    //카론퀘스트 알림 끄기
    }

    /// <summary>현재 편지의 종류와 읽기 상태에 맞춰 본문이나 납품 재료를 갱신함</summary>
    public void UpdateQuestContents()
    {
        QuestType questType = managers.GetComponent<QuestManager>().GetCurrentQuestType();
        if (questType == QuestType.MainQuest)
        {
            // 제목
            contentTexts.transform.GetChild(0).gameObject.GetComponent<Text>().text
                = managers.GetComponent<QuestManager>().GetCurrentMainQuestTitle();

            // 내용
            contentTexts.transform.GetChild(1).gameObject.GetComponent<Text>().text
                = managers.GetComponent<QuestManager>().GetCurrentMainQuestContents();

            // 보낸 사람
            contentTexts.transform.GetChild(2).gameObject.GetComponent<Text>().text
                = managers.GetComponent<QuestManager>().GetCurrentMainQuestFrom();
        }
        else if (questType == QuestType.RepeatQuest)
        {
            if(repeatQuestDataManager.GetHasReadFirstLetter())
            {
                // 첫 편지를 읽은 뒤에는 납품할 드림캐쳐 세 개의 재료를 각각 표시함
                for (int i = 0; i < 3; i++)
                {
                    RepeatQuestDreamCatcher dreamCatcher =
                        managers.GetComponent<QuestManager>().GetRepeatQuestDreamCatcher(i);

                    // 데이터가 없는 칸은 건너뛰고 나머지 칸을 계속 갱신함
                    if (dreamCatcher == null)
                    {
                        Debug.LogError($"[RepeatQuest] {i}번 드림캐쳐 데이터가 null입니다.");
                        continue;
                    }

                    // 같은 납품 칸 안에서 실 한 개와 깃털 세 개를 표시할 이미지를 조회함
                    Image thread = repeatQuestDreamCaterList.transform.GetChild(i).Find("Image_thread").gameObject.GetComponent<Image>();
                    Image feather1 = repeatQuestDreamCaterList.transform.GetChild(i).Find("Image_feather1").gameObject.GetComponent<Image>();
                    Image feather2 = repeatQuestDreamCaterList.transform.GetChild(i).Find("Image_feather2").gameObject.GetComponent<Image>();
                    Image feather3 = repeatQuestDreamCaterList.transform.GetChild(i).Find("Image_feather3").gameObject.GetComponent<Image>();

                    // 의뢰에 저장된 실 색상과 깃털 번호를 해당 이미지 목록의 인덱스로 사용함
                    thread.sprite = threads[dreamCatcher.DCcolor];
                    feather1.sprite = feathers[dreamCatcher.DCfeather1];
                    feather2.sprite = feathers[dreamCatcher.DCfeather2];
                    feather3.sprite = feathers[dreamCatcher.DCfeather3];
                }
            }
            else
            {
                // 납품 목록을 열기 전에는 반복 퀘스트 안내문의 제목과 본문, 발신자를 표시함
                // 제목
                contentTexts.transform.GetChild(0).gameObject.GetComponent<Text>().text
                    = managers.GetComponent<QuestManager>().GetRepeatQuestLetterTitle();

                // 내용
                contentTexts.transform.GetChild(1).gameObject.GetComponent<Text>().text
                    = managers.GetComponent<QuestManager>().GetRepeatQuestLetterContents();

                // 보낸 사람
                contentTexts.transform.GetChild(2).gameObject.GetComponent<Text>().text
                    = managers.GetComponent<QuestManager>().GetRepeatQuestLetterFrom();
            }
        }
        else if (questType == QuestType.Charon)
        {
            // 카론 편지는 본문만 사용하므로 이전 편지의 제목과 발신자를 제거함
            // 제목
            contentTexts.transform.GetChild(0).gameObject.GetComponent<Text>().text = "";

            // 내용
            contentTexts.transform.GetChild(1).gameObject.GetComponent<Text>().text
                = managers.GetComponent<QuestManager>().GetCurrentCharonLetterContents();

            // 보낸 사람
            contentTexts.transform.GetChild(2).gameObject.GetComponent<Text>().text = "";
        }
        
    }

    /// <summary>카론 아이템 버튼을 누를 때마다 해당 도구의 사용 상태를 전환함</summary>
    public void UseItem()
    {
        isItemActive = !isItemActive;

        if (charonItem == CharonItem.Potion)
        {

            // 같은 편지에 있는 모든 얼룩에 포션의 사용 상태를 전달함
            foreach (StainEraser stain in stainErasers)
            {
                stain.SetCanErase(isItemActive);
            }

            // 지우개가 활성화된 동안만 입력 영역 활성화
            eraserInputArea.SetActive(isItemActive);

            // 포션을 끄는 순간 화면에 남아 있는 지우개 커서도 숨김 처리함
            if (!isItemActive)
                HideEraserCursor();
        }
        else if (charonItem == CharonItem.Paperweight)
        {
            // 문진 사용 상태에 따라 돋보기를 표시하고 현재 퀘스트의 번역문으로 갱신함
            magnifier.SetActive(isItemActive);
            magnifier.transform.GetChild(0).GetChild(0).gameObject.GetComponent<Text>().text
                = managers.GetComponent<QuestManager>().GetCurrentMainQuestMagnifierContents();
        }
        
        // 버튼 UI 연출
        // 아이템 사용 중과 대기 중을 구별할 수 있도록 버튼 색을 변경함
        Image buttonImage = charonItemButton.GetComponent<Image>();

        buttonImage.color = isItemActive
            ? itemUsingColor
            : activeItemColor;
    }

    // [추가] 터치 시작
    /// <summary>포션 사용 중 처음 누른 위치에 커서를 표시하고 얼룩을 지우기 시작함</summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        // 포션이 꺼져 있거나 다른 도구를 사용 중이면 지우기 입력을 무시함
        if (!isItemActive || charonItem != CharonItem.Potion)
            return;

        ShowEraserCursor(eventData.position, eventData.pressEventCamera);

        // 모든 얼룩에 현재 터치 위치 전달
        // 드래그 없이 한 번만 눌러도 지워지도록 최초 터치 지점을 전달함
        EraseStains(eventData.position, eventData.pressEventCamera);
    }

    // [추가] 드래그 중
    /// <summary>포션 사용 중 드래그 경로를 따라 커서를 이동하고 지우기 입력을 전달함</summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (!isItemActive || charonItem != CharonItem.Potion)
            return;

        // 커서의 표시 위치만 보정하고 지우기 판정에는 원래 터치 좌표를 사용함
        UpdateEraserCursor(eventData.position, eventData.pressEventCamera);

        // 모든 얼룩에 현재 터치 위치 전달
        EraseStains(eventData.position, eventData.pressEventCamera);
    }

    // [추가] 터치 종료
    /// <summary>손을 떼면 지우개 커서 표시를 종료함</summary>
    public void OnPointerUp(PointerEventData eventData)
    {
        // 포션 사용 상태는 유지하고 커서만 비활성화함
        HideEraserCursor();
    }

    // [추가] 모든 얼룩에 터치 좌표 전달
    /// <summary>현재 입력 위치를 활성 상태인 각 얼룩에 전달함</summary>
    private void EraseStains(Vector2 screenPosition, Camera eventCamera)
    {
        foreach (StainEraser stain in stainErasers)
        {
            // 누락된 얼룩과 이미 지워져 비활성화된 얼룩은 처리 대상에서 제외함
            if (stain == null || !stain.gameObject.activeInHierarchy)
                continue;

            // 얼룩마다 위치와 크기가 다르므로 각 얼룩에서 입력 범위를 판정함
            stain.EraseAtScreenPosition(screenPosition, eventCamera);
        }
    }

    // 커서 표시 및 최초 위치 설정
    /// <summary>지우개 커서를 켜고 첫 입력 위치에 배치함</summary>
    public void ShowEraserCursor(Vector2 screenPosition, Camera eventCamera)
    {
        if (eraserCursor == null)
            return;

        // 이전 터치 위치에 남지 않도록 활성화 직후 현재 좌표로 이동함
        eraserCursor.gameObject.SetActive(true);

        UpdateEraserCursor(screenPosition, eventCamera);
    }

    // 커서 위치 갱신
    /// <summary>화면 좌표를 커서 부모의 로컬 좌표로 변환해 커서 위치를 갱신함</summary>
    public void UpdateEraserCursor(Vector2 screenPosition, Camera eventCamera)
    {
        if (eraserCursor == null)
            return;

        // 좌표 변환의 기준이 될 부모 RectTransform이 있는지 확인함
        RectTransform parentRect = eraserCursor.parent as RectTransform;

        if (parentRect == null)
            return;

        Vector2 localPosition;

        // 화면에서 먼저 오프셋을 적용하고 변환에 성공한 경우에만 커서를 이동함
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            screenPosition + cursorOffset,
            eventCamera,
            out localPosition))
        {
            eraserCursor.anchoredPosition = localPosition;
        }
    }

    // 커서 숨기기
    /// <summary>입력 위치에 표시한 지우개 커서를 비활성화함</summary>
    public void HideEraserCursor()
    {
        // 다음 터치에서 같은 커서를 다시 쓸 수 있도록 오브젝트만 비활성화함
        if (eraserCursor != null)
            eraserCursor.gameObject.SetActive(false);
    }

    /// <summary>다음 편지에 도구 사용 상태가 남지 않도록 입력과 표시를 초기화함</summary>
    private void ResetQuestUIState()
    {
        // 아이템 사용 상태 초기화
        isItemActive = false;
        charonItem = CharonItem.None;

        // 지우개 입력 비활성화
        // 닫힌 편지의 입력 영역이 다른 UI의 터치를 가로채지 않도록 비활성화함
        eraserInputArea.SetActive(false);

        // 커서 숨기기
        HideEraserCursor();

        // 얼룩 지우기 기능 비활성화
        // 얼룩의 진행률은 유지하고 입력을 차단해 다음 터치가 이전 경로와 이어지지 않게 함
        foreach (StainEraser stain in stainErasers)
        {
            if (stain != null)
                stain.SetCanErase(false);
        }

        // 돋보기 비활성화
        magnifier.SetActive(false);
    }

    /// <summary>편지를 닫을 때 도구 사용을 종료하고 퀘스트 종류에 맞는 후속 동작을 요청함</summary>
    public void CloseQuestPaper()
    {
        // 다음 연출이 시작되기 전에 현재 편지의 아이템 입력을 먼저 정리함
        ResetQuestUIState();

        QuestType questType = managers.GetComponent<QuestManager>().GetCurrentQuestType();

        // 방금 닫은 편지의 종류를 기준으로 후속 처리를 퀘스트 관리자에 위임함
        managers.GetComponent<QuestManager>().PlayCurrentQuestAction(questType);
    }
}
