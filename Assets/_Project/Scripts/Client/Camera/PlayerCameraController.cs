using UnityEngine;

namespace ColdChain.Client
{
    /// <summary>
    /// 本地玩家专用的第一/第三人称相机。玩家根节点保存水平朝向，ViewPivot 保存俯仰，
    /// 第三人称通过球形投射缩短相机距离以避免穿过场景几何体。
    /// </summary>
    public sealed class PlayerCameraController : MonoBehaviour
    {
        public enum ViewMode
        {
            FirstPerson,
            ThirdPerson
        }

        [SerializeField]
        private Transform playerRoot;

        [SerializeField]
        private Transform viewPivot;

        [SerializeField]
        private Camera playerCamera;

        [SerializeField]
        private AudioListener audioListener;

        [SerializeField]
        private Renderer[] localVisualRenderers;

        [SerializeField]
        private ViewMode initialViewMode = ViewMode.FirstPerson;

        [SerializeField]
        private float minPitch = -80f;

        [SerializeField]
        private float maxPitch = 80f;

        [SerializeField]
        [Min(0.1f)]
        private float thirdPersonDistance = 3f;

        [SerializeField]
        private Vector3 thirdPersonPivotOffset = new Vector3(0f, 0.2f, 0f);

        [SerializeField]
        [Min(0.01f)]
        private float cameraCollisionRadius = 0.2f;

        [SerializeField]
        private LayerMask cameraCollisionMask = ~0;

        private bool activeForLocalPlayer;
        private float yaw;
        private float pitch;
        private ViewMode currentViewMode;

        public Camera ActiveCamera => activeForLocalPlayer ? playerCamera : null;
        public float Yaw => yaw;
        public float Pitch => pitch;

        private void Awake()
        {
            currentViewMode = initialViewMode;
            SetCameraEnabled(false);
        }

        public void ActivateForLocalPlayer()
        {
            activeForLocalPlayer = true;
            yaw = playerRoot.eulerAngles.y;
            pitch = NormalizePitch(viewPivot.localEulerAngles.x);
            currentViewMode = initialViewMode;
            playerCamera.gameObject.tag = "MainCamera";
            SetCameraEnabled(true);
            ApplyViewMode();
        }

        public void DeactivateForLocalPlayer()
        {
            activeForLocalPlayer = false;
            playerCamera.gameObject.tag = "Untagged";
            SetCameraEnabled(false);
            SetVisualsVisible(true);
        }

        public void ApplyLook(Vector2 lookDelta)
        {
            if (!activeForLocalPlayer)
            {
                return;
            }

            yaw = Mathf.Repeat(yaw + lookDelta.x, 360f);
            pitch = Mathf.Clamp(pitch - lookDelta.y, minPitch, maxPitch);
            playerRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
            viewPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void ToggleView()
        {
            if (!activeForLocalPlayer)
            {
                return;
            }

            currentViewMode = currentViewMode == ViewMode.FirstPerson
                ? ViewMode.ThirdPerson
                : ViewMode.FirstPerson;
            ApplyViewMode();
        }

        private void LateUpdate()
        {
            if (!activeForLocalPlayer || currentViewMode != ViewMode.ThirdPerson)
            {
                return;
            }

            Vector3 origin = viewPivot.position + viewPivot.TransformVector(thirdPersonPivotOffset);
            Vector3 backward = -viewPivot.forward;
            float resolvedDistance = thirdPersonDistance;
            RaycastHit[] hits = Physics.SphereCastAll(
                origin,
                cameraCollisionRadius,
                backward,
                thirdPersonDistance,
                cameraCollisionMask,
                QueryTriggerInteraction.Ignore);

            for (int index = 0; index < hits.Length; index++)
            {
                Transform hitTransform = hits[index].collider.transform;
                if (hitTransform == playerRoot || hitTransform.IsChildOf(playerRoot))
                {
                    continue;
                }

                resolvedDistance = Mathf.Min(resolvedDistance, Mathf.Max(0.05f, hits[index].distance - 0.05f));
            }

            playerCamera.transform.position = origin + backward * resolvedDistance;
            playerCamera.transform.rotation = viewPivot.rotation;
        }

        private void ApplyViewMode()
        {
            bool firstPerson = currentViewMode == ViewMode.FirstPerson;
            SetVisualsVisible(!firstPerson);

            if (firstPerson)
            {
                playerCamera.transform.SetParent(viewPivot, false);
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
            }
        }

        private void SetVisualsVisible(bool visible)
        {
            if (localVisualRenderers == null)
            {
                return;
            }

            for (int index = 0; index < localVisualRenderers.Length; index++)
            {
                if (localVisualRenderers[index] != null)
                {
                    localVisualRenderers[index].enabled = visible;
                }
            }
        }

        private void SetCameraEnabled(bool value)
        {
            if (playerCamera != null)
            {
                playerCamera.enabled = value;
            }

            if (audioListener != null)
            {
                audioListener.enabled = value;
            }
        }

        private static float NormalizePitch(float angle)
        {
            return angle > 180f ? angle - 360f : angle;
        }
    }
}
