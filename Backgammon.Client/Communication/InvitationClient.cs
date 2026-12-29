using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Communication
{
    internal class InvitationClient : IInvitationClient
    {
        private const string EndpointName = "NetTcpBinding_IInvitationService";

        private readonly InvitationServiceClient _serviceClient;

        public InvitationClient(InstanceContext callbackContext)
        {
            _serviceClient = new InvitationServiceClient(callbackContext, EndpointName);
        }

        public async Task RegisterAsync(string sessionId)
        {
            await _serviceClient.RegisterAsync(sessionId);
        }

        public async Task UnregisterAsync(string sessionId)
        {
            await _serviceClient.UnregisterAsync(sessionId);
        }

        public async Task SendInvitationAsync(string sessionId, string roomId, int friendAccountId)
        {
            await _serviceClient.SendInvitationAsync(sessionId, roomId, friendAccountId);
        }

        public async Task<string> AcceptInvitationAsync(string sessionId, string invitationId)
        {
            string roomId = await _serviceClient.AcceptInvitationAsync(sessionId, invitationId);

            return roomId;
        }

        public async Task RejectInvitationAsync(string sessionId, string invitationId)
        {
            await _serviceClient.RejectInvitationAsync(sessionId, invitationId);
        }

        public void Close()
        {
            try
            {
                if (_serviceClient.State != CommunicationState.Faulted)
                {
                    _serviceClient.Close();
                }
            }
            finally
            {
                if (_serviceClient.State != CommunicationState.Closed)
                {
                    _serviceClient.Abort();
                }
            }
        }
    }
}
