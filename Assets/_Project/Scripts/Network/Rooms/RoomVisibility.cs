using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ColdChain.Rooms
{
    /// <summary>
    /// 旧版 Mirror 的项目内房间可见性实现。RuntimeRoomId 只存在于服务端，客户端无需知道；
    /// 观察者集合只包含连接身份与对象处于同一房间的连接。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkIdentity))]
    public sealed class RoomVisibility : NetworkVisibility
    {
        private static readonly Dictionary<Guid, HashSet<RoomVisibility>> Rooms =
            new Dictionary<Guid, HashSet<RoomVisibility>>();

        private Guid roomId;

        public Guid RoomId => roomId;

        [Server]
        public void SetRoomId(Guid value)
        {
            if (roomId == value)
            {
                return;
            }

            Unregister();
            roomId = value;
            Register();
            if (netIdentity != null && netIdentity.netId != 0)
            {
                RebuildRoom(value);
                netIdentity.RebuildObservers(false);
            }
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Register();
            // 不要在 NetworkIdentity.OnStartServer 的调用栈里重建观察者。
            // 旧版 Mirror 随后还会执行首次 RebuildObservers(true)，此处抢先重建会产生
            // 重入的 SpawnMessage，可能让客户端错过本地玩家归属和 OnStartLocalPlayer。
        }

        /// <summary>
        /// 玩家成功绑定到连接后再刷新整个房间。此时 connection.identity、owner 和首次
        /// Spawn 均已完成，可以安全地让新玩家看到已有对象，并让已有玩家看到新玩家。
        /// </summary>
        [Server]
        public void RebuildRoomObservers()
        {
            RebuildRoom(roomId);
        }

        public override void OnStopServer()
        {
            Guid previous = roomId;
            Unregister();
            RebuildRoom(previous);
            base.OnStopServer();
        }

        public override bool OnCheckObserver(NetworkConnection connection)
        {
            if (roomId == Guid.Empty || connection == null || connection.identity == null)
            {
                return false;
            }

            RoomVisibility playerVisibility = connection.identity.GetComponent<RoomVisibility>();
            return playerVisibility != null && playerVisibility.roomId == roomId;
        }

        public override void OnRebuildObservers(HashSet<NetworkConnection> observers, bool initialize)
        {
            if (roomId == Guid.Empty || !Rooms.TryGetValue(roomId, out HashSet<RoomVisibility> members))
            {
                return;
            }

            foreach (RoomVisibility member in members)
            {
                if (member != null && member.netIdentity != null && member.netIdentity.connectionToClient != null)
                {
                    observers.Add(member.netIdentity.connectionToClient);
                }
            }
        }

        private void Register()
        {
            if (!NetworkServer.active || roomId == Guid.Empty)
            {
                return;
            }

            if (!Rooms.TryGetValue(roomId, out HashSet<RoomVisibility> members))
            {
                members = new HashSet<RoomVisibility>();
                Rooms.Add(roomId, members);
            }

            members.Add(this);
        }

        private void Unregister()
        {
            if (roomId == Guid.Empty || !Rooms.TryGetValue(roomId, out HashSet<RoomVisibility> members))
            {
                return;
            }

            members.Remove(this);
            if (members.Count == 0)
            {
                Rooms.Remove(roomId);
            }
        }

        private static void RebuildRoom(Guid value)
        {
            if (value == Guid.Empty || !Rooms.TryGetValue(value, out HashSet<RoomVisibility> members))
            {
                return;
            }

            foreach (RoomVisibility member in members)
            {
                if (member != null && member.netIdentity != null && member.netIdentity.netId != 0)
                {
                    member.netIdentity.RebuildObservers(false);
                }
            }
        }
    }
}
