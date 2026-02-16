using System;
using System.Security.Cryptography;
using System.Text;

namespace Shop.Data.Services
{
    public static class SecurityService
    {
        public static (string Hash, string Salt) HashPassword(string password)
        {
            var saltBytes = new byte[32];
            using (var provider = RandomNumberGenerator.Create())
            {
                provider.GetBytes(saltBytes);
                    
            }
            var salt = Convert.ToBase64String(saltBytes);

            using (var rfc2898DeriveBytes = new Rfc2898DeriveBytes(password, saltBytes, 10000, HashAlgorithmName.SHA256))
            {
                var hash = Convert.ToBase64String(rfc2898DeriveBytes.GetBytes(32));
                return (hash, salt);
            }
        }

        public static bool VerifyPassword(string enteredPassword, string storedHash, string storedSalt)
        {
            var saltBytes = Convert.FromBase64String(storedSalt);
            using (var rfc2898DeriveBytes = new Rfc2898DeriveBytes(enteredPassword, saltBytes, 10000, HashAlgorithmName.SHA256))
            {
                var hash = Convert.ToBase64String(rfc2898DeriveBytes.GetBytes(32));
                return hash == storedHash;
            }
        }
    }
}