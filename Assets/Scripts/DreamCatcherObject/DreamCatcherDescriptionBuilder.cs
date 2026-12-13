using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>드림캐쳐의 제작 정보에서 색상과 깃털 설명을 구성함</summary>
public static class DreamCatcherDescriptionBuilder
{
    /// <summary>완성한 드림캐쳐의 색상과 사용한 깃털을 줄 단위로 정리함</summary>
    public static string Build(DreamCatcher dreamCatcher)
    {
        var sb = new StringBuilder();

        // 첫 줄에 실 색상을 넣고 그 아래에 깃털 종류별 설명을 추가함
        sb.AppendLine(GetColorText(dreamCatcher.DCcolor));
        sb.AppendLine(GetFeatherText(dreamCatcher.DCfeather1, dreamCatcher.DCfeather2, dreamCatcher.DCfeather3));
        return sb.ToString();
    }

    /// <summary>저장된 실 색상 번호를 화면에 표시할 한글 이름으로 변환함</summary>
    public static string GetColorText(int colorNum)
    {
        string content = "";
        // 제작 화면에서 선택한 색상 번호에 맞춰 표시 이름을 결정함
        switch (colorNum)
        {
            case 0:
                content += "흰색";
                break;
            case 1:
                content += "노란색";
                break;
            case 2:
                content += "파란색";
                break;
            case 3:
                content += "빨간색";
                break;
            case 4:
                content += "검정색";
                break;
            default:
                // 정의되지 않은 색상은 빈 문자열로 처리함
                content += "";
                break;
        }

        return content;
    }

    /// <summary>세 장식 칸의 깃털을 종류별로 묶어 새 이름과 수량을 표시함</summary>
    public static string GetFeatherText(int _feather1, int _feather2, int _feather3)
    {
        // 저장된 깃털 번호를 새 목록의 인덱스로 사용해 이름을 조회함
        BirdInfo_Data _birdinfo_data = GameManager.instance.birdinfo_data;
        string featherTxt = "";

        // 세 칸이 모두 같은 종류면 새 이름 한 줄에 전체 수량을 표시함
        if (_feather1 == _feather2 && _feather1 == _feather3)
        {
            featherTxt = _birdinfo_data.dataList[_feather1].name + " 깃털 X3";
        }
        // 두 칸이 같으면 중복된 종류를 먼저 묶고 남은 깃털은 다음 줄에 표시함
        else if (_feather1 == _feather2 && _feather1 != _feather3)
        {
            featherTxt = _birdinfo_data.dataList[_feather1].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[_feather3].name + " 깃털";
        }
        else if (_feather1 == _feather3 && _feather1 != _feather2)
        {
            featherTxt = _birdinfo_data.dataList[_feather1].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[_feather2].name + " 깃털";
        }
        else if (_feather2 == _feather3 && _feather2 != _feather1)
        {
            featherTxt = _birdinfo_data.dataList[_feather2].name + " 깃털 X2" + "\n" + _birdinfo_data.dataList[_feather1].name + " 깃털";
        }
        else
        {
            // 세 칸이 모두 다르면 장식 칸 순서를 유지해 한 줄에 한 종류씩 표시함
            featherTxt = _birdinfo_data.dataList[_feather1].name + " 깃털" + "\n" + _birdinfo_data.dataList[_feather2].name + " 깃털" + "\n" + _birdinfo_data.dataList[_feather3].name + " 깃털";
        }
        return featherTxt;
    }
}
