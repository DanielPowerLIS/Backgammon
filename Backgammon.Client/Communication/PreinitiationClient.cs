using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.PreinitiationReference;

namespace Backgammon.Client.Communication
{
    internal class PreinitiationClient
    {
        private readonly IPreinitiationService _serviceClient;
        private readonly ICommunicationObject _channel;

        public PreinitiationClient(InstanceContext callbackContext)
            : this(new PreinitiationServiceClient(callbackContext))
        {
        }

        private PreinitiationClient(PreinitiationServiceClient client) : this(client, client)
        {
        }

        internal PreinitiationClient(IPreinitiationService serviceClient, ICommunicationObject channel)
        {
            _serviceClient = serviceClient;
            _channel = channel;
        }

        public Lobby CreateLobby(string sessionId)
        {
            try
            {
                return _serviceClient.CreateLobby(sessionId);
            }
            finally
            {
                ServiceChannelCloser.AbortFaultedChannel(_channel);
            }
        }

        public Task<Lobby> JoinLobbyAsync(string sessionId, string roomId)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.JoinLobbyAsync(sessionId, roomId));
        }

        public void Close()
        {
            ServiceChannelCloser.CloseDuplexChannel(_channel);
        }
    }
}
