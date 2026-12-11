using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FFF7R.Localization;
using JetBrains.Annotations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PassTurnButton : MonoBehaviour
{
    [Header("按钮")]
    [SerializeField] private VisibilityButton passButton;
    [SerializeField] private Image passFxImage;
    [SerializeField] private float passFxTime = 0.5f;
    [SerializeField] private float passFxScale = 1.2f;

    [Header("提示")]
    [SerializeField] private TMP_Text passTipText;
    [SerializeField] private CanvasGroup passTipImage;
    [SerializeField] private float tipBreathTime = 1.5f;
    [SerializeField] private float tipBreathMinAlpha = 0.8f;

    private RectTransform passFxRT;
    bool _tipOn = false;

    public event Action OnClick;

    private void Awake()
    {
        if (passFxImage != null) passFxRT = passFxImage.rectTransform;
        passButton.OnClick += OnButtonClick;
    }

    private void OnDestroy()
    {
        passButton.OnClick -= OnButtonClick;
    }

    private void Start() => ResetState();

    public void ActiveButton(bool active) => passButton.Active(active);

    public void PlayButtonFx()
    {
        if (passFxImage == null) return;

        passFxRT?.DOKill(); passFxImage?.DOKill();
        passFxRT.localScale = Vector3.one;
        passFxImage.SetAlpha(1);

        passFxRT.DOScale(passFxScale, passFxTime)
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject);
        passFxImage.DOFade(0, passFxTime)
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject);
    }

    public void ShowTip(string key)
    {
        if (passTipImage == null) return;
        if (_tipOn) return;
        _tipOn = true;
        passTipText.text = Loc.T(key);

        passTipImage.DOKill();
        passTipImage.SetAlpha(1);

        passTipImage.DOFade(tipBreathMinAlpha, tipBreathTime)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
    }

    public void HideTip()
    {
        if (passTipImage == null) return;
        _tipOn = false;
        passTipImage?.DOKill();
        passTipImage.SetAlpha(0);
    }

    public void ResetState()
    {
        if (passFxImage != null)
        {
            passFxRT?.DOKill(); passFxImage?.DOKill();
            passFxRT.localScale = Vector3.one;
            passFxImage.SetAlpha(0);
        }
        passButton?.Active(false);
        HideTip();
    }

    void OnButtonClick()
    {
        AudioDirector.I?.Pass();
        OnClick?.Invoke();
    }
}
