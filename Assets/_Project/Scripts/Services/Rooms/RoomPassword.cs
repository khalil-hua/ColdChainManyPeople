using System;
using System.Security.Cryptography;

namespace ColdChain.Rooms
{
    internal sealed class RoomPassword
    {
        private const int Iterations = 10000;
        private readonly byte[] salt;
        private readonly byte[] hash;

        private RoomPassword(byte[] salt, byte[] hash)
        {
            this.salt = salt;
            this.hash = hash;
        }

        public static RoomPassword Create(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return null;
            }

            byte[] salt = new byte[16];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(password, salt, Iterations))
            {
                return new RoomPassword(salt, derive.GetBytes(32));
            }
        }

        public bool Verify(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return false;
            }

            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(password, salt, Iterations))
            {
                byte[] candidate = derive.GetBytes(hash.Length);
                int difference = candidate.Length ^ hash.Length;
                for (int index = 0; index < candidate.Length && index < hash.Length; index++)
                {
                    difference |= candidate[index] ^ hash[index];
                }

                return difference == 0;
            }
        }
    }
}
