using System.ServiceModel;

using Backgammon.Server.Services.Implementations;

namespace Backgammon.Server.Services.Hosting
{
    internal class LeaderboardServiceHost
    {
        private readonly ServiceHost _serviceHost;

        public LeaderboardServiceHost()
        {
            _serviceHost = new ServiceHost(typeof(LeaderboardService));
        }

        public void Open()  
        {
            _serviceHost.Open();
        }

        public void Close()
        {
            try
            {
                if (_serviceHost.State == CommunicationState.Faulted)
                {
                    _serviceHost.Abort();
                }
                else
                {
                    _serviceHost.Close();
                }
            }
            finally
            {
                if (_serviceHost.State != CommunicationState.Closed)
                {
                    _serviceHost.Abort();
                }
            }
        }
    }
}