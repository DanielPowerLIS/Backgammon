using System.ServiceModel;
using System;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Session;

namespace Backgammon.Client.Controllers.Invitations
{
    internal class InvitationController
    {
        private readonly IInvitationClient _client;
        private readonly string _sessionId;
        private bool _registered;

        public InvitationController()
            : this(CreateClient)
        {
        }

        internal InvitationController(Func<InstanceContext, IInvitationClient> createClient)
        {
            PlayerSession session = PlayerSessionContext.GetSession();

            _sessionId = session.SessionId;
            Callback = new InvitationCallback();

            var context = new InstanceContext(Callback);
            _client = createClient(context);
        }

        private static IInvitationClient CreateClient(InstanceContext context)
        {
            return new InvitationClient(context);
        }

        public InvitationCallback Callback { get; }

        public async Task RegisterAsync()
        {
            if (!_registered)
            {
                await _client.RegisterAsync(_sessionId);
                _registered = true;
            }
        }

        public async Task SendInvitationAsync(string roomId, int friendAccountId)
        {
            await _client.SendInvitationAsync(_sessionId, roomId, friendAccountId);
        }

        public async Task<string> AcceptInvitationAsync(string invitationId)
        {
            string roomId = await _client.AcceptInvitationAsync(_sessionId, invitationId);

            return roomId;
        }

        public async Task RejectInvitationAsync(string invitationId)
        {
            await _client.RejectInvitationAsync(_sessionId, invitationId);
        }

        public async Task CloseAsync()
        {
            try
            {
                if (_registered)
                {
                    await _client.UnregisterAsync(_sessionId);
                    _registered = false;
                }
            }
            finally
            {
                _client.Close();
            }
        }
    }
}
