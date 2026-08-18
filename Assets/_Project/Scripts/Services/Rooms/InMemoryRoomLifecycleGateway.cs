namespace ColdChain.Rooms
{
    public sealed class InMemoryRoomLifecycleGateway : IRoomLifecycleGateway
    {
        private RoomSummary[] latestRooms = new RoomSummary[0];

        public RoomSummary[] GetInitialRooms()
        {
            return new RoomSummary[0];
        }

        public void PublishRooms(RoomSummary[] rooms)
        {
            latestRooms = rooms ?? new RoomSummary[0];
        }

        public void PublishRoom(RoomSnapshot room)
        {
        }

        public void PublishRoomDestroyed(string roomCode)
        {
        }

        public RoomSummary[] GetLatestRoomsForDiagnostics()
        {
            return latestRooms;
        }
    }
}
