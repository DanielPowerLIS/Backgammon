using System;

namespace Backgammon.Server.Services.Data.Invitations
{
    internal class InvitationEntry
    {
        internal string InvitationId { get; set; }

        internal string RoomId { get; set; }

        internal int HostPlayerId { get; set; }

        internal int RecipientPlayerId { get; set; }

        internal string HostUsername { get; set; }

        internal DateTime ExpiresAtUtc { get; set; }
    }
}
