using System.Collections.Generic;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Services.Data.Invitations
{
    internal class InvitationInbox
    {
        internal Entrance Entrance { get; } = new Entrance();

        internal int PlayerId { get; set; }

        internal string SessionId { get; set; }

        internal IInvitationCallback Callback { get; set; }

        internal InvitationEntry Active { get; set; }

        internal Queue<InvitationEntry> Pending { get; } = new Queue<InvitationEntry>();
    }
}
