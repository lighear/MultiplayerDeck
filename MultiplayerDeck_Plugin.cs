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

        private static readonly int timeoutMaxFrame = 1800;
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
