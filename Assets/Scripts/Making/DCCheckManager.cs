using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using System.IO;
using UnityEngine.UI;
using System;

/// <summary>실과 장식의 배치를 기록하고 완성한 드림캐쳐의 등록과 재료 차감을 처리함</summary>
public class DCCheckManager : MonoBehaviour
{
    List<DreamCatcher> data = new List<DreamCatcher>();

    // 드림캐쳐 관련 데이터
    // 실의 시작점과 끝점 번호를 각각 행과 열로 사용함
    // 0은 미연결, 1은 직선, 2 이상은 실이 거치는 걸이점 번호임
    private int[,] DreamCatcherMap = new int[8, 8];
    // 교차점 48곳에 구슬을 실제로 놓았는지 기록함
    private bool[] BeadMap = new bool[48];
    // 장식 칸마다 새의 번호를 저장하고 빈칸은 99로 표시함
    private int[] featherMap = new int[3];
    public int fNum = 0;
    private int colorMap = 0;

    // 색상정보
    // 제작 화면의 색상 버튼 순서에 대응하는 실 색상 이름
    private string[] colorDic = { "흰색", "노란색", "파란색", "빨간색", "검은색" };

    public UnityAction gemActive;
    public UnityAction<int> beadActive;

    //public BirdCSV birdCSV;

    // 보석
    public GameObject gem;

    // 행포인트
    // 실을 꺾는 걸이점과 실 탭을 다시 열 때 사용할 활성화 상태
    public GameObject hangPoints;
    public bool hangPntChecker;

    //json 파일관련
    // 보유 깃털과 완성품의 저장 데이터
    public FeatherDataManager FNDManager;
    public DreamCatcherDataManager dreamCatcherData; //MyDreamCatcher 객체 필요

    //스프레드시트 관련
    // 깃털 번호로 새 이름을 조회할 때 사용하는 데이터
    public BirdInfo_Data _birdinfo_data;

    public GameObject completeDCImg;
    private DreamCatcher myDreamCatcher = null;

    //(임시)드림캐쳐 레벨 도감 제작용
    //public DreamCatcher colDreamCatcher;
    //(임시)테스트용
    public Text testTxt;

    // Start is called before the first frame update
    /// <summary>제작 데이터를 연결하고 첫 작업을 위한 빈 고리를 준비함</summary>
    void Start()
    {
        //birdCSV = GameObject.FindWithTag("GameManager").gameObject.GetComponent<BirdCSV>();
        dreamCatcherData = GameManager.instance.dreamCatcherDataManager; //MyDreamCatcher 객체 GameManager에서 가져옴
        // 첫 실을 연결하기 전에는 보석과 걸이점을 숨기고 배치 기록을 초기화함
        hangPntChecker = false;
        gem.SetActive(false);
        hangPoints.SetActive(false);
        ResetDeamCatcher();
    }

    // 드림캐쳐 배열변형(2D->1D) 함수
    // : 드림캐쳐의 실모양을 나타내는 DCLine을 2차원배열에서 1차원배열로 변환하는 함수
    /// <summary>고리 위 여덟 지점의 실 연결 정보를 64칸짜리 배열에 저장함</summary>
    public int[] ConvertLineArrayTo1D(int[,] line2d)
    {
        int index = 0;
        int[] line1d = new int[64];
        // 매개변수인 dcline2d를 1차원 배열로 변환
        // DreamCatcher.ConvertLineArrayTo2D에서 같은 순서로 복원하도록 한 행씩 차례로 기록함
        for (int i = 0; i < 8; i++)
        {
            for (int j = 0; j < 8; j++)
            {
                line1d[index] = line2d[i, j];
                index++;
            }
        }
        return line1d;
    }

    // 드림캐쳐 라인 연결 상태 확인
    // : startNum과 endNum을 매개변수로 받아 연결되었는지 확인한다.
    /// <summary>직선과 걸이점을 거치는 실을 모두 연결된 것으로 판정함</summary>
    public bool CheckDreamCatcher(int startNum, int endNum)
    {
        // 두 지점 사이의 값이 0일 때만 미연결로 판정함
        // 연결되어 있지 않을 때
        if (DreamCatcherMap[startNum, endNum] == 0)
        {
            return false;
        } // 연결되어 있을 때
        else { return true; }
    }

