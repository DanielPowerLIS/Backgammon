using Backgammon.Server.Services.Contracts;

namespace Backgammon.Server.Services.Data.Invitations
{
    internal class InvitationNotice
    {
        internal InvitationNotice(IInvitationCallback callback, InvitationEntry entry, bool isClosing)
        {
            Callback = callback;
            Entry = entry;
            IsClosing = isClosing;
        }

        internal IInvitationCallback Callback { get; }

        internal InvitationEntry Entry { get; }

        internal bool IsClosing { get; }
    }
}
