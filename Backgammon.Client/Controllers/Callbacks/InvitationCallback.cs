using System;
using System.ServiceModel;

using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Controllers.Callbacks
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    internal class InvitationCallback : IInvitationServiceCallback
    {
        public event Action<Invitation> InvitationReceived;

        public event Action<string> InvitationClosed;

        public void OnInvitationReceived(Invitation invitation)
        {
            Action<Invitation> handler = InvitationReceived;

            if (handler != null)
            {
                handler.Invoke(invitation);
            }
        }

        public void OnInvitationClosed(string invitationId)
        {
            Action<string> handler = InvitationClosed;

            if (handler != null)
            {
                handler.Invoke(invitationId);
            }
        }
    }
}
