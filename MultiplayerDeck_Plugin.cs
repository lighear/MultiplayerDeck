using ChronoArkMod.Plugin;
using HarmonyLib;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeck_Plugin : ChronoArkPlugin
    {
        private Harmony harmony;

        public override void Initialize()
        {
            this.harmony = new Harmony(base.GetGuid());
            this.harmony.PatchAll();
            BuffSyncManager.RegisterChronoArkBuffs();
        }

        public override void Dispose()
        {
            this.harmony.UnpatchSelf();
        }

        public static bool IsMultiplayer => TogetherManager.ActiveLobby != null;
        public static bool IsLobbyOwner
        {
            get
            {
                return IsMultiplayer
                    && TogetherManager.ActiveLobby.IsOwner();
            }
        }
    }
}
