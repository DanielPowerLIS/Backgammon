using System.ServiceModel;

using Backgammon.Server.Services.Data;

namespace Backgammon.Server.Services.Contracts
{
    public interface IInvitationCallback
    {
        [OperationContract(IsOneWay = true)]
        void OnInvitationReceived(Invitation invitation);

        [OperationContract(IsOneWay = true)]
        void OnInvitationClosed(string invitationId);
    }
}
