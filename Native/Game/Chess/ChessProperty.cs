namespace FFF7RCore {
    using Effect;
    using System.Collections.Generic;

    public enum ChessType {
        Normal,
        Legend,
        Special
    }

    public class ChessProperty {
        public string CardCode;
        public string Name;
        public int Level;
        public int Cost;
        public ChessType Type = ChessType.Normal;
        public List<List<int>> PosEffect;
        public CardEffectEntry CardEffect;
        public CardEffectEntry CardEffectAlt;
        public bool SpecialEffect = false;
        public string Description;

        public Dictionary<Int2D, int> PosOffsetDict;
        public Dictionary<Int2D, int> CardOffsetDict;
        public ChessProperty() {}
        public ChessProperty(ChessProperty chessProperty){
            Type = chessProperty.Type;
            CardCode = chessProperty.CardCode;
            Name = chessProperty.Name;
            Level = chessProperty.Level;
            Cost = chessProperty.Cost;
            PosEffect = chessProperty.PosEffect;
            CardEffect = chessProperty.CardEffect;
            CardEffectAlt = chessProperty.CardEffectAlt;
            Description = chessProperty.Description;

            PosOffsetDict = chessProperty.PosOffsetDict;
            CardOffsetDict = chessProperty.CardOffsetDict;
        }
        public void Init()
        {
            if (PosEffect != null && PosEffect.Count > 0)
            {
                var posOffsetList = EffectsParser.ParseEffectsInRelative(PosEffect);
                PosOffsetDict = new Dictionary<Int2D, int>(posOffsetList);
            }

            if (CardEffect != null && CardEffect.Scope != null && CardEffect.Scope.Count > 0)
            {
                var cardOffsetList = EffectsParser.ParseEffectsInRelative(CardEffect.Scope);
                CardOffsetDict = new Dictionary<Int2D, int>(cardOffsetList);
            }
        }
    }
}