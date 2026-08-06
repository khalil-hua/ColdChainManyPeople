using UnityEngine;

namespace ColdChain.Gameplay
{
    /// <summary>
    /// 与网络和输入设备无关的 CharacterController 行走实现。服务端和本地预测均调用相同入口，
    /// 负责水平行走、重力和贴地，不包含跳跃或玩家之间的实体碰撞。
    /// </summary>
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField]
        private CharacterController characterController;

        [SerializeField]
        [Min(0f)]
        private float moveSpeed = 4f;

        [SerializeField]
        private float gravity = -20f;

        [SerializeField]
        private float groundedVelocity = -2f;

        private float verticalVelocity;

        public float MoveSpeed => moveSpeed;

        public void IgnoreCollisionWith(PlayerMotor other)
        {
            if (characterController == null || other == null || other.characterController == null)
            {
                return;
            }

            Physics.IgnoreCollision(characterController, other.characterController, true);
        }

        public void SetSimulationEnabled(bool value)
        {
            if (characterController != null)
            {
                characterController.enabled = value;
            }

            if (!value)
            {
                verticalVelocity = 0f;
            }
        }

        public void Simulate(Vector2 moveInput, float yaw, float deltaTime)
        {
            if (characterController == null || !characterController.enabled || deltaTime <= 0f)
            {
                return;
            }

            Vector2 clampedInput = Vector2.ClampMagnitude(moveInput, 1f);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 horizontalVelocity = rotation * new Vector3(clampedInput.x, 0f, clampedInput.y) * moveSpeed;

            if (characterController.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = groundedVelocity;
            }
            else
            {
                verticalVelocity += gravity * deltaTime;
            }

            Vector3 velocity = horizontalVelocity + Vector3.up * verticalVelocity;
            characterController.Move(velocity * deltaTime);
        }

        public void ApplyCorrection(Vector3 correction)
        {
            if (characterController != null && characterController.enabled)
            {
                characterController.Move(correction);
            }
            else
            {
                transform.position += correction;
            }
        }

        public void Teleport(Vector3 position)
        {
            bool wasEnabled = characterController != null && characterController.enabled;
            if (characterController != null)
            {
                characterController.enabled = false;
            }

            transform.position = position;
            verticalVelocity = 0f;

            if (characterController != null)
            {
                characterController.enabled = wasEnabled;
            }
        }
    }
}
