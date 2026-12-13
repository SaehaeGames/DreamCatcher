using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>먹이와 등장 기록에 따라 새를 선택하고 횃대에 몸통과 깃털을 표시함</summary>
public class BirdSelect : MonoBehaviour
{
    // 새 종류와 이미지를 관리하는 클래스

    [Space]
    [Header("[Bird Image]")]
    public Sprite[] birdImage; // 새 몸통 이미지 배열
    [SerializeField] private string[] birdImagePaths;
    public Sprite[] birdFeatherImage;  // 새 깃털 이미지 배열

    /// <summary>새 번호에 맞춰 횃대의 몸통과 깃털 이미지를 함께 교체함</summary>
    public void ChangeBirdImage(GameObject rackBird, int birdNumber)
    {
        // 새 몸통과 깃털의 이미지를 바꾸는 함수

        // 몸통 배열의 인덱스를 경로와 깃털 배열에서도 공통으로 사용함
        if (rackBird == null || birdNumber < 0 || birdImage == null || birdNumber >= birdImage.Length)
        {
            Debug.LogError($"[BirdSelect] 잘못된 새 이미지 요청입니다. birdNumber: {birdNumber}");
            return;
        }

        // 직접 연결된 몸통을 우선 사용하고 빈칸에 경로가 있을 때만 원본을 로드함
        Sprite body = birdImage[birdNumber];
        if (body == null && birdImagePaths != null && birdNumber < birdImagePaths.Length
            && !string.IsNullOrEmpty(birdImagePaths[birdNumber]))
        {
            body = Resources.Load<Sprite>(birdImagePaths[birdNumber]);
            if (body == null)
                Debug.LogError($"[BirdSelect] 새 몸통 이미지를 찾을 수 없습니다: {birdImagePaths[birdNumber]}", this);
        }
        rackBird.GetComponent<Image>().sprite = body;

        // 깃털이 없는 경우 이전 새의 깃털이 남지 않도록 첫 번째 자식을 비활성화함
        Image featherImage = rackBird.transform.GetChild(0).GetComponent<Image>();
        Sprite featherSprite = birdNumber < birdFeatherImage.Length
            ? birdFeatherImage[birdNumber]
            : null;

        featherImage.sprite = featherSprite;
        featherImage.gameObject.SetActive(featherSprite != null);
    }

    /// <summary>특별 새의 첫 등장 조건을 확인하고 그 외에는 일반 새를 가중치에 따라 추첨함</summary>
    public int SelectBirdType(FeedType feed)
    {
        // 먹이를 통해 랜덤으로 새 종류를 정하는 함수

        BirdInfo_Data birdinfo_data = GameManager.instance.birdinfo_data;   // 새 도감 데이터를 가져옴
        FeatherDataManager featherData = GameManager.instance.featherDataManager; // 깃털 데이터를 가져옴

        // 같은 먹이를 먹는 새만 골라 일반 새 후보와 특별 새 번호를 분리함
        List<int> normalBirdIndices = new List<int>();
        int specialBirdIndex = -1;

        for (int i = 0; i < birdinfo_data.dataList.Count; i++)
        {
            BirdInfo_Object bird = birdinfo_data.dataList[i];
            if (bird.feed != feed) continue;

            if (bird.isSpecial)
                specialBirdIndex = i;
            else
                normalBirdIndices.Add(i);
        }

        // 일반 새가 한 종 이상 있고 모두 등장한 기록이 있어야 특별 새를 허용함
        bool collectedAllNormalBirds = normalBirdIndices.Count > 0;
        foreach (int birdIndex in normalBirdIndices)
        {
            if (!featherData.IsFeatherAppeared(birdIndex))
            {
                collectedAllNormalBirds = false;
                break;
            }
        }

        // 처음 선택한 특별 새는 즉시 해금해 다음 추첨에서 중복 선택을 방지함
        if (specialBirdIndex >= 0
            && collectedAllNormalBirds
            && !featherData.IsFeatherAppeared(specialBirdIndex))
        {
            featherData.UnlockFeather(specialBirdIndex);
            return specialBirdIndex;
        }

        // 특별 새가 나올 차례가 아니라면 일반 새의 probability로 추첨
        // 각 일반 새의 번호를 가중치만큼 반복해서 넣어 추첨 비율을 반영함
        List<int> birdRandom = new List<int>();
        foreach (int birdIndex in normalBirdIndices)
        {
            int probability = birdinfo_data.dataList[birdIndex].probability;
            for (int i = 0; i < probability; i++)
            {
                birdRandom.Add(birdIndex);
            }
        }

        // 추첨할 번호가 없으면 튜토리얼과 같은 순서로 첫 일반 새를 선택함
        if (birdRandom.Count == 0)
        {
            Debug.LogError("birdRandom 리스트가 비어있습니다. BirdInfo 확률이 0인지 확인하세요.");
            return SelectTutorialBirdType(feed);
        }

        int randomBird = Random.Range(0, birdRandom.Count);   //랜덤으로 새를 뽑기 위해 난수 생성
        Debug.Log("이거 뽑음 : " + birdRandom[randomBird] + ", " + randomBird);
        return birdRandom[randomBird];
    }

