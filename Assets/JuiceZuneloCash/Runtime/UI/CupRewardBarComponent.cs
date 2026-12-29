using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CupRewardBarComponent : MonoBehaviour
{
    private static int Index = 0;

    public int CurIndex = 0;
    // Start is called before the first frame update
    void Start()
    {
        CurIndex = Index;
        Index++;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
