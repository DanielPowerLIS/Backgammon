using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.GuestAccessReference;

namespace Backgammon.Client.Communication
{
    internal class GuestAccessClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IGuestAccessService";
        private readonly Func<(IGuestAccessService Service, ICommunicationObject Channel)> _connect;

        public GuestAccessClient() : this(Connect)
        {
        }

        internal GuestAccessClient(Func<(IGuestAccessService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<PlayerSession> AccessAsGuestAsync()
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.AccessAsGuestAsync());
        }

        private static (IGuestAccessService Service, ICommunicationObject Channel) Connect()
        {
            var client = new GuestAccessServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
