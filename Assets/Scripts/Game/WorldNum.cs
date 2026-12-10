using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WorldNum : MonoBehaviour
{
    [SerializeField] SpriteRenderer sign;
    [SerializeField] Sprite plusSprite, minusSprite;
    [SerializeField] Sprite[] digitSprites; // 0..9
    [SerializeField] float spacing = 0f;
    [SerializeField] float digitWidth = 0.4f;
    [SerializeField] int sortingOrder = 3;

    readonly List<SpriteRenderer> _digits = new List<SpriteRenderer>();
    int _layoutCount = -1;
    int _value = int.MinValue;
    float _signX;
    
    public int Value => _value;

    public void SetNumber(int value)
    {
        if (value == _value) return;
        _value = value;

        Render(value);
    }

    public void SetAlpha(float a)
    {
        foreach (var d in _digits) d.color = new Color(1f, 1f, 1f, a);
        if (sign) sign.color = new Color(1f, 1f, 1f, a);
    }

    void Render(int v)
    {
        string s = Mathf.Abs(v).ToString();

        EnsureLayout(s.Length);

        for (int i = 0; i < s.Length; i++)
        {
            int idx = s[i] - '0';
            if (idx < 0 || idx >= digitSprites.Length) continue;
            _digits[i].sprite  = digitSprites[idx];
            _digits[i].enabled = true;
        }
        for (int i = s.Length; i < _digits.Count; i++) _digits[i].enabled = false;

        if (sign)
        {
            sign.sprite = v < 0 ? minusSprite : plusSprite;
            sign.sortingOrder = sortingOrder;
            var t = sign.transform;
            t.localPosition = new Vector3(_signX, 0f, 0f);
        }
    }

    void EnsureLayout(int count)
    {
        if (count == _layoutCount) return;
        _layoutCount = count;

        float signW     = sign ? digitWidth : 0f;
        float totalW    = count * digitWidth + (count - 1) * spacing
                        + (sign ? signW + spacing : 0f);

        _signX = -totalW * 0.5f + signW * 0.5f;
        float startX = -totalW * 0.5f + (sign ? signW + spacing : 0f)
                     + digitWidth * 0.5f;

        while (_digits.Count < count)
        {
            var go = new GameObject($"Digit_{_digits.Count}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            _digits.Add(sr);
        }

        for (int i = 0; i < count; i++)
        {
            var t = _digits[i].transform;
            t.localPosition = new Vector3(startX + i * (digitWidth + spacing), 0f, 0f);
        }
    }
}
