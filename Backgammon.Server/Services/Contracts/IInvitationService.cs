using System.ServiceModel;

using Backgammon.Server.Services.Data.Invitations;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract(CallbackContract = typeof(IInvitationCallback))]
    public interface IInvitationService
    {
        [OperationContract]
        [FaultContract(typeof(InvitationFault))]
        void Register(string sessionId);

        [OperationContract]
        [FaultContract(typeof(InvitationFault))]
        void Unregister(string sessionId);

        [OperationContract]
        [FaultContract(typeof(InvitationFault))]
        void SendInvitation(string sessionId, string roomId, int friendAccountId);

        [OperationContract]
        [FaultContract(typeof(InvitationFault))]
        string AcceptInvitation(string sessionId, string invitationId);

        [OperationContract]
        [FaultContract(typeof(InvitationFault))]
        void RejectInvitation(string sessionId, string invitationId);
    }
}
