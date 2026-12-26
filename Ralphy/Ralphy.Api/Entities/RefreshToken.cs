using Ralphy.Api.Entities.Enums;

namespace Ralphy.Api.Entities
{
    public class RefreshToken : BaseEntity
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public string? ReplacedByToken { get; set; }
        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
        public bool IsRevoked => RevokedAt != null;
        public bool IsActive => !IsRevoked && !IsExpired;
        public UserType UserType { get; set; } = UserType.Ralphy;

        /// <summary>
        /// Points into the table that UserType names, so it has no foreign key: a
        /// constraint to Users would refuse the tokens of the other account types.
        /// </summary>
        public int UserId { get; set; }
    }
}