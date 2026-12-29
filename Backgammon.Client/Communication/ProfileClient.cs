using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.ProfileReference;

namespace Backgammon.Client.Communication
{
    internal class ProfileClient : IProfileClient
    {
        private static readonly string EndpointConfigurationName =
            "NetTcpBinding_IProfileService";

        public async Task<PlayerProfile> GetPlayerProfileAsync(string sessionId)
        {
            var serviceClient = new ProfileServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                PlayerProfile playerProfile = await serviceClient.GetPlayerProfileAsync(sessionId);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return playerProfile;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<PlayerProfile> GetFriendProfileAsync(string sessionId, int friendAccountId)
        {
            var serviceClient = new ProfileServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                PlayerProfile playerProfile =
                    await serviceClient.GetFriendProfileAsync(sessionId, friendAccountId);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return playerProfile;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<Avatar[]> GetAvailableAvatarsAsync(string sessionId)
        {
            var serviceClient = new ProfileServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                var avatars = await serviceClient.GetAvailableAvatarsAsync(sessionId);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return avatars;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task ChangeAvatarAsync(string sessionId, int idAvatar)
        {
            var serviceClient = new ProfileServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.ChangeAvatarAsync(sessionId, idAvatar);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task UpdateDescriptionAsync(string sessionId, string description)
        {
            var serviceClient = new ProfileServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.UpdateDescriptionAsync(sessionId, description);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

    }
}
