using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FFF7R;
using FFF7R.Localization;

public class CardFace : MonoBehaviour
{
    [Header("卡面设置")]
    [SerializeField] private Image BackGroundImage;
    [SerializeField] private Image CardImage;
    [SerializeField] private Image BorderImage;
    [Header("名字")]
    [SerializeField] private TextMeshProUGUI NameText;
    [Header("威力")]
    [SerializeField] private PowerNumDisplay PowerText;
    [Header("消耗")]
    [SerializeField] private GridLayoutGroup CostPanel;
    [SerializeField] private Image costCellPrefab;
    [SerializeField] private Sprite costSprite, coverSprite;
    [Header("效果范围")]
    [SerializeField] private Image effectIcon;
    [SerializeField] private GridLayoutGroup GridPanel;
    [SerializeField] private GridCellOnCard gridCellPrefab;
    private GridCellOnCard[,] gridCells = null;

    private static readonly string CardFrameBoardNormal = "U_CardGame_CardFrame_Board_Normal_Radius";
    private static readonly string CardFrameBoardSpecial = "U_CardGame_CardFrame_Board_Special_Radius";
    private static readonly string CardFrameHandNormal = "U_CardGame_CardFrame_Hand_Normal_Radius";
    private static readonly string CardFrameHandSpecial = "U_CardGame_CardFrame_Hand_Special_Radius";
    private string _cardCode;
    private Image[] _costCells;

    private SpriteBinder character;
    private SpriteBinder frame;

    void EnsureInited()
    {
        if (character == null) character = new SpriteBinder(CardImage);
        if (frame == null) frame = new SpriteBinder(BorderImage);
    }

    void Awake() => EnsureInited();

    public void SetCardInHand(CardDefView cardDef, PlayerSeat seat)
    {
        if (_cardCode == cardDef.CardCode) return;
        EnsureInited();

        effectIcon.enabled = cardDef.EffectScope != null;

        NameText.enabled = true;
        SetCardData(cardDef);

        SetSprite(cardDef, false);
        SetPlayerSeat(seat);
        _cardCode = cardDef.CardCode;
    }

    public void SetCardOnBoard(string cardCode, PlayerSeat seat)
    {
        if (_cardCode == cardCode) return;
        EnsureInited();

        var def = App.Cards.Get(cardCode);
        effectIcon.enabled = def.EffectScope != null;

        NameText.enabled = false;

        SetSprite(def, true);
        SetPlayerSeat(seat);
        _cardCode = cardCode;
    }

    public void SetPower(int power)
    {
        PowerText.SetNumber(power);
    }

    private void SetPlayerSeat(PlayerSeat seat)
    {
        if (seat == PlayerSeat.Player)
        {
            BackGroundImage.color = new Color(100/255f, 165/255f, 1, 1);
        }
        else if (seat == PlayerSeat.Rival)
        {
            BackGroundImage.color = new Color(1, 50/255f, 50/255f, 1);
        }
    }

    private void SetCardData(CardDefView cardData)
    {
        if (cardData == null)
        {
            Debug.LogError("Card data is null");
            return;
        }

        PowerText.SetNumber(cardData.Level);
        NameText.text = Loc.CardName(cardData.CardCode);
        SetCost(cardData.Cost);
        SetScope(cardData);
    }

    private void SetSprite(CardDefView def, bool onBoard = false)
    {
        bool ad = def.Type == CardType.Advance;
        string cardFrame = onBoard ? 
            ad ? CardFrameBoardSpecial : CardFrameBoardNormal : 
            ad ? CardFrameHandSpecial : CardFrameHandNormal;
        frame.Set(cardFrame);

        character.Set(def.CardCode);
    }

    void EnsureCostCells(int need)
    {
        if (_costCells == null) _costCells = new Image[0];
        if (_costCells.Length >= need) return;

        int old = _costCells.Length;
        var grown = new Image[need];
        System.Array.Copy(_costCells, grown, old);
        for (int i = old; i < need; i++)
        {
            grown[i] = Instantiate(costCellPrefab, CostPanel.transform);
            grown[i].gameObject.SetActive(false);
        }
        _costCells = grown;
    }

    void SetCost(int cost)
    {
        bool cover = cost <= 0;
        int count  = cover ? 1 : cost;

        EnsureCostCells(count);

        Sprite s = cover ? coverSprite : costSprite;
        for (int i = 0; i < _costCells.Length; i++)
        {
            bool on = i < count;
            _costCells[i].gameObject.SetActive(on);
            if (on) _costCells[i].sprite = s;
        }
    }

    void SetScope(CardDefView cardData)
    {
        EnsureGrids();

        ApplyPattern(cardData.PosEffect,  cardData.EffectScope);

        gridCells[2,2].SetState(GridCellOnCard.State.Center);
    }

    void ApplyPattern(GridPattern pe, GridPattern ce)
    {
        if (pe != null)
        {
            for (int y = 0; y < pe.Height; y++)
                for (int x = 0; x < pe.Width; x++)
                {
                    bool hasPosEffect = pe[x, y] != 0;
                    bool hasCardEffect = ce != null && ce[x, y] != 0;
                    GridCellOnCard.State state = GridCellOnCard.State.Empty;
                    if (hasPosEffect && !hasCardEffect) state = GridCellOnCard.State.PosEffect;
                    else if (!hasPosEffect && hasCardEffect) state = GridCellOnCard.State.CardEffect;
                    else if (hasPosEffect && hasCardEffect) state = GridCellOnCard.State.PosEffectAndCardEffect;

                    gridCells[x, y].SetState(state);
                }
        }
    }

    public void EnsureGrids()
    {
        if (gridCells != null)
        {
            foreach(var cell in gridCells)
            {
                cell.Init();
            }
            return;
        }

        gridCells = new GridCellOnCard[5, 5];
        for(int x = 0; x < 5; x++)
        {
            for(int y = 0; y < 5; y++)
            {
                GridCellOnCard cell = Instantiate(gridCellPrefab, GridPanel.transform);
                gridCells[y, x] = cell;
                cell.Init();
            }
        }
        gridCells[2,2].SetState(GridCellOnCard.State.Center);
    }
}
