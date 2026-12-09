// Assets/Scripts/Game/Board/CellHintView.cs
using UnityEngine;

public class CellHintView : MonoBehaviour
{
    static readonly Color Negative = new Color(1, 0, 1, 1);
    static readonly Color Positive = new Color(0, 1, 84/255f, 1);

    [SerializeField] SpriteRenderer frame;
    [SerializeField] float frameAlpha = 0.8f;
    [SerializeField] Color _ceColor = Color.white;
    [SerializeField] Color _peColor = Color.white;

    [Header("可落角标")]
    [SerializeField] CellHintCanPlace corner;

    [Header("死亡动画")]
    [SerializeField] GameObject deathFx;

    [Header("增益数值")]
    [SerializeField] CellHintBuffNum numRoot;

    int _key = -1;

    void Awake()
    {
        if (frame) { frame.enabled = false; }
        if (numRoot) numRoot.Hide();
        if (corner) corner.SetActive(false);
        if (deathFx) deathFx.SetActive(false);
    }

    public void Apply(in CellHint h)
    {
        if (h.key == _key) return;
        _key = h.key;

        bool canPlace  = h.canPlace && !h.cardEffected && !h.posEffected;
        bool ce = h.cardEffected;
        bool pe  = h.posEffected && !h.cardEffected;

        bool showFrame = ce || pe || canPlace;

        frame.enabled = showFrame;
        if (canPlace) frame.color = corner.Color.WithAlpha(frameAlpha);
        if (pe) frame.color = _peColor.WithAlpha(frameAlpha);
        if (ce)
        {
            if (h.tint > 0) frame.color = Positive.WithAlpha(frameAlpha);
            else if (h.tint < 0) frame.color = Negative.WithAlpha(frameAlpha);
            else frame.color = _ceColor.WithAlpha(frameAlpha);
        }

        if (corner) corner.SetActive(h.canPlace);

        // 数值
        if (numRoot != null)
        {
            bool showNum = h.showNumber && h.buffNumber != 0;
            if (showNum) numRoot.Show(h.buffNumber);
            else numRoot.Hide();   
        }

        if (deathFx) deathFx.SetActive(h.hasDeath);
    }

    public void Clear() => Apply(CellHint.None);
}