    // 드림캐쳐 상태기록 및 보석 활성화 위치 설정
    /// <summary>새 실을 등록하고 추가로 사용할 수 있는 구슬 자리와 걸이점을 확인함</summary>
    public void UpdateDreamCatcher(int startNum, int endNum)
    {
        // 이미 연결된 실의 걸이점 번호를 덮어쓰지 않도록 빈칸만 갱신함
        if (DreamCatcherMap[startNum, endNum] == 0)
        {
            // 상태 업데이트
            // 시작점과 끝점이 바뀌어도 같은 실을 찾도록 양방향에 기록함
            DreamCatcherMap[startNum, endNum] = 1;
            DreamCatcherMap[endNum, startNum] = 1;

            // 새 실로 생긴 교차점과 고리 둘레의 완성 여부를 차례로 검사함
            // 구슬 활성화 업데이트
            BeadActive();
            // HangPoint 활성화 업데이트
            HangPointActive();
        }
    }

    // 행포인트 상태기록
    /// <summary>이미 연결한 실이 거치는 걸이점 번호를 기록함</summary>
    public void UpdateHangPnt(int hangPntNum, int lineStartNum, int lineEndNum)
    {
        // 미리보기에서 실의 방향과 무관하게 같은 위치에서 꺾이도록 양방향에 같은 번호를 기록함
        DreamCatcherMap[lineStartNum, lineEndNum] = hangPntNum;
        DreamCatcherMap[lineEndNum, lineStartNum] = hangPntNum;
    }

    // 비즈 상태기록
    /// <summary>사용자가 선택한 교차점에 구슬을 배치한 것으로 기록함</summary>
    public void UpdateBead(int beadNum)
    {
        // 교차점이 활성화된 뒤 사용자가 직접 선택한 자리만 완성품에 표시함
        BeadMap[beadNum] = true;
    }

    // 깃털 상태기록
    /// <summary>장식 칸에 놓은 깃털의 종류와 배치 수를 기록함</summary>
    public void UpdateFeather(int decoNum, int featherNum)
    {
        featherMap[decoNum] = featherNum;
        // 깃털 종류는 칸별로 보관하고 완료 조건에는 배치 횟수를 사용함
        fNum++;
    }

    /// <summary>지정한 장식 칸에 깃털이 있는지 확인함</summary>
    public bool HasFeatherAt(int decoNum)
    {
        // 빈칸 표시인 99와 비교해 튜토리얼에서 사용할 수 있는 칸을 구분함
        return featherMap[decoNum] != 99;
    }

    // 색 상태 기록
    /// <summary>완성품에 사용할 실 색상 번호를 기록함</summary>
    public void UpdateColor(int colorNum)
    {
        // 같은 번호를 색상 이름 조회와 완성품 생성에 사용함
        colorMap = colorNum;
    }

