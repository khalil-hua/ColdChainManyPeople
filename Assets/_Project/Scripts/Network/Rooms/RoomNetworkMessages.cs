using System;
using Mirror;

namespace ColdChain.Rooms
{
    public enum RoomCommandType : byte
    {
        Refresh,
        Create,
        Join,
        Leave,
        Close,
        SetReady,
        ChangeCharacter,
        StartGame
    }

    public enum ClientRoomScene : byte
    {
        Offline,
        Room,
        Game
    }

    public struct ClientHelloMessage : IMessageBase
    {
        public string PlayerId;
        public string PlayerName;

        public void Serialize(NetworkWriter writer)
        {
            writer.WriteString(PlayerId);
            writer.WriteString(PlayerName);
        }

        public void Deserialize(NetworkReader reader)
        {
            PlayerId = reader.ReadString();
            PlayerName = reader.ReadString();
        }
    }

    public struct RoomCommandMessage : IMessageBase
    {
        public RoomCommandType Command;
        public string RoomCode;
        public string RoomName;
        public string Password;
        public int MaxPlayers;
        public CharacterType Character;
        public bool Ready;

        public void Serialize(NetworkWriter writer)
        {
            writer.WriteByte((byte)Command);
            writer.WriteString(RoomCode);
            writer.WriteString(RoomName);
            writer.WriteString(Password);
            writer.WriteInt32(MaxPlayers);
            writer.WriteByte((byte)Character);
            writer.WriteBoolean(Ready);
        }

        public void Deserialize(NetworkReader reader)
        {
            Command = (RoomCommandType)reader.ReadByte();
            RoomCode = reader.ReadString();
            RoomName = reader.ReadString();
            Password = reader.ReadString();
            MaxPlayers = reader.ReadInt32();
            Character = (CharacterType)reader.ReadByte();
            Ready = reader.ReadBoolean();
        }
    }

    public struct RoomListMessage : IMessageBase
    {
        public RoomSummary[] Rooms;

        public void Serialize(NetworkWriter writer)
        {
            RoomWireSerializer.WriteRoomSummaries(writer, Rooms);
        }

        public void Deserialize(NetworkReader reader)
        {
            Rooms = RoomWireSerializer.ReadRoomSummaries(reader);
        }
    }

    public struct RoomSnapshotMessage : IMessageBase
    {
        public RoomSnapshot Snapshot;

        public void Serialize(NetworkWriter writer)
        {
            RoomWireSerializer.WriteRoomSnapshot(writer, Snapshot);
        }

        public void Deserialize(NetworkReader reader)
        {
            Snapshot = RoomWireSerializer.ReadRoomSnapshot(reader);
        }
    }

    public struct RoomResultMessage : IMessageBase
    {
        public RoomCommandType Command;
        public RoomErrorCode Error;
        public string Message;
        public string RoomCode;

        public void Serialize(NetworkWriter writer)
        {
            writer.WriteByte((byte)Command);
            writer.WriteByte((byte)Error);
            writer.WriteString(Message);
            writer.WriteString(RoomCode);
        }

        public void Deserialize(NetworkReader reader)
        {
            Command = (RoomCommandType)reader.ReadByte();
            Error = (RoomErrorCode)reader.ReadByte();
            Message = reader.ReadString();
            RoomCode = reader.ReadString();
        }
    }

    public struct RoomSceneMessage : IMessageBase
    {
        public ClientRoomScene Scene;
        public string RoomCode;

        public void Serialize(NetworkWriter writer)
        {
            writer.WriteByte((byte)Scene);
            writer.WriteString(RoomCode);
        }

        public void Deserialize(NetworkReader reader)
        {
            Scene = (ClientRoomScene)reader.ReadByte();
            RoomCode = reader.ReadString();
        }
    }

    public struct ClientSceneReadyMessage : IMessageBase
    {
        public ClientRoomScene Scene;

        public void Serialize(NetworkWriter writer)
        {
            writer.WriteByte((byte)Scene);
        }

        public void Deserialize(NetworkReader reader)
        {
            Scene = (ClientRoomScene)reader.ReadByte();
        }
    }

    internal static class RoomWireSerializer
    {
        private const int MaxRoomCount = 1024;
        private const int MaxMemberCount = RoomRules.MaxCapacity;

        public static void WriteRoomSummaries(NetworkWriter writer, RoomSummary[] rooms)
        {
            int count = rooms != null ? rooms.Length : 0;
            writer.WriteInt32(count);
            for (int index = 0; index < count; index++)
            {
                WriteRoomSummary(writer, rooms[index]);
            }
        }

        public static RoomSummary[] ReadRoomSummaries(NetworkReader reader)
        {
            int count = ReadSafeCount(reader, MaxRoomCount);
            RoomSummary[] rooms = new RoomSummary[count];
            for (int index = 0; index < count; index++)
            {
                rooms[index] = ReadRoomSummary(reader);
            }

            return rooms;
        }

        public static void WriteRoomSnapshot(NetworkWriter writer, RoomSnapshot snapshot)
        {
            WriteRoomSummary(writer, snapshot.Summary);
            int count = snapshot.Members != null ? snapshot.Members.Length : 0;
            writer.WriteInt32(count);
            for (int index = 0; index < count; index++)
            {
                RoomMemberSnapshot member = snapshot.Members[index];
                writer.WriteString(member.PlayerId);
                writer.WriteString(member.PlayerName);
                writer.WriteByte((byte)member.Character);
                writer.WriteByte(member.SlotIndex);
                writer.WriteBoolean(member.IsOwner);
                writer.WriteBoolean(member.IsReady);
            }
        }

        public static RoomSnapshot ReadRoomSnapshot(NetworkReader reader)
        {
            RoomSnapshot snapshot = new RoomSnapshot
            {
                Summary = ReadRoomSummary(reader)
            };

            int count = ReadSafeCount(reader, MaxMemberCount);
            snapshot.Members = new RoomMemberSnapshot[count];
            for (int index = 0; index < count; index++)
            {
                snapshot.Members[index] = new RoomMemberSnapshot
                {
                    PlayerId = reader.ReadString(),
                    PlayerName = reader.ReadString(),
                    Character = (CharacterType)reader.ReadByte(),
                    SlotIndex = reader.ReadByte(),
                    IsOwner = reader.ReadBoolean(),
                    IsReady = reader.ReadBoolean()
                };
            }

            return snapshot;
        }

        private static void WriteRoomSummary(NetworkWriter writer, RoomSummary room)
        {
            writer.WriteString(room.RoomCode);
            writer.WriteString(room.RoomName);
            writer.WriteString(room.OwnerPlayerId);
            writer.WriteString(room.OwnerName);
            writer.WriteBoolean(room.HasPassword);
            writer.WriteByte(room.MaxPlayers);
            writer.WriteByte(room.JoinedPlayers);
            writer.WriteByte((byte)room.State);
        }

        private static RoomSummary ReadRoomSummary(NetworkReader reader)
        {
            return new RoomSummary
            {
                RoomCode = reader.ReadString(),
                RoomName = reader.ReadString(),
                OwnerPlayerId = reader.ReadString(),
                OwnerName = reader.ReadString(),
                HasPassword = reader.ReadBoolean(),
                MaxPlayers = reader.ReadByte(),
                JoinedPlayers = reader.ReadByte(),
                State = (RoomState)reader.ReadByte()
            };
        }

        private static int ReadSafeCount(NetworkReader reader, int maximum)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > maximum)
            {
                throw new InvalidOperationException($"Room message count {count} is outside 0-{maximum}.");
            }

            return count;
        }
    }
}
