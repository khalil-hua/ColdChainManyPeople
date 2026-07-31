using ColdChain.Networking;
using Mirror;
using UnityEngine;

namespace ColdChain.Client
{
    /// <summary>
    /// NetworkClientTest 测试场景使用的客户端连接入口。
    /// 从 Inspector 读取服务器地址、端口和自动连接设置，在测试开始时配置 TelepathyTransport
    /// 并调用 Mirror 的 StartClient/StopClient。该组件会拒绝在已有服务端的进程中连接，
    /// 且始终不会调用 StartHost，用于单独验证客户端到 Dedicated Server 的连接流程。
    /// </summary>
    public sealed class ClientNetworkConnector : MonoBehaviour
    {
        [SerializeField]
        private ProjectNetworkManager networkManager;

        [SerializeField]
        private TelepathyTransport transport;

        [SerializeField]
        private string serverAddress = "127.0.0.1";

        [SerializeField]
        [Range(1, 65535)]
        private int port = 7777;

        [SerializeField]
        private bool autoConnect = true;

        private void OnValidate()
        {
            port = Mathf.Clamp(port, 1, 65535);

            if (networkManager == null)
            {
                networkManager = FindObjectOfType<ProjectNetworkManager>();
            }

            if (transport == null && networkManager != null)
            {
                transport = networkManager.GetComponent<TelepathyTransport>();
            }
        }

        private void Start()
        {
            if (autoConnect)
            {
                Connect();
            }
        }

        public void Connect()
        {
            if (!ValidateReferences())
            {
                return;
            }

            if (NetworkServer.active)
            {
                Debug.LogError("[ClientConnector] A server is already active in this process. Host mode is not supported.");
                return;
            }

            if (NetworkClient.active)
            {
                Debug.LogWarning("[ClientConnector] Client is already connecting or connected.");
                return;
            }

            networkManager.networkAddress = serverAddress.Trim();
            transport.port = (ushort)port;

            Debug.Log($"[ClientConnector] Connecting to {networkManager.networkAddress}:{port}.");
            networkManager.StartClient();
        }

        public void Disconnect()
        {
            if (networkManager == null || !NetworkClient.active)
            {
                return;
            }

            Debug.Log("[ClientConnector] Disconnecting client.");
            networkManager.StopClient();
        }

        private bool ValidateReferences()
        {
            if (networkManager == null)
            {
                Debug.LogError("[ClientConnector] ProjectNetworkManager reference is missing.");
                return false;
            }

            if (transport == null)
            {
                Debug.LogError("[ClientConnector] TelepathyTransport reference is missing.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(serverAddress))
            {
                Debug.LogError("[ClientConnector] Server address is empty.");
                return false;
            }

            if (port < 1 || port > 65535)
            {
                Debug.LogError($"[ClientConnector] Port {port} is outside the valid range 1-65535.");
                return false;
            }

            return true;
        }
    }
}
