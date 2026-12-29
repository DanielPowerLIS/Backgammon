using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.ProfileReference;

namespace Backgammon.Client.Communication
{
    internal class ProfileClient : IProfileClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IProfileService";
        private readonly Func<(IProfileService Service, ICommunicationObject Channel)> _connect;

        public ProfileClient() : this(Connect)
        {
        }

        internal ProfileClient(Func<(IProfileService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<PlayerProfile> GetPlayerProfileAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetPlayerProfileAsync(sessionId));
        }

        public Task<PlayerProfile> GetFriendProfileAsync(string sessionId, int friendAccountId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetFriendProfileAsync(sessionId, friendAccountId));
        }

        public Task<Avatar[]> GetAvailableAvatarsAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetAvailableAvatarsAsync(sessionId));
        }

        public Task ChangeAvatarAsync(string sessionId, int idAvatar)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.ChangeAvatarAsync(sessionId, idAvatar));
        }

        public Task UpdateDescriptionAsync(string sessionId, string description)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.UpdateDescriptionAsync(sessionId, description));
        }

        private static (IProfileService Service, ICommunicationObject Channel) Connect()
        {
            var client = new ProfileServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