    // 드림캐쳐 상태배열 초기화(리셋 버튼)
    /// <summary>선택한 색상은 유지하고 실과 장식의 배치를 모두 초기화함</summary>
    public void ResetDeamCatcher()
    {
        //Debug.Log("리셋 실행");
        // 실 정보 초기화
        // 각 시작점의 연결을 모두 0으로 되돌려 직선과 걸이점 기록을 함께 제거함
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[0, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[1, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[2, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[3, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[4, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[5, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[6, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[7, i] = 0;
        }

        // 구슬 정보 초기화
        for (int i = 0; i < 48; i++)
        {
            BeadMap[i] = false;
        }

        // 깃털 정보 초기화
        // 배치 횟수를 0으로 되돌리고 세 칸을 모두 빈칸으로 표시함
        fNum = 0;
        for (int i = 0; i < 3; i++)
        {
            featherMap[i] = 99;
        }

        // hangPoint 정보 초기화
        // 다시 둘레를 완성하기 전까지 실 탭에서 걸이점을 숨기도록 설정함
        hangPntChecker = false;
    }

    // 구슬, 실 정보 리셋
    /// <summary>깃털 배치를 유지한 채 실과 구슬의 배치만 초기화함</summary>
    public void ResetStringBeadData()
    {
        // 행포인트 저장 확인용 스크립트
        /*for(int i=0; i<8; i++)
        {
            Debug.Log(hangMap[i, 0] + "/" + hangMap[i, 1]);
        }*/
        // 실 정보 초기화
        // 여덟 지점의 연결을 모두 지워 실의 경로와 걸이점 번호를 초기화함
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[0, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[1, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[2, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[3, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[4, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[5, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[6, i] = 0;
        }
        for (int i = 0; i < 8; i++)
        {
            DreamCatcherMap[7, i] = 0;
        }

        // 구슬 정보 초기화
        // 기존 실의 교차점에 놓인 구슬 기록도 함께 제거함
        for (int i = 0; i < 48; i++)
        {
            BeadMap[i] = false;
        }

        // hangPoint 정보 초기화
        // 실 탭을 다시 열어도 이전 걸이점이 표시되지 않도록 설정함
        hangPntChecker = false;
    }

    // 깃털 정보 초기화
    /// <summary>실과 구슬은 유지하고 깃털 배치만 초기화함</summary>
    public void ResetFeatherData()
    {
        // 깃털 정보 초기화
        // 완성 조건에 쓰는 배치 횟수와 각 칸에 저장된 깃털 번호를 함께 초기화함
        fNum = 0;
        for (int i = 0; i < 3; i++)
        {
            featherMap[i] = 99;
        }
    }

    /// <summary>완성 확인창에서 설명을 표시할 드림캐쳐를 반환함</summary>
    public DreamCatcher GetMyDreamCatcher()
    {
        // 미리보기에 사용한 객체를 그대로 반환해 같은 배치로 설명을 구성함
        return myDreamCatcher;
    }
    // 깃털 정보 가져오기
    /// <summary>배치한 깃털을 새의 이름과 수량으로 정리해 반환함</summary>
    public string GetFeather()
    {
        // 세 칸에 기록된 깃털 번호와 새 목록의 두 번째 항목을 로그로 확인함
        for (int i = 0; i < 3; i++)
        {
            Debug.Log(featherMap[i]);
        }

        Debug.Log(_birdinfo_data.dataList[1]);
        string featherTxt;
        // 두 개가 같은 종류면 수량으로 묶고 서로 다르면 앞의 두 칸을 순서대로 표시함
        if (fNum == 2)
        {
            if ((featherMap[0] == featherMap[1]) || (featherMap[0] == featherMap[2]))
            {
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털 X2";
                return featherTxt;
            }
            else if(featherMap[1] == featherMap[2])
            {
                featherTxt = _birdinfo_data.dataList[featherMap[1]].name + " 깃털 X2";
                return featherTxt;
            }
            else
            {
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털" + "\n" + _birdinfo_data.dataList[featherMap[1]].name + " 깃털";
                return featherTxt;
            }
        }
        else if (fNum == 3)
        {
            // 세 개가 모두 같으면 한 줄로 묶고 두 개만 같으면 묶은 두 개를 먼저 표시함
            if (featherMap[0] == featherMap[1] && featherMap[0] == featherMap[2])
            {
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털 X3";
                return featherTxt;
            }
            else if (featherMap[0] == featherMap[1] && featherMap[0] != featherMap[2])
            {
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[featherMap[2]].name + " 깃털";
                return featherTxt;
            }
            else if (featherMap[0] == featherMap[2] && featherMap[0] != featherMap[1])
            {
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[featherMap[1]].name + " 깃털";
                return featherTxt;
            }
            else if (featherMap[1] == featherMap[2] && featherMap[1] != featherMap[0])
            {
                featherTxt = _birdinfo_data.dataList[featherMap[1]].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[featherMap[0]].name + " 깃털";
                return featherTxt;
            }
            else
            {
                // 세 종류가 모두 다르면 장식 칸 순서대로 한 줄씩 표시함
                featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털" + "\n" + _birdinfo_data.dataList[featherMap[1]].name + " 깃털" + "\n" + _birdinfo_data.dataList[featherMap[2]].name + " 깃털";
                return featherTxt;
            }
        }
        else
        {
            // 배치 횟수가 두 번이나 세 번인 경우를 제외하면 첫 칸의 번호로 새의 이름을 조회함
            featherTxt = _birdinfo_data.dataList[featherMap[0]].name + " 깃털";
            return featherTxt;
        }
    }

    // 색 정보 가져오기
    /// <summary>선택한 실의 색상 이름을 반환함</summary>
    public string GetColor()
    {
        // 제작 화면에서 마지막으로 선택한 색상 번호를 사용함
        return colorDic[colorMap];
    }

    // 비즈 활성화 상태 가져오기
    /// <summary>지정한 교차점에 구슬이 놓였는지 확인함</summary>
    public bool GetBead(int beadIndex)
    {
        // 구슬을 놓을 수 있는 자리인지와 별개로 실제 배치 여부를 조회함
        return BeadMap[beadIndex];
    }

    /// <summary>제작 완료에 필요한 최소 깃털 수를 충족하는지 확인함</summary>
    public bool IsFeatherEnough()
    {
        // 깃털을 배치한 횟수가 두 번 이상이면 완성 조건을 충족함
        if (fNum >= 2)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    // 드림캐쳐 1차 완성
    /// <summary>현재 배치로 완성 확인창에 표시할 드림캐쳐를 생성함</summary>
    public DreamCatcher ConfirmMyDreamCatcher()
    {
        // 깃털이 부족하면 새 ID를 조회하지 않고 null을 반환함
        if (IsFeatherEnough())
        {
            // 드림캐쳐 생성
            // 확인창에서 제작을 취소할 수 있으므로 이 단계에서는 등록과 재료 차감을 보류함
            string dreamCatcherId = dreamCatcherData.GetNextAvailableId();
            // 실 연결을 저장 순서로 펼치고 촬영 전인 썸네일 경로는 빈 문자열로 초기화함
            myDreamCatcher = new DreamCatcher(dreamCatcherId, ConvertLineArrayTo1D(DreamCatcherMap), BeadMap, colorMap, featherMap[0], featherMap[1], featherMap[2], "");

            return myDreamCatcher;
            // 드림캐쳐 이미지 생성
            //completeDCImg.GetComponent<DreamCatcherPreview>().MakeDreamCatcherImg(myDreamCatcher);
        }
        else
        {
            return null;
        }
    }
    
    // 드림캐쳐 완성
    /// <summary>제작 확정 후 완성품과 썸네일 경로를 등록하고 재료를 차감함</summary>
    public void CompleteDreamCatcher(string path)
    {
        // 완성품을 먼저 등록한 뒤 같은 ID에 촬영한 썸네일 경로를 연결함
        dreamCatcherData.AddDreamCatcher(myDreamCatcher);
        dreamCatcherData.SetDreamCatcherThumbnailPath(myDreamCatcher.GetId(), path);

        // 드림캐쳐 사용 재료 인벤토리 삭제
        // 첫 칸부터 배치 횟수만큼만 확인하고 빈칸을 뜻하는 99는 차감 대상에서 제외함
        for (int i = 0; i < fNum; i++)
        {
            if (featherMap[i]!=99)
            {
                DeleteInventory(featherMap[i]);
            }
        }
        // 다음 제작에 이전 배치가 남지 않도록 작업 기록을 초기화함
        ResetDeamCatcher();
    }

    // 인벤토리 아이템을 삭제하는(사용하는) 함수
    // : 인벤토리에서 깃털을 사용할 때 itemNumber에 해당하는 깃털을 삭제한다.
    /// <summary>지정한 종류의 깃털 한 개를 인벤토리에서 차감함</summary>
    public void DeleteInventory(int itemNumber)
    {
        FNDManager = GameManager.instance.featherDataManager;

        //itemNumber에 해당하는 깃털의 갯수 불러서 감소하기
        // 같은 종류를 여러 칸에 배치한 경우에도 호출마다 한 개씩 차감함
        RemoveFeatherResult removeFeatherResult = FNDManager.RemoveFeather(itemNumber, 1);
        
        // 깃털이 부족하다면 오류메시지 띄우기(오류)
        if (removeFeatherResult == RemoveFeatherResult.NotEnough)
        {
            Debug.LogError("깃털 갯수가 부족합니다.");
            return;
        }
    }


    // HangPoint 활성화 확인
    /// <summary>고리의 둘레가 모두 연결되면 실을 걸어 꺾을 수 있는 지점을 활성화함</summary>
    public void HangPointActive()
    {
        // 마지막 지점에서 첫 지점으로 돌아오는 구간까지 여덟 구간을 모두 검사함
        if(DreamCatcherMap[0, 1] > 0 && DreamCatcherMap[1, 2] > 0 && DreamCatcherMap[2, 3] > 0 && 
            DreamCatcherMap[3, 4] > 0 && DreamCatcherMap[4, 5] > 0 && DreamCatcherMap[5, 6] > 0 && 
            DreamCatcherMap[6, 7] > 0 && DreamCatcherMap[7, 0] > 0)
        {
            // HangPoint 활성화
            hangPoints.SetActive(true);
            // 깃털 탭에서 실 탭으로 돌아와도 걸이점을 다시 표시할 수 있도록 상태를 기억함
            hangPntChecker = true;
        }
    }

    // 비즈 활성화 위치
    /// <summary>실이 교차하는 위치마다 구슬을 놓을 수 있도록 UI에 위치 번호를 전달함</summary>
    public void BeadActive()
    {
        // 한 실이 여러 교차점을 만들 수 있어 위치별 조건을 독립적으로 검사함
        // 0~31번은 해당 지점에서 만나는 두 실이 모두 연결되었는지 확인함
        if(DreamCatcherMap[7, 1] > 0 && DreamCatcherMap[0, 4] > 0) //0번 비즈 활성화
        {
            beadActive.Invoke(0);
        }
        if(DreamCatcherMap[7, 1] > 0 && DreamCatcherMap[0, 3] > 0) //1번 비즈 활성화
        {
            beadActive.Invoke(1);
        }
        if (DreamCatcherMap[7, 1] > 0 && DreamCatcherMap[0, 2] > 0) //2번 비즈 활성화
        {
            beadActive.Invoke(2);
        }
        if (DreamCatcherMap[0, 2] > 0 && DreamCatcherMap[1, 6] > 0) //3번 비즈 활성화
        {
            beadActive.Invoke(3);
        }
        if (DreamCatcherMap[0, 2] > 0 && DreamCatcherMap[1, 5] > 0) //4번 비즈 활성화
        {
            beadActive.Invoke(4);
        }
        if (DreamCatcherMap[0, 2] > 0 && DreamCatcherMap[1, 4] > 0) //5번 비즈 활성화
        {
            beadActive.Invoke(5);
        }
        if (DreamCatcherMap[0, 2] > 0 && DreamCatcherMap[1, 3] > 0) //6번 비즈 활성화
        {
            beadActive.Invoke(6);
        }
        if (DreamCatcherMap[3, 1] > 0 && DreamCatcherMap[2, 7] > 0) //7번 비즈 활성화
        {
            beadActive.Invoke(7);
        }
        if (DreamCatcherMap[3, 1] > 0 && DreamCatcherMap[2, 6] > 0) //8번 비즈 활성화
        {
            beadActive.Invoke(8);
        }
        if (DreamCatcherMap[3, 1] > 0 && DreamCatcherMap[2, 5] > 0) //9번 비즈 활성화
        {
            beadActive.Invoke(9);
        }
        if (DreamCatcherMap[3, 1] > 0 && DreamCatcherMap[2, 4] > 0) //10번 비즈 활성화
        {
            beadActive.Invoke(10);
        }
        if (DreamCatcherMap[4, 2] > 0 && DreamCatcherMap[3, 0] > 0) //11번 비즈 활성화
        {
            beadActive.Invoke(11);
        }
        if (DreamCatcherMap[4, 2] > 0 && DreamCatcherMap[3, 7] > 0) //12번 비즈 활성화
        {
            beadActive.Invoke(12);
        }
        if (DreamCatcherMap[4, 2] > 0 && DreamCatcherMap[3, 6] > 0) //13번 비즈 활성화
        {
            beadActive.Invoke(13);
        }

        if (DreamCatcherMap[4, 2] > 0 && DreamCatcherMap[3, 5] > 0) //14번 비즈 활성화
        {
            beadActive.Invoke(14);
        }
        if (DreamCatcherMap[3, 5] > 0 && DreamCatcherMap[4, 1] > 0) //15번 비즈 활성화
        {
            beadActive.Invoke(15);
        }
        if (DreamCatcherMap[3, 5] > 0 && DreamCatcherMap[4, 0] > 0) //16번 비즈 활성화
        {
            beadActive.Invoke(16);
        }
        if (DreamCatcherMap[3, 5] > 0 && DreamCatcherMap[4, 7] > 0) //17번 비즈 활성화
        {
            beadActive.Invoke(17);
        }
        if (DreamCatcherMap[3, 5] > 0 && DreamCatcherMap[4, 6] > 0) //18번 비즈 활성화
        {
            beadActive.Invoke(18);
        }
        if (DreamCatcherMap[6, 4] > 0 && DreamCatcherMap[5, 2] > 0) //19번 비즈 활성화
        {
            beadActive.Invoke(19);
        }
        if (DreamCatcherMap[6, 4] > 0 && DreamCatcherMap[5, 1] > 0) //20번 비즈 활성화
        {
            beadActive.Invoke(20);
        }
        if (DreamCatcherMap[6, 4] > 0 && DreamCatcherMap[5, 0] > 0) //21번 비즈 활성화
        {
            beadActive.Invoke(21);
        }
        if (DreamCatcherMap[6, 4] > 0 && DreamCatcherMap[5, 7] > 0) //22번 비즈 활성화
        {
            beadActive.Invoke(22);
        }
        if (DreamCatcherMap[5, 7] > 0 && DreamCatcherMap[6, 3] > 0) //23번 비즈 활성화
        {
            beadActive.Invoke(23);
        }
        if (DreamCatcherMap[5, 7] > 0 && DreamCatcherMap[6, 2] > 0) //24번 비즈 활성화
        {
            beadActive.Invoke(24);
        }
        if (DreamCatcherMap[5, 7] > 0 && DreamCatcherMap[6, 1] > 0) //25번 비즈 활성화
        {
            beadActive.Invoke(25);
        }
        if (DreamCatcherMap[5, 7] > 0 && DreamCatcherMap[6, 0] > 0) //26번 비즈 활성화
        {
            beadActive.Invoke(26);
        }
        if (DreamCatcherMap[6, 0] > 0 && DreamCatcherMap[7, 4] > 0) //27번 비즈 활성화
        {
            beadActive.Invoke(27);
        }
        if (DreamCatcherMap[6, 0] > 0 && DreamCatcherMap[7, 3] > 0) //28번 비즈 활성화
        {
            beadActive.Invoke(28);
        }
        if (DreamCatcherMap[6, 0] > 0 && DreamCatcherMap[7, 2] > 0) //29번 비즈 활성화
        {
            beadActive.Invoke(29);
        }
        if (DreamCatcherMap[6, 0] > 0 && DreamCatcherMap[7, 1] > 0) //30번 비즈 활성화
        {
            beadActive.Invoke(30);
        }
        if (DreamCatcherMap[7, 1] > 0 && DreamCatcherMap[5, 0] > 0) //31번 비즈 활성화
        {
            beadActive.Invoke(31);
        }

        // 32~47번 중 짝수 위치는 두 실이 모두 연결되면, 홀수 위치는 세 실 중 둘 이상이 연결되면 활성화함
        if (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[7, 2] > 0) //32번 비즈 활성화
        {
            beadActive.Invoke(32);
        }
        if ((DreamCatcherMap[0, 4] > 0 && DreamCatcherMap[7, 2] > 0)
            || (DreamCatcherMap[0, 4] > 0 && DreamCatcherMap[1, 6] > 0)
            || (DreamCatcherMap[1, 6] > 0 && DreamCatcherMap[7, 2] > 0)) //33번 비즈 활성화
        {
            beadActive.Invoke(33);
        }
        if (DreamCatcherMap[1, 6] > 0 && DreamCatcherMap[0, 3] > 0) //34번 비즈 활성화
        {
            beadActive.Invoke(34);
        }
        if ((DreamCatcherMap[1, 5] > 0 && DreamCatcherMap[7, 2] > 0)
            || (DreamCatcherMap[0, 3] > 0 && DreamCatcherMap[1, 5] > 0)
            || (DreamCatcherMap[0, 3] > 0 && DreamCatcherMap[7, 2] > 0)) //35번 비즈 활성화
        {
            beadActive.Invoke(35);
        }
        if (DreamCatcherMap[7, 2] > 0 && DreamCatcherMap[1, 4] > 0) //36번 비즈 활성화
        {
            beadActive.Invoke(36);
        }
        if ((DreamCatcherMap[6, 2] > 0 && DreamCatcherMap[1, 4] > 0)
            || (DreamCatcherMap[6, 2] > 0 && DreamCatcherMap[3, 0] > 0)
            || (DreamCatcherMap[1, 4] > 0 && DreamCatcherMap[3, 0] > 0)) //37번 비즈 활성화
        {
            beadActive.Invoke(37);
        }
        if (DreamCatcherMap[5, 2] > 0 && DreamCatcherMap[0, 3] > 0) //38번 비즈 활성화
        {
            beadActive.Invoke(38);
        }
        if ((DreamCatcherMap[5, 2] > 0 && DreamCatcherMap[1, 4] > 0)
            || (DreamCatcherMap[5, 2] > 0 && DreamCatcherMap[3, 7] > 0)
            || (DreamCatcherMap[3, 7] > 0 && DreamCatcherMap[1, 4] > 0)) //39번 비즈 활성화
        {
            beadActive.Invoke(39);
        }
        if (DreamCatcherMap[6, 3] > 0 && DreamCatcherMap[4, 1] > 0) //40번 비즈 활성화
        {
            beadActive.Invoke(40);
        }
        if ((DreamCatcherMap[0, 4] > 0 && DreamCatcherMap[5, 2] > 0)
            || (DreamCatcherMap[0, 4] > 0 && DreamCatcherMap[3, 6] > 0)
            || (DreamCatcherMap[5, 2] > 0 && DreamCatcherMap[3, 6] > 0)) //41번 비즈 활성화
        {
            beadActive.Invoke(41);
        }
        if (DreamCatcherMap[5, 2] > 0 && DreamCatcherMap[7, 4] > 0) //42번 비즈 활성화
        {
            beadActive.Invoke(42);
        }
        if ((DreamCatcherMap[7, 4] > 0 && DreamCatcherMap[6, 3] > 0)
            || (DreamCatcherMap[5, 1] > 0 && DreamCatcherMap[7, 4] > 0)
            || (DreamCatcherMap[5, 1] > 0 && DreamCatcherMap[6, 3] > 0)) //43번 비즈 활성화
        {
            beadActive.Invoke(43);
        }
        if (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[6, 3] > 0) //44번 비즈 활성화
        {
            beadActive.Invoke(44);
        }
        if ((DreamCatcherMap[6, 2] > 0 && DreamCatcherMap[7, 4] > 0)
            || (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[2, 6] > 0)
            || (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[7, 4] > 0)) //45번 비즈 활성화
        {
            beadActive.Invoke(45);
        }
        if (DreamCatcherMap[1, 6] > 0 && DreamCatcherMap[7, 4] > 0) //46번 비즈 활성화
        {
            beadActive.Invoke(46);
        }
        if ((DreamCatcherMap[1, 6] > 0 && DreamCatcherMap[7, 3] > 0)
            || (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[1, 6] > 0)
            || (DreamCatcherMap[0, 5] > 0 && DreamCatcherMap[7, 3] > 0)) //47번 비즈 활성화
        {
            beadActive.Invoke(47);
        }
    }


    // (임시)도감 제작용 함수
    /// <summary>도감 등록에 사용할 드림캐쳐를 전달받는 임시 함수임</summary>
    public void AddDCCollection(DreamCatcher mydreamcatcher)
    {
        // 도감 데이터 읽기와 항목 추가 및 저장은 미구현 상태임
        //Json 로드하기
        //드림캐쳐 추가하기
        //Json 저장하기
    }
}
