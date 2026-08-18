using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdChain.Bootstrap
{
    public static class ApplicationEntryPoint
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RouteBootstrapScene()
        {
            if (SceneManager.GetActiveScene().name != "Bootstrap")
            {
                return;
            }

#if UNITY_SERVER
            SceneManager.LoadScene("DedicatedServer", LoadSceneMode.Single);
#else
            // NetworkClientTest 是 1.0 的产品“离线场景”：客户端在此保持 Mirror 连接并浏览房间。
            SceneManager.LoadScene("NetworkClientTest", LoadSceneMode.Single);
#endif
        }
    }
}
