using System;
using System.Collections.Generic;
using ColdChain.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdChain.Rooms
{
    public static class RoomGameWorldBuilder
    {
        private static readonly Vector3[] PickupPositions =
        {
            new Vector3(0f, 0.5f, 3f),
            new Vector3(2f, 0.5f, 5f),
            new Vector3(-2f, 0.5f, 5f)
        };

        public static void BuildClientWorld(Scene scene)
        {
            BuildStaticWorld(scene, false);
        }

        public static void BuildServerWorld(
            Scene scene,
            Guid roomId,
            ProjectNetworkManager networkManager,
            List<GameObject> networkObjects)
        {
            BuildStaticWorld(scene, true);
            GameObject pickupPrefab = FindPickupPrefab(networkManager);
            if (pickupPrefab == null)
            {
                Debug.LogError("[Rooms] NetworkPickup prefab is not registered on NetworkManager.");
                return;
            }

            for (int index = 0; index < PickupPositions.Length; index++)
            {
                GameObject pickup = UnityEngine.Object.Instantiate(pickupPrefab, PickupPositions[index], Quaternion.identity);
                SceneManager.MoveGameObjectToScene(pickup, scene);
                RoomVisibility visibility = pickup.GetComponent<RoomVisibility>();
                if (visibility == null)
                {
                    Debug.LogError("[Rooms] NetworkPickup prefab is missing RoomVisibility.");
                    UnityEngine.Object.Destroy(pickup);
                    continue;
                }

                visibility.SetRoomId(roomId);
                NetworkServer.Spawn(pickup);
                networkObjects.Add(pickup);
            }
        }

        private static void BuildStaticWorld(Scene scene, bool server)
        {
            GameObject root = new GameObject("RoomGameWorld_Runtime");
            SceneManager.MoveGameObjectToScene(root, scene);

            CreateCube(root.transform, "Ground", new Vector3(0f, -0.25f, 4f), new Vector3(20f, 0.5f, 20f), new Color(0.24f, 0.28f, 0.32f));
            CreateCube(root.transform, "NorthWall", new Vector3(0f, 1.5f, 14f), new Vector3(20f, 3f, 0.4f), new Color(0.35f, 0.4f, 0.45f));
            CreateCube(root.transform, "WestWall", new Vector3(-10f, 1.5f, 4f), new Vector3(0.4f, 3f, 20f), new Color(0.35f, 0.4f, 0.45f));
            CreateCube(root.transform, "EastWall", new Vector3(10f, 1.5f, 4f), new Vector3(0.4f, 3f, 20f), new Color(0.35f, 0.4f, 0.45f));
            CreateCube(root.transform, "CameraCollisionWall", new Vector3(0f, 1.5f, -4f), new Vector3(8f, 3f, 0.4f), new Color(0.45f, 0.3f, 0.3f));

            if (server)
            {
                GameObject simulator = new GameObject("RoomPhysicsSimulator");
                SceneManager.MoveGameObjectToScene(simulator, scene);
                simulator.AddComponent<RoomPhysicsSimulator>();
            }
            else
            {
                GameObject lightObject = new GameObject("RoomDirectionalLight");
                SceneManager.MoveGameObjectToScene(lightObject, scene);
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1f;
                lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
        }

        private static GameObject CreateCube(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 scale,
            Color color)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            Renderer renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = color;
            }

            return cube;
        }

        private static GameObject FindPickupPrefab(ProjectNetworkManager networkManager)
        {
            for (int index = 0; index < networkManager.spawnPrefabs.Count; index++)
            {
                GameObject prefab = networkManager.spawnPrefabs[index];
                if (prefab != null && prefab.GetComponent<NetworkPickup>() != null)
                {
                    return prefab;
                }
            }

            return null;
        }
    }
}
