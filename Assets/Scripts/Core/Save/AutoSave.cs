using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AutoSave : MonoBehaviour
{

    void Awake()
    {
        foreach (var code in App.Cards.AllCodes)
        {
            GameAssets.Sprites.Request(code, null);
        }
    }

    void Update()
    {
        App.Save.Flush();
    }
}
