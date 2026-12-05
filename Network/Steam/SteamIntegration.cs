using System;
using Steamworks;
using UnityEngine;

namespace MultiplayerDeck.Network
{
	public class SteamIntegration : ILobbyService
	{
		private static readonly int maxPlayersCount = 4;

		public static int channel;

		public static RemotePlayer GetPlayer(CSteamID steamID)
		{
			foreach (RemotePlayer player in TogetherManager.players)
			{
				if (player.steamUser == steamID)
				{
					return player;
				}
			}
			return null;
		}

		public RemotePlayer MakeCurrentUser()
		{
			return new RemotePlayer(SteamUser.GetSteamID());
		}

		public void CreateLobby()
		{
			SteamMatchmaking.CreateLobby((ELobbyType)2, maxPlayersCount);
		}

		public void SetLobbyPrivate(bool priv)
		{
			if (priv)
			{
				SteamMatchmaking.SetLobbyType(TogetherManager.currentLobby.GetID(), (ELobbyType)1);
			}
			else
			{
				SteamMatchmaking.SetLobbyType(TogetherManager.currentLobby.GetID(), (ELobbyType)2);
			}
		}

		public void GetLobbies()
		{
			SteamMatchmaking.AddRequestLobbyListDistanceFilter((ELobbyDistanceFilter)3);
			SteamMatchmaking.RequestLobbyList();
		}

		// Reliable broadcasts travel through the room owner. The envelope binds each
		// packet to its lobby and keeps the original sender across the second hop.
		private const int HeaderSize = sizeof(ulong) * 2;
		private static readonly int combatRequestId = MessageHash.Compute(typeof(Messages.EnemyCombatRequest).FullName);

		public void GetPacket(Packet packet)
		{
			packet.Clear();
			var lobby = TogetherManager.currentLobby;
			if (lobby == null) return;
			var local = TogetherManager.currentUser.steamUser;
			while (SteamNetworking.IsP2PPacketAvailable(out uint size, channel))
			{
				var frame = new byte[size];
				if (!SteamNetworking.ReadP2PPacket(frame, size, out uint read, out CSteamID from, channel)) return;
				if (read < HeaderSize + sizeof(int) || BitConverter.ToUInt64(frame, 0) != lobby.steamID.m_SteamID) continue;

				var origin = new CSteamID(BitConverter.ToUInt64(frame, sizeof(ulong)));
				if (origin == local) continue;
				bool host = local == lobby.ownerID;
				if (host ? origin != from : from != lobby.ownerID) continue;
				var sender = GetPlayer(origin);
				if (sender == null) continue;

				if (host && BitConverter.ToInt32(frame, HeaderSize) != combatRequestId) BroadcastFromHost(frame, origin);
				var data = new byte[read - HeaderSize];
				Buffer.BlockCopy(frame, HeaderSize, data, 0, data.Length);
				packet.Set(sender, data);
				return;
			}
		}

		public void SendPacket(byte[] data) => SendPacketTo(data, 0);

		internal void SendPacketTo(byte[] data, ulong recipient)
		{
			var lobby = TogetherManager.currentLobby;
			var local = TogetherManager.currentUser.steamUser;
			var frame = new byte[HeaderSize + data.Length];
			Buffer.BlockCopy(BitConverter.GetBytes(lobby.steamID.m_SteamID), 0, frame, 0, sizeof(ulong));
			Buffer.BlockCopy(BitConverter.GetBytes(local.m_SteamID), 0, frame, sizeof(ulong), sizeof(ulong));
			Buffer.BlockCopy(data, 0, frame, HeaderSize, data.Length);
			if (local == lobby.ownerID && recipient != 0) SendTo(new CSteamID(recipient), frame);
			else if (local == lobby.ownerID) BroadcastFromHost(frame, local);
			else SendTo(lobby.ownerID, frame);
		}

		private static void BroadcastFromHost(byte[] frame, CSteamID origin)
		{
			foreach (var player in TogetherManager.players)
			{
				var recipient = player.steamUser;
				if (recipient != TogetherManager.currentUser.steamUser && recipient != origin)
					SendTo(recipient, frame);
			}
		}

		private static void SendTo(CSteamID recipient, byte[] frame)
		{
			if (!SteamNetworking.SendP2PPacket(recipient, frame, (uint)frame.Length, EP2PSend.k_EP2PSendReliable, channel))
				Debug.LogWarning("[Steam] Could not queue packet to " + recipient + " (" + frame.Length + " bytes)");
		}

		public void MessageUser(RemotePlayer player)
		{
			SteamFriends.ActivateGameOverlayToUser("Chat", player.steamUser);
		}
	}
}
