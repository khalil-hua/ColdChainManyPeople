using UnityEngine;
using UnityEngine.UI;

namespace ColdChain.Client
{
    /// <summary>
    /// 运行时创建且只存在于本地移动端玩家上的 UGUI 控件。直接按 fingerId 解析触摸，
    /// 因而无需第三方摇杆插件，并允许摇杆与视角区域同时由不同手指控制。
    /// </summary>
    public sealed class MobilePlayerControls : MonoBehaviour
    {
        private const float ReferenceWidth = 1920f;
        private const float JoystickSize = 240f;
        private const float ButtonSize = 170f;
        private const float Margin = 70f;

        private Canvas canvas;
        private RectTransform safeAreaRoot;
        private RectTransform joystickBackground;
        private RectTransform joystickHandle;
        private RectTransform interactButton;
        private RectTransform toggleButton;
        private Sprite circleSprite;
        private int joystickFingerId = -1;
        private int lookFingerId = -1;
        private Vector2 lookDelta;
        private bool interactPressed;
        private bool togglePressed;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;

        public Vector2 Move { get; private set; }

        private void Awake()
        {
            BuildUi();
            UpdateSafeArea(true);
        }

        private void Update()
        {
            UpdateSafeArea(false);
            ReadTouches();
        }

        public Vector2 ConsumeLookDelta()
        {
            Vector2 value = lookDelta;
            lookDelta = Vector2.zero;
            return value;
        }

        public bool ConsumeInteractPressed()
        {
            bool value = interactPressed;
            interactPressed = false;
            return value;
        }

        public bool ConsumeTogglePressed()
        {
            bool value = togglePressed;
            togglePressed = false;
            return value;
        }

        private void ReadTouches()
        {
            for (int index = 0; index < Input.touchCount; index++)
            {
                Touch touch = Input.GetTouch(index);

                if (touch.phase == TouchPhase.Began)
                {
                    BeginTouch(touch);
                    continue;
                }

                if (touch.fingerId == joystickFingerId)
                {
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        ResetJoystick();
                    }
                    else
                    {
                        UpdateJoystick(touch.position);
                    }

                    continue;
                }

                if (touch.fingerId == lookFingerId)
                {
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        lookFingerId = -1;
                    }
                    else if (touch.phase == TouchPhase.Moved)
                    {
                        lookDelta += touch.deltaPosition;
                    }
                }
            }
        }

        private void BeginTouch(Touch touch)
        {
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            if (RectTransformUtility.RectangleContainsScreenPoint(interactButton, touch.position, eventCamera))
            {
                interactPressed = true;
                return;
            }

            if (RectTransformUtility.RectangleContainsScreenPoint(toggleButton, touch.position, eventCamera))
            {
                togglePressed = true;
                return;
            }

            if (joystickFingerId < 0 &&
                RectTransformUtility.RectangleContainsScreenPoint(joystickBackground, touch.position, eventCamera))
            {
                joystickFingerId = touch.fingerId;
                UpdateJoystick(touch.position);
                return;
            }

            if (lookFingerId < 0)
            {
                lookFingerId = touch.fingerId;
            }
        }

        private void UpdateJoystick(Vector2 screenPosition)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    joystickBackground,
                    screenPosition,
                    null,
                    out Vector2 localPoint))
            {
                return;
            }

            float radius = joystickBackground.rect.width * 0.5f;
            Vector2 normalized = Vector2.ClampMagnitude(localPoint / radius, 1f);
            Move = normalized.magnitude < 0.15f ? Vector2.zero : normalized;
            joystickHandle.anchoredPosition = normalized * radius * 0.55f;
        }

        private void ResetJoystick()
        {
            joystickFingerId = -1;
            Move = Vector2.zero;
            joystickHandle.anchoredPosition = Vector2.zero;
        }

        private void BuildUi()
        {
            GameObject canvasObject = new GameObject("MobileControls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            safeAreaRoot = CreateRect("SafeArea", canvasObject.transform);
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;

            circleSprite = CreateCircleSprite();
            joystickBackground = CreateCircle("Move Joystick", safeAreaRoot, circleSprite, new Color(0f, 0f, 0f, 0.35f));
            SetCorner(joystickBackground, new Vector2(0f, 0f), new Vector2(Margin, Margin), JoystickSize);

            joystickHandle = CreateCircle("Handle", joystickBackground, circleSprite, new Color(1f, 1f, 1f, 0.55f));
            joystickHandle.anchorMin = joystickHandle.anchorMax = new Vector2(0.5f, 0.5f);
            joystickHandle.sizeDelta = Vector2.one * (JoystickSize * 0.42f);
            joystickHandle.anchoredPosition = Vector2.zero;

            interactButton = CreateCircleButton("Interact Button", "交互", safeAreaRoot, circleSprite);
            SetCorner(interactButton, new Vector2(1f, 0f), new Vector2(-Margin - ButtonSize, Margin), ButtonSize);

            toggleButton = CreateCircleButton("Toggle View Button", "切换", safeAreaRoot, circleSprite);
            SetCorner(toggleButton, new Vector2(1f, 0f), new Vector2(-Margin - ButtonSize * 2.15f, Margin + ButtonSize * 0.35f), ButtonSize);
        }

        private void UpdateSafeArea(bool force)
        {
            Rect safeArea = Screen.safeArea;
            Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
            if (!force && safeArea == lastSafeArea && screenSize == lastScreenSize)
            {
                return;
            }

            lastSafeArea = safeArea;
            lastScreenSize = screenSize;

            safeAreaRoot.anchorMin = new Vector2(safeArea.xMin / Screen.width, safeArea.yMin / Screen.height);
            safeAreaRoot.anchorMax = new Vector2(safeArea.xMax / Screen.width, safeArea.yMax / Screen.height);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private static RectTransform CreateCircle(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform CreateCircleButton(string name, string label, Transform parent, Sprite sprite)
        {
            RectTransform rect = CreateCircle(name, parent, sprite, new Color(0.08f, 0.08f, 0.08f, 0.6f));
            GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.GetComponent<Text>();
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 34;
            text.color = Color.white;
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.raycastTarget = false;
            return rect;
        }

        private static void SetCorner(RectTransform rect, Vector2 anchor, Vector2 anchoredPosition, float size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = Vector2.one * size;
        }

        private static Sprite CreateCircleSprite()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Runtime Mobile Control Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            Vector2 center = Vector2.one * ((size - 1) * 0.5f);
            float radius = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance + 1f));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f);
        }

        private void OnDestroy()
        {
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
            }

            if (circleSprite != null)
            {
                Texture2D texture = circleSprite.texture;
                Destroy(circleSprite);
                Destroy(texture);
            }
        }
    }
}
