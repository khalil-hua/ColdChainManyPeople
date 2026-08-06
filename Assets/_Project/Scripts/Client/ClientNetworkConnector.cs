using ColdChain.Networking;
using Mirror;
using Mirror.Websocket;
using UnityEngine;
using UnityEngine.Serialization;

namespace ColdChain.Client
{
    /// <summary>
    /// NetworkClientTest 测试场景使用的客户端连接入口。
    /// 从 Inspector 读取服务器地址、TCP/WebSocket 端口和自动连接设置，在测试开始时配置多路 Transport
    /// 并调用 Mirror 的 StartClient/StopClient。该组件会拒绝在已有服务端的进程中连接，
    /// 且始终不会调用 StartHost，用于单独验证客户端到 Dedicated Server 的连接流程。
    /// </summary>
    public sealed class ClientNetworkConnector : MonoBehaviour
    {
        [SerializeField]
        private ProjectNetworkManager networkManager;

        [SerializeField]
        [FormerlySerializedAs("transport")]
        private TelepathyTransport telepathyTransport;

        [SerializeField]
        private WebsocketTransport websocketTransport;

        [SerializeField]
        private MultiplexTransport multiplexTransport;

        [SerializeField]
        private string serverAddress = "127.0.0.1";

        [SerializeField]
        [Range(1, 65535)]
        private int port = 7777;

        [SerializeField]
        [Range(1, 65535)]
        private int websocketPort = 7778;

        [SerializeField]
        private bool autoConnect = true;

        private void OnValidate()
        {
            port = Mathf.Clamp(port, 1, 65535);
            websocketPort = Mathf.Clamp(websocketPort, 1, 65535);

            if (networkManager == null)
            {
                networkManager = FindObjectOfType<ProjectNetworkManager>();
            }

            if (telepathyTransport == null && networkManager != null)
            {
                telepathyTransport = networkManager.GetComponent<TelepathyTransport>();
            }

            if (websocketTransport == null && networkManager != null)
            {
                websocketTransport = networkManager.GetComponent<WebsocketTransport>();
            }

            if (multiplexTransport == null && networkManager != null)
            {
                multiplexTransport = networkManager.GetComponent<MultiplexTransport>();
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
            telepathyTransport.port = (ushort)port;
            websocketTransport.port = websocketPort;
            Transport.activeTransport = multiplexTransport;

            string selectedTransport = Application.platform == RuntimePlatform.WebGLPlayer
                ? $"WebSocket:{websocketPort}"
                : $"TCP:{port}";
            Debug.Log($"[ClientConnector] Connecting to {networkManager.networkAddress} via {selectedTransport}.");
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

            if (telepathyTransport == null)
            {
                Debug.LogError("[ClientConnector] TelepathyTransport reference is missing.");
                return false;
            }

            if (websocketTransport == null)
            {
                Debug.LogError("[ClientConnector] WebsocketTransport reference is missing.");
                return false;
            }

            if (multiplexTransport == null)
            {
                Debug.LogError("[ClientConnector] MultiplexTransport reference is missing.");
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

            if (websocketPort < 1 || websocketPort > 65535)
            {
                Debug.LogError($"[ClientConnector] WebSocket port {websocketPort} is outside the valid range 1-65535.");
                return false;
            }

            return true;
        }
    }
}
