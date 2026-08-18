using System;

namespace ColdChain.Rooms
{
    public enum CharacterType : byte
    {
        Character1 = 1,
        Character2 = 2,
        Character3 = 3,
        Character4 = 4
    }

    public enum RoomState : byte
    {
        Waiting,
        LoadingGame,
        Playing,
        Closing
    }

    public enum RoomErrorCode : byte
    {
        None,
        NotRegistered,
        InvalidRequest,
        DuplicatePlayer,
        RoomNotFound,
        PasswordRequired,
        WrongPassword,
        RoomFull,
        RoomNotJoinable,
        AlreadyInRoom,
        NotInRoom,
        NotOwner,
        MembersNotReady,
        SceneLoadFailed,
        ServerError
    }

    [Serializable]
    public struct PlayerProfile
    {
        public string PlayerId;
        public string PlayerName;

        public PlayerProfile(string playerId, string playerName)
        {
            PlayerId = playerId;
            PlayerName = playerName;
        }
    }

    [Serializable]
    public struct RoomSummary
    {
        public string RoomCode;
        public string RoomName;
        public string OwnerPlayerId;
        public string OwnerName;
        public bool HasPassword;
        public byte MaxPlayers;
        public byte JoinedPlayers;
        public RoomState State;
    }

    [Serializable]
    public struct RoomMemberSnapshot
    {
        public string PlayerId;
        public string PlayerName;
        public CharacterType Character;
        public byte SlotIndex;
        public bool IsOwner;
        public bool IsReady;
    }

    [Serializable]
    public struct RoomSnapshot
    {
        public RoomSummary Summary;
        public RoomMemberSnapshot[] Members;
    }

    public static class RoomRules
    {
        public const int MinCapacity = 2;
        public const int MaxCapacity = 8;
        public const int RoomCodeLength = 6;
        public const int MaxRoomNameLength = 24;
        public const int MaxPasswordLength = 32;
        public const int MaxPlayerIdLength = 64;
        public const int MaxPlayerNameLength = 24;

        public static bool IsValidCharacter(CharacterType value)
        {
            return value >= CharacterType.Character1 && value <= CharacterType.Character4;
        }
    }
}
