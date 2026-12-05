using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CardPage : UIPanel
{
    [Header("查看页")]
    [SerializeField] CardDeckViewer viewer;
    protected override void OnShown() => Flush();
    public void Flush() => viewer.ShowDeck(App.Save.CurrentDeckIndex);
}