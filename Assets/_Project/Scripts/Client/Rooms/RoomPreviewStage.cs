using System;
using System.Collections.Generic;
using ColdChain.Networking;
using UnityEngine;

namespace ColdChain.Rooms
{
    internal sealed class RoomPreviewStage : IDisposable
    {
        private sealed class SlotVisual
        {
            public GameObject Pedestal;
            public GameObject Body;
            public Renderer Renderer;
            public TextMesh Label;
        }

        private readonly GameObject root;
        private readonly Camera camera;
        private readonly Light light;
        private readonly List<SlotVisual> slots = new List<SlotVisual>(RoomRules.MaxCapacity);

        public RoomPreviewStage(Transform owner)
        {
            root = new GameObject("RoomPreviewStage");
            root.transform.SetParent(owner, false);
            root.transform.position = new Vector3(1000f, 0f, 0f);

            GameObject cameraObject = new GameObject("PreviewCamera");
            cameraObject.transform.SetParent(root.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.075f, 0.1f);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;

            GameObject lightObject = new GameObject("PreviewLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;

            for (int index = 0; index < RoomRules.MaxCapacity; index++)
            {
                slots.Add(CreateSlot(index));
            }
        }

        public void ShowOffline(CharacterType character)
        {
            root.SetActive(true);
            camera.transform.localPosition = new Vector3(0f, 2.2f, -7f);
            camera.transform.rotation = Quaternion.Euler(7f, 0f, 0f);
            for (int index = 0; index < slots.Count; index++)
            {
                slots[index].Pedestal.SetActive(index == 0);
            }
            ConfigureSlot(slots[0], character, character.ToString(), true);
            slots[0].Pedestal.transform.localPosition = Vector3.zero;
        }

        public void ShowRoom(RoomSnapshot snapshot)
        {
            root.SetActive(true);
            camera.transform.localPosition = new Vector3(0f, 5.2f, -13f);
            camera.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            for (int index = 0; index < slots.Count; index++)
            {
                SlotVisual slot = slots[index];
                slot.Pedestal.SetActive(true);
                int column = index % 4;
                int row = index / 4;
                slot.Pedestal.transform.localPosition = new Vector3((column - 1.5f) * 2.25f, 0f, row * 2.8f);
                RoomMemberSnapshot? member = FindMember(snapshot, (byte)index);
                if (member.HasValue)
                {
                    ConfigureSlot(slot, member.Value.Character,
                        $"{member.Value.PlayerName}\n{member.Value.Character}", true);
                }
                else
                {
                    ConfigureSlot(slot, CharacterType.Character1, "+", false);
                }
            }
        }

        public void Hide()
        {
            root.SetActive(false);
        }

        public void Dispose()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
            }
        }

        private SlotVisual CreateSlot(int index)
        {
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = $"Slot{index + 1}";
            pedestal.transform.SetParent(root.transform, false);
            pedestal.transform.localScale = new Vector3(1.35f, 0.18f, 1.35f);
            DisableCollider(pedestal);
            pedestal.GetComponent<Renderer>().material.color = new Color(0.2f, 0.32f, 0.42f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Character";
            body.transform.SetParent(pedestal.transform, false);
            body.transform.localPosition = new Vector3(0f, 6f, 0f);
            body.transform.localScale = new Vector3(0.55f, 4f, 0.55f);
            DisableCollider(body);

            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(pedestal.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 14f, 0f);
            labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMesh label = labelObject.AddComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = 0.08f;
            label.color = Color.white;

            return new SlotVisual
            {
                Pedestal = pedestal,
                Body = body,
                Renderer = body.GetComponent<Renderer>(),
                Label = label
            };
        }

        private static void ConfigureSlot(
            SlotVisual slot,
            CharacterType character,
            string label,
            bool occupied)
        {
            slot.Body.SetActive(occupied);
            slot.Label.text = label;
            if (occupied)
            {
                slot.Renderer.material.color = NetworkCharacterVisual.GetColor(character);
                Vector3 scale = NetworkCharacterVisual.GetScale(character);
                slot.Body.transform.localScale = new Vector3(0.55f * scale.x, 4f * scale.y, 0.55f * scale.z);
            }
        }

        private static RoomMemberSnapshot? FindMember(RoomSnapshot snapshot, byte slot)
        {
            if (snapshot.Members != null)
            {
                for (int index = 0; index < snapshot.Members.Length; index++)
                {
                    if (snapshot.Members[index].SlotIndex == slot)
                    {
                        return snapshot.Members[index];
                    }
                }
            }
            return null;
        }

        private static void DisableCollider(GameObject gameObject)
        {
            Collider collider = gameObject.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
            }
        }
    }
}
