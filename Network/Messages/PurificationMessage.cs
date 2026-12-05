using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.Purfication))]
    public sealed class PurificationMessage : NetworkMessage
    {
        private int x, y, generation;
        private string stage;
        private static Vector2? remoteCenter;
        internal static bool Clearing { get; private set; }

        public override void Serialize(BinaryWriter w)
        {
            w.Write(stage); w.Write(generation); w.Write(x); w.Write(y);
        }

        public override void Deserialize(BinaryReader r)
        {
            stage = r.ReadString(); generation = r.ReadInt32(); x = r.ReadInt32(); y = r.ReadInt32();
        }

        public override void Handle(RemotePlayer sender)
        {
            var system = StageSystem.instance;
            var map = system?.Map;
            if (TogetherManager.ActiveLobby == null || sender == null || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser)) ||
                map?.MapObject == null || map.StageData.Key != stage || generation != StageMapTransfer.CurrentGeneration ||
                x < 0 || y < 0 || x >= map.MapObject.GetLength(0) || y >= map.MapObject.GetLength(1)) return;
            remoteCenter = new Vector2(x, y);
            try { system.Purfication(); }
            finally { remoteCenter = null; }
        }

        private static void Prefix() => Clearing = MultiplayerDeck_Plugin.IsMultiplayer;
        private static void Finalizer() => Clearing = false;
        private static void Postfix(StageSystem __instance)
        {
            if (Clearing && !remoteCenter.HasValue)
                MessageDispatcher.Send(new PurificationMessage {
                    stage = __instance.Map.StageData.Key, generation = StageMapTransfer.CurrentGeneration,
                    x = (int)__instance.PlayerPos.x, y = (int)__instance.PlayerPos.y
                });
        }

        // The original method clears eligible tiles and rolls one local reward bundle.
        private static Vector2 Center(StageSystem system) => remoteCenter ?? system.PlayerPos;
        private static List<Vector2> AvailableTiles(List<Vector2> tiles)
        {
            // A host can still be on the map while teammates are loading this encounter.
            if (Clearing) tiles.RemoveAll(FieldBattleLaunch.ReservedNode);
            return tiles;
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(StageSystem), nameof(StageSystem.PlayerPos));
            var range = AccessTools.Method(typeof(MapTile), nameof(MapTile.MapRange), new[] { typeof(Vector3), typeof(int), typeof(Vector2) });
            foreach (var instruction in instructions)
            {
                if (instruction.LoadsField(field))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(PurificationMessage), nameof(Center));
                }
                yield return instruction;
                if (instruction.Calls(range))
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PurificationMessage), nameof(AvailableTiles)));
            }
        }
    }
}
