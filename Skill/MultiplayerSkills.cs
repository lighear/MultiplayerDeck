using System.Collections.Generic;

namespace MultiplayerDeck
{
    internal static class MultiplayerSkills
    {
        internal const string Teamwork = "S_Lucy_Multi_0";
        internal const string TeamworkPlus = "S_Lucy_Multi_1";
        internal const string Example = "B_Lian_Multi_0";
        internal static readonly Dictionary<string, string[]> ByCharacter = new Dictionary<string, string[]>
        {
            { "Hein", new[] { "S_Hein_Multi_0", "S_Hein_Multi_1" } },
            { "Lian", new[] { "S_Lian_Multi_0" } },
            { "Joey", new[] { "S_Joey_Multi_0", "S_Joey_Multi_1" } },
            { "Sizz", new[] { "S_Sizz_Multi_0" } },
            { "Priest", new[] { "S_Priest_Multi_0" } },
            { "Prime", new[] { "S_Prime_Multi_0" } },
            { "Trisha", new[] { "S_Trisha_Multi_0" } },
            { "MissChain", new[] { "S_MissChain_Multi_0" } },
            { "Azar", new[] { "S_Azar_Multi_0" } },
            { "ShadowPriest", new[] { "S_ShadowPriest_Multi_0" } },
            { "SilverStein", new[] { "S_SilverStein_Multi_0" } },
            { "Mement", new[] { "S_Mement_Multi_0" } },
            { "Ilya", new[] { "S_Ilya_Multi_0" } },
            { "Phoenix", new[] { "S_Phoenix_Multi_0" } },
            { "Queen", new[] { "S_Queen_Multi_0", "S_Queen_Multi_1" } },
            { "TW_Red", new[] { "S_TW_Red_Multi_0" } },
            { "TW_Blue", new[] { "S_TW_Blue_Multi_0" } },
            { "Control", new[] { "S_Control_Multi_0" } },
            { "Leryn", new[] { "S_Leryn_Multi_0" } },
            { "Momori", new[] { "S_Momori_Multi_0" } }
        };
    }
}