    /// <summary>튜토리얼에서 지정한 먹이에 대응하는 첫 번째 일반 새의 번호를 반환함</summary>
    public int SelectTutorialBirdType(FeedType feed)
    {
        // 같은 먹이로 항상 같은 새가 등장하도록 도감 순서대로 검색함
        BirdInfo_Data birdinfoData = GameManager.instance.birdinfo_data;
        for (int i = 0; i < birdinfoData.dataList.Count; i++)
        {
            BirdInfo_Object bird = birdinfoData.dataList[i];
            if (bird.feed == feed && !bird.isSpecial)
            {
                return i;
            }
        }

        // 먹이에 맞는 후보가 누락된 경우 도감의 첫 번째 새로 대체함
        Debug.LogError($"[BirdSelect] {feed}의 일반 새를 찾을 수 없습니다.");
        return 0;
    }

    /// <summary>먹이 번호를 해당 새 그룹의 도감 시작 인덱스로 변환함</summary>
    public int SettingCategoryCnt(int feedNumber)
    {
        //카테고리 구분 번호를 정하는 함수
        int cnt;

        // 먹이별로 네 칸씩 배정하며 알 수 없는 먹이 번호는 첫 그룹으로 처리함
        switch (feedNumber)
        {
            case 0:     // 비둘기 콩
                cnt = 0;
                break;
            case 1:     // 베리
                cnt = 4;
                break;
            case 2:     // 지렁이
                cnt = 8;
                break;
            case 3:     // 고기
                cnt = 12;
                break;
            default:
                cnt = 0;
                break;
        }

        return cnt;
    }

    /// <summary>지정한 도감 인덱스와 같은 먹이를 먹는 특별 새의 등장 여부를 확인함</summary>
    public bool CheckSpecialBirdAppear(int categoryCnt)
    {
        //해당 먹이의 특별새가 이미 등장하였는지 여부를 반환하는 함수

        // 유효한 도감 항목에서만 먹이 종류를 읽을 수 있도록 범위를 검사함
        BirdInfo_Data birdinfoData = GameManager.instance.birdinfo_data;
        if (categoryCnt < 0 || categoryCnt >= birdinfoData.dataList.Count)
        {
            return false;
        }

        // 그룹 안의 고정 위치 대신 먹이와 특별 새 표시로 찾은 번호를 등장 기록과 대조함
        FeedType feed = birdinfoData.dataList[categoryCnt].feed;
        for (int i = 0; i < birdinfoData.dataList.Count; i++)
        {
            BirdInfo_Object bird = birdinfoData.dataList[i];
            if (bird.feed == feed && bird.isSpecial)
            {
                return GameManager.instance.featherDataManager.IsFeatherAppeared(i);
            }
        }

        return false;
    }
}
