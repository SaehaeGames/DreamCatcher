using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum FirstPurchaseEventState
{
    None,       // 첫 구매 전
    Purchased,  // 첫 구매 발생
    Completed   // 이벤트 완료
}

// 추후 리팩토링에서 사용(현재는 미사용 코드)
[System.Serializable]
public class GoodsDataModel
{
    public FirstPurchaseEventState firstPurchaseEventState;
    public List<GoodsData> goodsDataList;

    public GoodsDataModel()
    {
        firstPurchaseEventState = FirstPurchaseEventState.None;
        goodsDataList = new List<GoodsData>();
    }

    public GoodsDataModel(FirstPurchaseEventState firstPurchaseEventState, List<GoodsData> _goodsDataList)
    {
        this.firstPurchaseEventState = firstPurchaseEventState;
        this.goodsDataList = _goodsDataList;
    }
}
