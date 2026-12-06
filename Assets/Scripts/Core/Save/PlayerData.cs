using System.Collections.Generic;
using System.Linq;
using FFF7R.Adapter;

public sealed class PlayerData
{
    SaveData _data;
    bool _dirty;

    List<string> _unlockAll;

    public bool DebugUnlockAll { get; set; }

    public string Username {
        get {
            return _data.username;
        }
        set {
            _data.username = value;
            _dirty = true;
        }
    }

    public int UserLevel {
        get {
            return _data.userLevel;
        }
        set {
            _data.userLevel = value;
            _dirty = true;
        }
    }

    public string CurrentRegionId {
        get {
            return _data.currentRegionId;
        }
        set {
            _data.currentRegionId = value;
            _dirty = true;
        }
    }

    public string CurrentLevelId {
        get {
            return _data.currentLevelId;
        }
        set {
            _data.currentLevelId = value;
            _dirty = true;
        }
    }

    public int CurrentDeckIndex {
        get {
            return _data.cardData.CurrentDeckIndex;
        }
        set {
            _data.cardData.CurrentDeckIndex = value;
            _dirty = true;
        }
    }

    public IReadOnlyList<string> OwnedCards {
        get
        {
            if (DebugUnlockAll) return UnlockAllCard();
            else return _data.cardData.OwnedCards;
        }
    }

    public IReadOnlyList<string> CardDeck(int index) => _data.cardData.GetDeck(index);

    public void Load()
    {
        _data = SaveStore.Load();
        if (!_data.Initialized) {
            _data.Initialized = true;
            SeedNewPlayer();
        }
    }

    void SeedNewPlayer()
    {
        var all = App.Cards.AllCodes;
        var firstDeck = new List<string>(DeckRules.DECK_SIZE);
        for (int i = 0; i < all.Count && i < 25; i++)
        {
            var code = all[i];
            if (!_data.cardData.ObtainCard(code)) continue;
            if (firstDeck.Count < DeckRules.DECK_SIZE) firstDeck.Add(code);
        }

        SetDeck(0, firstDeck);

        CurrentRegionId = "Grasa";
        CurrentLevelId = "Grasa_01";
        Username = "Cloud";
        UserLevel = 1;

        _dirty = true;
        Flush();
    }

    public bool SetDeck(int index, List<string> cards)
    {
        bool ret = _data.cardData.SetDeck(index, cards);
        if (ret) _dirty = true;
        return ret;
    }

    public bool IsOwned(string code) =>
        DebugUnlockAll || OwnedCards.Contains(code);

    public void ObtainCard(string code)
    {
        if (string.IsNullOrEmpty(code)) return;
        if (!App.VerifyCardCode(code)) return;

        if (_data.cardData.ObtainCard(code))
            _dirty = true;
    }

    public bool IsCleared(string levelId) => _data.clearedLevels.Contains(levelId);

    public void MarkCleared(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return;
        if (_data.clearedLevels.Contains(levelId)) return;
        _data.clearedLevels.Add(levelId);
        _dirty = true;
    }

    public bool Flush()
    {
        if (!_dirty) return true;
        if (!SaveStore.Save(_data)) return false;
        _dirty = false;
        return true;
    }

    IReadOnlyList<string> UnlockAllCard()
    {
        if (_unlockAll == null)
        {
            _unlockAll = new List<string>();
            foreach (var code in App.Cards.AllCodes)
            {
                if (App.VerifyCardCode(code))
                    for (int i = 0; i < DeckRules.MaxCount(code); i++)
                    {
                        _unlockAll.Add(code);
                    }
            }
        }
        return _unlockAll.AsReadOnly();
    }
}
