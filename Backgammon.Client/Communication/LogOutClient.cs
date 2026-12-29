using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.LogOutReference;

namespace Backgammon.Client.Communication
{
    internal class LogOutClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_ILogOutService";
        private readonly Func<(ILogOutService Service, ICommunicationObject Channel)> _connect;

        public LogOutClient() : this(Connect)
        {
        }

        internal LogOutClient(Func<(ILogOutService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task LogOutAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.LogOutAsync(sessionId));
        }

        private static (ILogOutService Service, ICommunicationObject Channel) Connect()
        {
            var client = new LogOutServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
