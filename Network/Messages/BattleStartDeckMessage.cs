using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    /// <summary>
    /// 战斗开始时的牌组同步消息。
    /// 客户端发送时 IsDto=false，携带 SkillList；房主发送合并后的牌组时 IsDto=true，携带 SkillDTOList。
    /// </summary>
    public class BattleStartDeckMessage : NetworkMessage
    {
        public bool IsDto;
        public List<Skill> Deck;
        public List<SkillNetworkDTO> DeckDto;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(IsDto);
            if (IsDto)
                SkillSerializer.SkillDTOListSerialize(bw, DeckDto ?? new List<SkillNetworkDTO>());
            else
                SkillSerializer.SkillListSerialize(bw, Deck ?? new List<Skill>());
        }

        public override void Deserialize(BinaryReader br)
        {
            IsDto = br.ReadBoolean();
            DeckDto = SkillSerializer.SkillDTOListDeserialize(br);
        }

        public override void Handle(RemotePlayer sender)
        {
            Debug.Log("[DeckSync] Received BattleStartDeck. IsOwner=" + NetworkHelper.IsLobbyOwner());
            if (NetworkHelper.IsLobbyOwner())
            {
                if (!IsDto) BattleSyncManager.Instance.ReceiveDeckContribution(sender, DeckDto);
            }
            else
            {
                if (IsDto && sender != null && sender.IsUser(TogetherManager.ActiveLobby.ownerID))
                    BattleSyncManager.Instance.ReceiveCombinedDeck(sender, DeckDto?.ConvertAll(SkillSerializer.CreateSkillFromDTO).FindAll(card => card != null));
            }
        }
    }
}
