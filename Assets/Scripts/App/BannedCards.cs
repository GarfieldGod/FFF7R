using System.Collections.Generic;

public static class BannedCards
{
    static readonly HashSet<string> Set = new HashSet<string>
    {
        "Card066",
        "Card010","Card040","Card056","Card057","Card092","Card093","Card094","Card110","Card125",
        "Card039","Card051","Card052","Card054","Card060","Card118","Card143",
        // "Card069","Card071","Card085","Card098",
        "Card053","Card088","Card109","Card135",
        "Card142",
        "Card096","Card105",
    };
    public static bool Contains(string code) => !string.IsNullOrEmpty(code) && Set.Contains(code);
    public static int Count => Set.Count;
}