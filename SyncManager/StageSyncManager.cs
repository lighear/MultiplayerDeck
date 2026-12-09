using DarkTonic.MasterAudio;
using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using TileTypes;
using UnityEngine;
using Object = UnityEngine.Object;
using Vector2 = UnityEngine.Vector2;

namespace MultiplayerDeck
{
    public class StageSyncManager
    {
        private static StageSyncManager _instance;
        public static StageSyncManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new StageSyncManager();
                }
                return _instance;
            }
        }

        public bool bossClear;
        public bool forceNextStage;

        public void Initialize()
        {
            bossClear = false;
            VoteManager.Instance.AbortAllVotes();
        }

        public void Tick()
        {
            StageMapTransfer.Tick();
            SharedBossEvents.Tick();
            FieldBattleLaunch.Tick();
            VoteManager.Instance.ResumeTravel();
        }

        public bool EnterCourtyard()
        {
            var field = FieldSystem.instance;
            var save = PlayData.TSavedata;
            if (field == null || save?.Party == null || save.Party.Count == 0 || save.GameStarted) return false;
            VoteManager.Instance.syncing = true;
            Initialize();
            var door = MultiplayerDeck_Plugin.IsLobbyOwner ? Object.FindObjectOfType<Door>() : null;
            if (door != null)
            {
                forceNextStage = true;
                try { door.Trigger(); }
                finally { forceNextStage = false; }
                return true;
            }
            // Recruitment can finish in the Ark before the physical door is active.
            field.StageStart(GDEItemKeys.Stage_Stage1_1);
            return true;
        }

        public bool GotoNextStage(bool crimson = false, bool azar = false)
        {
            if (FieldBattleLaunch.BlocksTravel) return false;
            Action enter = null;
            if (crimson)
            {
                var wall = Object.FindObjectOfType<RedWall>();
                if (wall != null && !VoteManager.WildernessVisited) enter = wall.Enter;
            }
            else if (azar)
            {
                var camp = StageSystem.instance?.Map?.MainCamp;
                if (camp != null) enter = camp.NextMap_Master;
            }
            else if (StageSystem.instance?.Map?.StageData?.Key == GDEItemKeys.Stage_Stage_Crimson_2)
            {
                // This map uses the field exit button. A peer following a published
                // camp runs the native camp transition even if its story flags differ.
                if (StageMapTransfer.Incoming?.StageKey == GDEItemKeys.Stage_Stage2_Camp)
                    enter = FieldSystem.instance.NextStage;
                else
                    enter = FieldSystem.instance.ReturnArkButton;
            }
            else
            {
                var camp = StageSystem.instance?.Map?.MainCamp;
                var boss = Object.FindObjectOfType<MiniBossObject>();
                var door = Object.FindObjectOfType<Door>();
                if (camp != null) enter = camp.NextMap;
                else if (boss != null) enter = boss.GoCamp;
                else if (Object.FindObjectOfType<Stage1Events>() != null) enter = FieldSystem.instance.ReturnArkButton;
                else if (door != null) enter = door.Trigger;
            }

            if (enter == null) return false;
            VoteManager.Instance.syncing = true;
            Initialize();
            forceNextStage = true;
            try { enter(); }
            finally { forceNextStage = false; }
            return true;
        }

        public void MonsterClear(Vector2 Pos)
        {
            if (StageSystem.instance.Map == null 
                || StageSystem.instance.Map.MapObject == null
                || Pos.x >= StageSystem.instance.Map.MapObject.GetLength(0)
                || Pos.y >= StageSystem.instance.Map.MapObject.GetLength(1)
                || StageSystem.instance.Map.EventTileList == null)
            {
                Debug.LogError("[StageSyncManager] Monster Tile Delete Failed.");
                return;
            }
            StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y].Info.Type = new Road();
            StageSystem.instance.Map.EventTileList.Remove(StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y]);
            StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y].Info.Cursed = false;
            if (StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y].MonsterEffect != null)
            {
                var particles = StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y].MonsterEffect.GetComponentInChildren<ParticleSystem>();
                if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Object.Destroy(StageSystem.instance.Map.MapObject[(int)Pos.x, (int)Pos.y].MonsterEffect);
            }
            StageSystem.instance.UpdateMove();
        }

        public void BossClear()
        {
            var m = UnityEngine.Object.FindObjectOfType<MiniBossObject>();
            if (m != null)
            {
                m.BossClear = true;
                return;
            }
            var s = UnityEngine.Object.FindObjectOfType<Stage1Events>();
            if (s != null)
            {
                s.BossClear = true;
                return;
            }
            Debug.LogError("[StageSyncManager] Boss Object Not Found.");
        }
    }
}
