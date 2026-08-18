using ColdChain.Rooms;
using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkCharacterVisual : NetworkBehaviour
    {
        [SyncVar(hook = nameof(OnCharacterChanged))]
        [SerializeField]
        private CharacterType character = CharacterType.Character1;

        [SyncVar(hook = nameof(OnPlayerNameChanged))]
        [SerializeField]
        private string playerName = string.Empty;

        private Transform visualRoot;
        private Renderer bodyRenderer;
        private Vector3 initialScale = Vector3.one;
        private TextMesh label;
        private Material runtimeMaterial;

        public CharacterType Character => character;
        public string PlayerName => playerName;

        private void Awake()
        {
            visualRoot = transform.Find("VisualRoot");
            if (visualRoot != null)
            {
                bodyRenderer = visualRoot.GetComponentInChildren<Renderer>();
                initialScale = visualRoot.localScale;
            }
        }

        [Server]
        public void SetServerCharacter(CharacterType value, string displayName)
        {
            character = RoomRules.IsValidCharacter(value) ? value : CharacterType.Character1;
            playerName = displayName ?? string.Empty;
            ApplyVisual();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            CreateLabel();
            ApplyVisual();
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            if (label != null)
            {
                label.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (label != null && label.gameObject.activeSelf && Camera.main != null)
            {
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - Camera.main.transform.position);
            }
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }

        private void OnCharacterChanged(CharacterType oldValue, CharacterType newValue)
        {
            character = newValue;
            ApplyVisual();
        }

        private void OnPlayerNameChanged(string oldValue, string newValue)
        {
            playerName = newValue;
            UpdateLabel();
        }

        private void ApplyVisual()
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = Vector3.Scale(initialScale, GetScale(character));
            }

            if (bodyRenderer != null)
            {
                if (runtimeMaterial == null)
                {
                    runtimeMaterial = new Material(bodyRenderer.material);
                    bodyRenderer.material = runtimeMaterial;
                }

                runtimeMaterial.color = GetColor(character);
            }

            UpdateLabel();
        }

        private void CreateLabel()
        {
            if (label != null)
            {
                return;
            }

            GameObject labelObject = new GameObject("CharacterLabel");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            label = labelObject.AddComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = 0.04f;
            label.color = Color.white;
        }

        private void UpdateLabel()
        {
            if (label != null)
            {
                label.text = string.IsNullOrEmpty(playerName)
                    ? character.ToString()
                    : $"{playerName}\n{character}";
            }
        }

        public static Color GetColor(CharacterType value)
        {
            switch (value)
            {
                case CharacterType.Character2: return new Color(0.25f, 0.65f, 1f);
                case CharacterType.Character3: return new Color(0.35f, 0.9f, 0.45f);
                case CharacterType.Character4: return new Color(0.95f, 0.45f, 0.75f);
                default: return new Color(1f, 0.72f, 0.2f);
            }
        }

        public static Vector3 GetScale(CharacterType value)
        {
            switch (value)
            {
                case CharacterType.Character2: return new Vector3(0.85f, 1.15f, 0.85f);
                case CharacterType.Character3: return new Vector3(1.15f, 0.9f, 1.15f);
                case CharacterType.Character4: return new Vector3(0.75f, 1.25f, 0.75f);
                default: return Vector3.one;
            }
        }
    }
}
