using System;
using ColdChain.Client;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdChain.Networking
{
    /// <summary>
    /// 将本地相机瞄准结果转换为服务端拾取请求。客户端只提交目标 netId，服务端使用权威玩家
    /// 位置与最近一次合法 yaw/pitch 重建射线，并重新验证距离、遮挡和对象类型。
    /// </summary>
    public sealed class PlayerInteractionNetwork : NetworkBehaviour
    {
        [SerializeField]
        private PlayerCameraController cameraController;

        [SerializeField]
        private NetworkPlayerMotor networkMotor;

        [SerializeField]
        private NetworkPlayer networkPlayer;

        [SerializeField]
        [Min(0.1f)]
        private float interactionDistance = 3f;

        [SerializeField]
        private float eyeHeight = 1.6f;

        public void TryInteract()
        {
            if (!isLocalPlayer || cameraController == null || cameraController.ActiveCamera == null)
            {
                return;
            }

            Ray ray = new Ray(
                cameraController.ActiveCamera.transform.position,
                cameraController.ActiveCamera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, CompareHits);

            for (int index = 0; index < hits.Length; index++)
            {
                if (hits[index].collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                NetworkPickup pickup = hits[index].collider.GetComponentInParent<NetworkPickup>();
                if (pickup != null)
                {
                    CmdTryPickup(pickup.netId);
                }

                return;
            }
        }

        [Command]
        private void CmdTryPickup(uint targetNetId)
        {
            if (!NetworkIdentity.spawned.TryGetValue(targetNetId, out NetworkIdentity identity))
            {
                return;
            }

            NetworkPickup pickup = identity.GetComponent<NetworkPickup>();
            Collider pickupCollider = identity.GetComponentInChildren<Collider>();
            if (pickup == null || pickupCollider == null)
            {
                return;
            }

            Vector3 origin = transform.position + Vector3.up * eyeHeight;
            Vector3 closestPoint = pickupCollider.ClosestPoint(origin);
            if (Vector3.Distance(origin, closestPoint) > interactionDistance + 0.1f)
            {
                Debug.LogWarning($"[Pickup] Rejected out-of-range request from connection {connectionToClient?.connectionId}.");
                return;
            }

            Vector3 direction = Quaternion.Euler(
                networkMotor.ServerPitch,
                networkMotor.ServerYaw,
                0f) * Vector3.forward;
            RaycastHit[] hits = RaycastAllInScene(
                gameObject.scene,
                origin,
                direction,
                interactionDistance + 0.1f);
            Array.Sort(hits, CompareHits);

            for (int index = 0; index < hits.Length; index++)
            {
                Transform hitTransform = hits[index].collider.transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                {
                    continue;
                }

                NetworkPickup firstVisiblePickup = hits[index].collider.GetComponentInParent<NetworkPickup>();
                if (firstVisiblePickup != pickup)
                {
                    Debug.LogWarning($"[Pickup] Rejected obstructed request from connection {connectionToClient?.connectionId}.");
                    return;
                }

                pickup.TryClaim(networkPlayer);
                return;
            }
        }

        private static int CompareHits(RaycastHit left, RaycastHit right)
        {
            return left.distance.CompareTo(right.distance);
        }

        private static RaycastHit[] RaycastAllInScene(
            Scene scene,
            Vector3 origin,
            Vector3 direction,
            float distance)
        {
            PhysicsScene physicsScene = scene.GetPhysicsScene();
            RaycastHit[] buffer = new RaycastHit[64];
            int count = physicsScene.Raycast(
                origin,
                direction,
                buffer,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore);
            if (count != buffer.Length)
            {
                Array.Resize(ref buffer, count);
            }

            return buffer;
        }
    }
}
