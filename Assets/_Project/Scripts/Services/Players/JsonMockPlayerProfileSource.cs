using System;
using System.Collections.Generic;
using UnityEngine;

namespace ColdChain.Rooms
{
    /// <summary>Reads the local 1.0 test-player list from Resources.</summary>
    public sealed class JsonMockPlayerProfileSource : IPlayerProfileSource
    {
        [Serializable]
        private sealed class ProfileCollection
        {
            public PlayerProfile[] players = new PlayerProfile[0];
        }

        private readonly List<PlayerProfile> profiles = new List<PlayerProfile>();

        public JsonMockPlayerProfileSource()
        {
            TextAsset json = Resources.Load<TextAsset>("MockBackendData");
            if (json != null)
            {
                ProfileCollection collection = JsonUtility.FromJson<ProfileCollection>(json.text);
                if (collection != null && collection.players != null)
                {
                    for (int index = 0; index < collection.players.Length; index++)
                    {
                        PlayerProfile profile = collection.players[index];
                        if (IsValid(profile) && !Contains(profile.PlayerId))
                        {
                            profiles.Add(profile);
                        }
                    }
                }
            }

            if (profiles.Count == 0)
            {
                profiles.Add(new PlayerProfile("P001", "玩家1"));
                profiles.Add(new PlayerProfile("P002", "玩家2"));
                profiles.Add(new PlayerProfile("P003", "玩家3"));
                profiles.Add(new PlayerProfile("P004", "玩家4"));
            }
        }

        public IReadOnlyList<PlayerProfile> Profiles => profiles;

        public bool TryGet(string playerId, out PlayerProfile profile)
        {
            for (int index = 0; index < profiles.Count; index++)
            {
                if (string.Equals(profiles[index].PlayerId, playerId, StringComparison.Ordinal))
                {
                    profile = profiles[index];
                    return true;
                }
            }

            profile = default(PlayerProfile);
            return false;
        }

        private bool Contains(string playerId)
        {
            PlayerProfile ignored;
            return TryGet(playerId, out ignored);
        }

        private static bool IsValid(PlayerProfile profile)
        {
            return !string.IsNullOrWhiteSpace(profile.PlayerId) &&
                   profile.PlayerId.Length <= RoomRules.MaxPlayerIdLength &&
                   !string.IsNullOrWhiteSpace(profile.PlayerName) &&
                   profile.PlayerName.Length <= RoomRules.MaxPlayerNameLength;
        }
    }
}
