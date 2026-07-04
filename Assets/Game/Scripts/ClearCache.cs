using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ClearCache : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        if (!Caching.ClearCache())
        {
            Debug.LogWarning("Unity Cache 清理失败，可能有资源正在使用。");
        }
        else
        {
            Debug.Log("Unity Cache 已清理。");
        }
    }

    // Update is called once per frame
    void Update()
    {

    }
}
