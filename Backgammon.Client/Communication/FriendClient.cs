using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Communication
{
    internal class FriendClient : IFriendClient
    {
        private static readonly string EndpointConfigurationName = "NetTcpBinding_IFriendService";

        public async Task<Friend[]> GetFriendsAsync(string sessionId)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Friend[] friends = await serviceClient.GetFriendsAsync(sessionId);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return friends;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<PendingFriendRequest[]> GetFriendRequestsAsync(string sessionId)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                PendingFriendRequest[] friendRequests = await serviceClient.GetFriendRequestsAsync(sessionId);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return friendRequests;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task AcceptFriendRequestAsync(string sessionId, int friendRequestId)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.AcceptFriendRequestAsync(sessionId, friendRequestId);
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

        public async Task RejectFriendRequestAsync(string sessionId, int friendRequestId)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.RejectFriendRequestAsync(sessionId, friendRequestId);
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

        public async Task SendFriendRequestAsync(string sessionId, string identifier, bool byEmail)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.SendFriendRequestAsync(sessionId, identifier, byEmail);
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

        public async Task RemoveFriendAsync(string sessionId, int friendAccountId)
        {
            var serviceClient = new FriendServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.RemoveFriendAsync(sessionId, friendAccountId);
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
