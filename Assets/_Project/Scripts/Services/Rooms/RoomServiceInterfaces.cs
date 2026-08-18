using System;
using System.Collections.Generic;
using Mirror;

namespace ColdChain.Rooms
{
    public interface IPlayerProfileSource
    {
        IReadOnlyList<PlayerProfile> Profiles { get; }
        bool TryGet(string playerId, out PlayerProfile profile);
    }

    public interface IRoomClientGateway
    {
        event Action<bool> ConnectionChanged;
        event Action<RoomSummary[]> RoomListChanged;
        event Action<RoomSnapshot> RoomChanged;
        event Action<RoomCommandType, RoomErrorCode, string, string> OperationCompleted;
        event Action<ClientRoomScene> SceneRequested;

        bool IsConnected { get; }
        PlayerProfile CurrentProfile { get; }

        void SelectProfile(PlayerProfile profile);
        void RefreshRooms();
        void CreateRoom(string roomName, string password, int maxPlayers, CharacterType character);
        void JoinRoom(string roomCode, string password, CharacterType character);
        void LeaveRoom();
        void CloseRoom();
        void SetReady(bool ready);
        void ChangeCharacter(CharacterType character);
        void StartGame();
        void NotifySceneReady(ClientRoomScene scene);
    }

    /// <summary>
    /// Backend 2.0 的服务端控制面端口。1.0 实现仅保存最新内存快照；未来的 WSS 实现
    /// 可在不改 RoomServerService 的情况下上报房间状态并接收 backend 生命周期指令。
    /// </summary>
    public interface IRoomLifecycleGateway
    {
        RoomSummary[] GetInitialRooms();
        void PublishRooms(RoomSummary[] rooms);
        void PublishRoom(RoomSnapshot room);
        void PublishRoomDestroyed(string roomCode);
    }

    public interface IRoomConnectionLookup
    {
        bool TryGetRoomId(NetworkConnection connection, out Guid roomId);
    }
}
