using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.MatchReference;

namespace Backgammon.Client.Communication
{
    internal class MatchClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IMatchService";
        private readonly Func<(IMatchService Service, ICommunicationObject Channel)> _connect;

        public MatchClient() : this(Connect)
        {
        }

        internal MatchClient(Func<(IMatchService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<MatchSession> FindActiveMatchAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.FindActiveMatchAsync(sessionId));
        }

        public Task<MatchSession> StartMatchAsync(string sessionId, string roomId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.StartMatchAsync(sessionId, roomId));
        }

        public Task<MatchSession> JoinMatchAsync(string sessionId, string roomId, string matchId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.JoinMatchAsync(sessionId, roomId, matchId));
        }

        private static (IMatchService Service, ICommunicationObject Channel) Connect()
        {
            var client = new MatchServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
