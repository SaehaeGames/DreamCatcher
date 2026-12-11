using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class FeatherDrop : MonoBehaviour
{
    public int decoNum;
    private bool isEmpty;

    private void Start()
    {
        isEmpty = true;
    }

    public void SetIsEmpty(bool _isEmpty)
    {
        isEmpty = _isEmpty;
    }

    public bool GetIsEmpty()
    {
        return isEmpty;
    }
}
