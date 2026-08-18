using System;
using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    /// <summary>
    /// 延迟测试场景使用的最小网络物品生成器。仅在纯服务端启动后创建注册好的拾取物预制体，
    /// 客户端实例只保留注册信息，不会自行生成权威物品。
    /// </summary>
    public sealed class NetworkPickupSpawner : MonoBehaviour
    {
        [SerializeField]
        private ProjectNetworkManager networkManager;

        [SerializeField]
        private bool spawnOnServerStart;

        [SerializeField]
        private GameObject pickupPrefab;

        [SerializeField]
        private Vector3[] spawnPositions =
        {
            new Vector3(0f, 0.5f, 3f),
            new Vector3(2f, 0.5f, 5f),
            new Vector3(-2f, 0.5f, 5f)
        };

        private bool spawned;

        private void Start()
        {
            if (!spawnOnServerStart)
            {
                enabled = false;
                return;
            }

            if (networkManager == null)
            {
                networkManager = GetComponent<ProjectNetworkManager>();
            }

            if (networkManager == null)
            {
                Debug.LogError("[PickupSpawner] ProjectNetworkManager reference is missing.");
                enabled = false;
                return;
            }

            networkManager.ServerStarted += HandleServerStarted;
            networkManager.ServerStopped += HandleServerStopped;

            if (NetworkServer.active)
            {
                HandleServerStarted();
            }
        }

        private void OnDestroy()
        {
            if (networkManager != null)
            {
                networkManager.ServerStarted -= HandleServerStarted;
                networkManager.ServerStopped -= HandleServerStopped;
            }
        }

        private void HandleServerStarted()
        {
            if (spawned || pickupPrefab == null)
            {
                return;
            }

            if (pickupPrefab.GetComponent<NetworkIdentity>() == null)
            {
                Debug.LogError("[PickupSpawner] Pickup prefab requires a NetworkIdentity.");
                return;
            }

            spawned = true;
            for (int index = 0; index < spawnPositions.Length; index++)
            {
                GameObject pickup = Instantiate(pickupPrefab, spawnPositions[index], Quaternion.identity);
                NetworkServer.Spawn(pickup);
            }
        }

        private void HandleServerStopped()
        {
            spawned = false;
        }
    }
}
