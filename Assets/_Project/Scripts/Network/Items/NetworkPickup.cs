using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    /// <summary>
    /// 最小服务端权威网络拾取物。拾取成功后由服务端销毁，所有观察者客户端同步消失；
    /// 当前只记录物品标识与数量，不直接访问背包、数据库或后端。
    /// </summary>
    public sealed class NetworkPickup : NetworkBehaviour
    {
        [SerializeField]
        private string itemId = "demo-item";

        [SerializeField]
        [Min(1)]
        private int quantity = 1;

        private bool claimed;

        [Server]
        public bool TryClaim(NetworkPlayer player)
        {
            if (claimed || player == null)
            {
                return false;
            }

            claimed = true;
            Debug.Log(
                $"[Pickup] Connection {player.ConnectionId} picked up '{itemId}' x{quantity}.");
            NetworkServer.Destroy(gameObject);
            return true;
        }
    }
}
