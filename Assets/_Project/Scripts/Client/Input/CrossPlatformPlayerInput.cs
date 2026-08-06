using UnityEngine;

namespace ColdChain.Client
{
    /// <summary>
    /// 仅供本地玩家启用的跨平台输入入口。桌面与 WebGL 读取 Legacy Input，Android/iOS
    /// 则由运行时 UGUI 控件提供摇杆、触摸视角和操作按钮。
    /// </summary>
    public sealed class CrossPlatformPlayerInput : MonoBehaviour
    {
        [SerializeField]
        [Min(0f)]
        private float desktopLookSensitivity = 2.5f;

        [SerializeField]
        [Min(0f)]
        private float mobileLookSensitivity = 0.12f;

        [SerializeField]
        private bool forceMobileControlsInEditor;

        private MobilePlayerControls mobileControls;
        private bool activeForLocalPlayer;
        private bool rightMouseCaptured;

        public void ActivateForLocalPlayer()
        {
            activeForLocalPlayer = true;

            if (UseMobileControls())
            {
                Input.multiTouchEnabled = true;
                mobileControls = gameObject.AddComponent<MobilePlayerControls>();
            }
        }

        public void DeactivateForLocalPlayer()
        {
            activeForLocalPlayer = false;
            ReleaseCursor();

            if (mobileControls != null)
            {
                Destroy(mobileControls);
                mobileControls = null;
            }
        }

        public PlayerInputFrame ReadFrame()
        {
            if (!activeForLocalPlayer)
            {
                return default(PlayerInputFrame);
            }

            return mobileControls != null ? ReadMobileFrame() : ReadDesktopFrame();
        }

        private PlayerInputFrame ReadDesktopFrame()
        {
            if (Input.GetMouseButtonDown(1))
            {
                CaptureCursor();
            }

            if (Input.GetMouseButtonUp(1))
            {
                ReleaseCursor();
            }

            Vector2 look = Vector2.zero;
            if (rightMouseCaptured && Cursor.lockState == CursorLockMode.Locked)
            {
                look.x = Input.GetAxis("Mouse X") * desktopLookSensitivity;
                look.y = Input.GetAxis("Mouse Y") * desktopLookSensitivity;
            }

            Vector2 move = new Vector2(
                Input.GetAxisRaw("Horizontal"),
                Input.GetAxisRaw("Vertical"));

            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            return new PlayerInputFrame
            {
                Move = move,
                LookDelta = look,
                InteractPressed = Input.GetKeyDown(KeyCode.E),
                ToggleViewPressed = Input.GetKeyDown(KeyCode.V)
            };
        }

        private PlayerInputFrame ReadMobileFrame()
        {
            return new PlayerInputFrame
            {
                Move = mobileControls.Move,
                LookDelta = mobileControls.ConsumeLookDelta() * mobileLookSensitivity,
                InteractPressed = mobileControls.ConsumeInteractPressed(),
                ToggleViewPressed = mobileControls.ConsumeTogglePressed()
            };
        }

        private bool UseMobileControls()
        {
#if UNITY_EDITOR
            return forceMobileControlsInEditor;
#elif UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return false;
#endif
        }

        private void CaptureCursor()
        {
            rightMouseCaptured = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void ReleaseCursor()
        {
            rightMouseCaptured = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ReleaseCursor();
            }
        }

        private void OnDisable()
        {
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            ReleaseCursor();
        }
    }
}
