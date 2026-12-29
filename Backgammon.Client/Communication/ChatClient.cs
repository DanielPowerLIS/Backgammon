using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.ChatReference;

namespace Backgammon.Client.Communication
{
    internal class ChatClient : IChatClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IChatService";
        private readonly IChatService _serviceClient;
        private readonly ICommunicationObject _channel;

        public ChatClient(InstanceContext callbackContext)
            : this(new ChatServiceClient(callbackContext, EndpointConfigurationName))
        {
        }

        private ChatClient(ChatServiceClient client) : this(client, client)
        {
        }

        internal ChatClient(IChatService serviceClient, ICommunicationObject channel)
        {
            _serviceClient = serviceClient;
            _channel = channel;
        }

        public bool IsOpen => _channel.State == CommunicationState.Opened;

        public void Open()
        {
            _channel.Open();
        }

        public ChatMessage[] JoinLobbyChat(string sessionId, string roomId)
        {
            return _serviceClient.JoinLobbyChat(sessionId, roomId);
        }

        public async Task SendMessageAsync(string sessionId, string roomId, string message)
        {
            await _serviceClient.SendMessageAsync(sessionId, roomId, message);
        }

        public void LeaveLobbyChat(string sessionId, string roomId)
        {
            _serviceClient.LeaveLobbyChat(sessionId, roomId);
        }

        public void Close()
        {
            if (_channel.State == CommunicationState.Faulted)
            {
                _channel.Abort();
                return;
            }

            _channel.Close();
        }

        public void Abort()
        {
            _channel.Abort();
        }
    }
}
