
using System;
using FFF7R.VFX;
using UnityEngine;

[Serializable]
public class CardFx
{
    [SerializeField] private CardAuraFX AuraFX;
    [SerializeField] private CardBanFX BanFX;

    int _auraFxActive = -1;
    public static readonly Color Purple = new Color(1, 0, 1, 1);
    public static readonly Color Green = new Color(0, 1, 84/255f, 1);
    public static readonly Color Blue = new Color(0, 92/255f, 153/255f, 1);

    public void SetAuraFx(bool active, Color color = default, bool immediately = false)
    {
        if (active)
        {
            if (_auraFxActive == 1) return;
            _auraFxActive = 1;
            AuraFX.tint = color;

            if (immediately) AuraFX.SnapOn(true);
            else AuraFX.SetOn(true);
        }
        else
        {
            if (_auraFxActive == 0) return;
            _auraFxActive = 0;

            if (immediately) AuraFX.SnapOn(false);
            else AuraFX.SetOn(false);
        }
    }

    public void SetBanFx(bool active)
    {
        if (BanFX.on == active) return;
        BanFX.SetOn(active);
    }

    public void PlayBanFxOnce(float seconds = 0)
    {
        BanFX.PlayFor();
    }
}