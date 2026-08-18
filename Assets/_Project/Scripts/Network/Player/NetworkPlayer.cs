using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    /// <summary>
    /// 客户端与服务端共享的最小网络玩家组件。
    /// 服务端在玩家生成时记录其 Mirror 连接 ID，并通过 SyncVar 将该标识同步到所有客户端；
    /// 客户端收到对象后据此标记玩家实例，可用于验证独立服务端的玩家创建、归属关系和状态同步流程。
    /// </summary>
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        [SyncVar]
        [SerializeField]
        private int connectionId = -1;

        [SyncVar]
        [SerializeField]
        private string playerId = string.Empty;

        [SyncVar]
        [SerializeField]
        private string playerName = string.Empty;

        public int ConnectionId => connectionId;
        public string PlayerId => playerId;
        public string PlayerName => playerName;

        [Server]
        public void ConfigureIdentity(string id, string displayName)
        {
            playerId = id ?? string.Empty;
            playerName = displayName ?? string.Empty;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            if (connectionToClient == null)
            {
                Debug.LogError("[NetworkPlayer] Spawned without an owning connection.");
                return;
            }

            connectionId = connectionToClient.connectionId;
            gameObject.name = $"NetworkPlayer [{playerName}, Connection {connectionId}]";
            Debug.Log($"[NetworkPlayer] Server spawned player for connection {connectionId}.");
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            gameObject.name = $"NetworkPlayer [{playerName}, Connection {connectionId}]";
            Debug.Log(
                $"[NetworkPlayer] Client spawned player. NetId={netId}, " +
                $"Connection={connectionId}, IsLocal={isLocalPlayer}, HasAuthority={hasAuthority}.");
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            Debug.Log($"[NetworkPlayer] Local player ready. NetId={netId}, Connection={connectionId}.");
        }
    }
}
