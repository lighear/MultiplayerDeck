using ChronoArkMod;

namespace MultiplayerDeck
{
    internal static class Loc
    {
        internal static string Text(string key)
        {
            var info = ModManager.getModInfo("MultiplayerDeck")?.localizationInfo;
            if (info == null) return key;
            var text = info.SyetemLocalizationUpdate(key);
            if (text != key) return text;
            return info.MainFile.GetTranslation(key, "Chinese") ?? key;
        }

        internal static string Format(string key, params object[] values) =>
            string.Format(Text(key), values);
    }
}
