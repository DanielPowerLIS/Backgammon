using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Communication
{
    internal class InvitationClient : IInvitationClient
    {
        private const string EndpointName = "NetTcpBinding_IInvitationService";
        private readonly IInvitationService _serviceClient;
        private readonly ICommunicationObject _channel;

        public InvitationClient(InstanceContext callbackContext)
            : this(new InvitationServiceClient(callbackContext, EndpointName))
        {
        }

        private InvitationClient(InvitationServiceClient client) : this(client, client)
        {
        }

        internal InvitationClient(IInvitationService serviceClient, ICommunicationObject channel)
        {
            _serviceClient = serviceClient;
            _channel = channel;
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
            return await _serviceClient.AcceptInvitationAsync(sessionId, invitationId);
        }

        public async Task RejectInvitationAsync(string sessionId, string invitationId)
        {
            await _serviceClient.RejectInvitationAsync(sessionId, invitationId);
        }

        public void Close()
        {
            ServiceChannelCloser.CloseDuplexChannel(_channel);
        }
    }
}
