using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.LobbyReference;

namespace Backgammon.Client.Communication
{
    internal class LobbyClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_ILobbyService";
        private readonly Func<(ILobbyService Service, ICommunicationObject Channel)> _connect;

        public LobbyClient() : this(Connect)
        {
        }

        internal LobbyClient(Func<(ILobbyService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task LeaveLobbyAsync(string sessionId, string roomId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.LeaveLobbyAsync(sessionId, roomId));
        }

        public Task KickGuestAsync(string sessionId, string roomId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.KickGuestAsync(sessionId, roomId));
        }

        private static (ILobbyService Service, ICommunicationObject Channel) Connect()
        {
            var client = new LobbyServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
