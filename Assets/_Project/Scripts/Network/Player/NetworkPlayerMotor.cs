using System.Collections.Generic;
using ColdChain.Client;
using ColdChain.Gameplay;
using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    /// <summary>
    /// 玩家权威移动同步入口。客户端仅提交归一化输入与视角方向，服务端使用 PlayerMotor
    /// 计算最终位置并广播快照；本地所有者预测并纠偏，远端玩家使用带延迟的快照插值。
    /// </summary>
    public sealed class NetworkPlayerMotor : NetworkBehaviour
    {
        private sealed class RemoteSnapshot
        {
            public Vector3 Position;
            public float Yaw;
            public double ServerTime;
        }

        [SerializeField]
        private PlayerMotor motor;

        [SerializeField]
        private CrossPlatformPlayerInput playerInput;

        [SerializeField]
        private PlayerCameraController cameraController;

        [SerializeField]
        private PlayerInteractionNetwork interactionNetwork;

        [SerializeField]
        [Min(1f)]
        private float inputSendRate = 20f;

        [SerializeField]
        [Min(1f)]
        private float snapshotSendRate = 20f;

        [SerializeField]
        [Min(0f)]
        private float inputTimeout = 0.25f;

        [SerializeField]
        [Min(0f)]
        private float interpolationDelay = 0.1f;

        [SerializeField]
        [Min(0f)]
        private float correctionIgnoreDistance = 0.05f;

        [SerializeField]
        [Min(0f)]
        private float teleportDistance = 2f;

        [SerializeField]
        [Min(0.01f)]
        private float correctionDuration = 0.1f;

        private readonly List<RemoteSnapshot> remoteSnapshots = new List<RemoteSnapshot>(8);
        private Vector2 latestServerMove;
        private float latestServerYaw;
        private float latestServerPitch;
        private uint latestServerSequence;
        private bool hasServerInput;
        private float lastServerInputTime;
        private float nextInputSendTime;
        private float nextSnapshotSendTime;
        private uint localSequence;
        private Vector3 remainingCorrection;

        public float ServerYaw => latestServerYaw;
        public float ServerPitch => latestServerPitch;

        public override void OnStartServer()
        {
            base.OnStartServer();
            motor.SetSimulationEnabled(true);
            IgnoreOtherPlayerCollisions();
            latestServerYaw = transform.eulerAngles.y;
            lastServerInputTime = Time.time;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!isLocalPlayer && !isServer)
            {
                motor.SetSimulationEnabled(false);
            }
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            motor.SetSimulationEnabled(true);
            playerInput.ActivateForLocalPlayer();
            cameraController.ActivateForLocalPlayer();
        }

        public override void OnStopClient()
        {
            if (isLocalPlayer)
            {
                playerInput.DeactivateForLocalPlayer();
                cameraController.DeactivateForLocalPlayer();
            }

            remoteSnapshots.Clear();
            base.OnStopClient();
        }

        private void Update()
        {
            if (isServer)
            {
                UpdateServer();
            }

            if (!isClient)
            {
                return;
            }

            if (isLocalPlayer)
            {
                UpdateLocalPlayer();
            }
            else if (!isServer)
            {
                UpdateRemotePlayer();
            }
        }

        private void UpdateLocalPlayer()
        {
            PlayerInputFrame frame = playerInput.ReadFrame();
            cameraController.ApplyLook(frame.LookDelta);

            if (frame.ToggleViewPressed)
            {
                cameraController.ToggleView();
            }

            motor.Simulate(frame.Move, cameraController.Yaw, Time.deltaTime);
            ApplyPendingCorrection();

            if (Time.time >= nextInputSendTime)
            {
                localSequence++;
                CmdSubmitInput(frame.Move, cameraController.Yaw, cameraController.Pitch, localSequence);
                nextInputSendTime = Time.time + 1f / inputSendRate;
            }

            if (frame.InteractPressed && interactionNetwork != null)
            {
                interactionNetwork.TryInteract();
            }
        }

        [Command]
        private void CmdSubmitInput(Vector2 move, float yaw, float pitch, uint sequence)
        {
            if (!IsFinite(move.x) || !IsFinite(move.y) || !IsFinite(yaw) || !IsFinite(pitch))
            {
                Debug.LogWarning($"[PlayerMovement] Rejected non-finite input from connection {connectionToClient?.connectionId}.");
                return;
            }

            if (hasServerInput && !IsNewerSequence(sequence, latestServerSequence))
            {
                return;
            }

            latestServerMove = Vector2.ClampMagnitude(move, 1f);
            latestServerYaw = Mathf.Repeat(yaw, 360f);
            latestServerPitch = Mathf.Clamp(pitch, -80f, 80f);
            latestServerSequence = sequence;
            hasServerInput = true;
            lastServerInputTime = Time.time;
        }

        [ServerCallback]
        private void UpdateServer()
        {
            Vector2 move = hasServerInput && Time.time - lastServerInputTime <= inputTimeout
                ? latestServerMove
                : Vector2.zero;

            transform.rotation = Quaternion.Euler(0f, latestServerYaw, 0f);
            motor.Simulate(move, latestServerYaw, Time.deltaTime);

            if (Time.time >= nextSnapshotSendTime)
            {
                RpcReceiveState(transform.position, latestServerYaw, latestServerSequence, NetworkTime.time);
                nextSnapshotSendTime = Time.time + 1f / snapshotSendRate;
            }
        }

        [ClientRpc]
        private void RpcReceiveState(Vector3 position, float yaw, uint lastProcessedSequence, double serverTime)
        {
            if (isServer)
            {
                return;
            }

            if (isLocalPlayer)
            {
                ReceiveOwnerState(position, lastProcessedSequence);
                return;
            }

            remoteSnapshots.Add(new RemoteSnapshot
            {
                Position = position,
                Yaw = yaw,
                ServerTime = serverTime
            });

            if (remoteSnapshots.Count > 32)
            {
                remoteSnapshots.RemoveAt(0);
            }
        }

        private void ReceiveOwnerState(Vector3 position, uint lastProcessedSequence)
        {
            if (lastProcessedSequence == 0 || IsNewerSequence(lastProcessedSequence, localSequence))
            {
                return;
            }

            Vector3 error = position - transform.position;
            float distance = error.magnitude;
            if (distance < correctionIgnoreDistance)
            {
                return;
            }

            if (distance >= teleportDistance)
            {
                remainingCorrection = Vector3.zero;
                motor.Teleport(position);
                return;
            }

            remainingCorrection = error;
        }

        private void ApplyPendingCorrection()
        {
            if (remainingCorrection.sqrMagnitude <= 0.000001f)
            {
                remainingCorrection = Vector3.zero;
                return;
            }

            float factor = Mathf.Clamp01(Time.deltaTime / correctionDuration);
            Vector3 correction = remainingCorrection * factor;
            motor.ApplyCorrection(correction);
            remainingCorrection -= correction;
        }

        private void UpdateRemotePlayer()
        {
            if (remoteSnapshots.Count == 0)
            {
                return;
            }

            double renderTime = NetworkTime.time - interpolationDelay;
            while (remoteSnapshots.Count >= 2 && remoteSnapshots[1].ServerTime <= renderTime)
            {
                remoteSnapshots.RemoveAt(0);
            }

            RemoteSnapshot first = remoteSnapshots[0];
            if (remoteSnapshots.Count == 1 || renderTime <= first.ServerTime)
            {
                ApplyRemoteState(first.Position, first.Yaw);
                return;
            }

            RemoteSnapshot second = remoteSnapshots[1];
            double duration = second.ServerTime - first.ServerTime;
            float t = duration > 0d
                ? Mathf.Clamp01((float)((renderTime - first.ServerTime) / duration))
                : 1f;

            Vector3 position = Vector3.Lerp(first.Position, second.Position, t);
            float yaw = Mathf.LerpAngle(first.Yaw, second.Yaw, t);
            ApplyRemoteState(position, yaw);
        }

        private void ApplyRemoteState(Vector3 position, float yaw)
        {
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        [Server]
        private void IgnoreOtherPlayerCollisions()
        {
            NetworkPlayerMotor[] players = FindObjectsOfType<NetworkPlayerMotor>();
            for (int index = 0; index < players.Length; index++)
            {
                NetworkPlayerMotor other = players[index];
                if (other != this && other.motor != null && other.gameObject.scene == gameObject.scene)
                {
                    motor.IgnoreCollisionWith(other.motor);
                }
            }
        }

        private static bool IsNewerSequence(uint candidate, uint baseline)
        {
            return unchecked((int)(candidate - baseline)) > 0;
        }
    }
}
