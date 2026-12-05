using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CardUISlot : MonoBehaviour
{
    [SerializeField] private CardUI cardUI;
    [SerializeField] private TMP_Text currentNumText;
    [SerializeField] private TMP_Text maxNumText;
    [SerializeField] private TMP_Text lineText;
    [SerializeField] private Image Mask;
    [SerializeField] private float maskAlpha = 0.8f;

    bool _deckMode = true;

    public string CardCode { get; private set; }
    public CardUI Visual => cardUI;

    public event Action<string> Clicked;
    public event Action<CardUISlot, string> Hovered;

    private readonly static Color TextColor = new Color(176/255f, 139/255f, 83/255f, 1);
    int _lastCur = int.MinValue, _lastMax = int.MinValue;

    void Awake()
    {
        if (cardUI != null)
        {
            cardUI.Clicked  += HandleCardClicked;
            cardUI.Selected += HandleCardHovered;
        }
        ApplyMode();
    }

    void OnDestroy()
    {
        if (cardUI != null)
        {
            cardUI.Clicked  -= HandleCardClicked;
            cardUI.Selected -= HandleCardHovered;
        }
    }

    void HandleCardClicked(string code)
    {
        if (string.IsNullOrEmpty(code)) return;
        Clicked?.Invoke(code);
    }

    void HandleCardHovered(string code) => Hovered?.Invoke(this, code);

    public void Bind(string cardCode)
    {
        CardCode = cardCode;
        cardUI.Bind(cardCode);

        _lastCur = int.MinValue;
        _lastMax = int.MinValue;
    }

    public void SetNum(int currentNum, int maxNum)
    {

        bool curChanged = currentNum != _lastCur;
        bool maxChanged = maxNum != _lastMax;
        if (!curChanged && !maxChanged) return;

        if (curChanged)
        {
            _lastCur = currentNum;
            currentNumText.text = _deckMode ? currentNum.ToString() : $"x{currentNum}";
            if (currentNum == 0) { currentNumText.color = Color.gray; UIUtils.SetAlpha(Mask, maskAlpha); }
            else { currentNumText.color = TextColor;  UIUtils.SetAlpha(Mask, 0); }
        }

        if (maxChanged)
        {
            _lastMax = maxNum;
            if (!_deckMode) maxNumText.text = maxNum.ToString();
        }
    }

    public void ShowMax(bool showMax)
    {
        if (_deckMode == showMax) return;

        _deckMode = showMax;
        ApplyMode();

        _lastCur = int.MinValue;
        _lastMax = int.MinValue;
    }

    void ApplyMode()
    {
        if (maxNumText != null) maxNumText.gameObject.SetActive(_deckMode);
        if (lineText != null) lineText.gameObject.SetActive(_deckMode);
    }
}
