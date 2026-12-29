using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.LeaderboardReference;

namespace Backgammon.Client.Communication
{
    internal class LeaderboardClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_ILeaderboardService";
        private readonly Func<(ILeaderboardService Service, ICommunicationObject Channel)> _connect;

        public LeaderboardClient() : this(Connect)
        {
        }

        internal LeaderboardClient(Func<(ILeaderboardService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<PlayerStanding[]> GetLeaderboardAsync()
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetLeaderboardAsync());
        }

        private static (ILeaderboardService Service, ICommunicationObject Channel) Connect()
        {
            var client = new LeaderboardServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
