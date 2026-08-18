using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdChain.Rooms
{
    public sealed class RoomPhysicsSimulator : MonoBehaviour
    {
        private PhysicsScene physicsScene;

        private void Awake()
        {
            physicsScene = gameObject.scene.GetPhysicsScene();
            enabled = NetworkServerState.IsServerActive && physicsScene.IsValid() && physicsScene != Physics.defaultPhysicsScene;
        }

        private void FixedUpdate()
        {
            if (physicsScene.IsValid())
            {
                physicsScene.Simulate(Time.fixedDeltaTime);
            }
        }
    }

    internal static class NetworkServerState
    {
        public static bool IsServerActive => Mirror.NetworkServer.active;
    }
}
