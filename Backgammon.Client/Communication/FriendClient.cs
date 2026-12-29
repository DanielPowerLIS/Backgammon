using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Communication
{
    internal class FriendClient : IFriendClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IFriendService";
        private readonly Func<(IFriendService Service, ICommunicationObject Channel)> _connect;

        public FriendClient() : this(Connect)
        {
        }

        internal FriendClient(Func<(IFriendService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<Friend[]> GetFriendsAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetFriendsAsync(sessionId));
        }

        public Task<PendingFriendRequest[]> GetFriendRequestsAsync(string sessionId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.GetFriendRequestsAsync(sessionId));
        }

        public Task AcceptFriendRequestAsync(string sessionId, int friendRequestId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.AcceptFriendRequestAsync(sessionId, friendRequestId));
        }

        public Task RejectFriendRequestAsync(string sessionId, int friendRequestId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.RejectFriendRequestAsync(sessionId, friendRequestId));
        }

        public Task SendFriendRequestAsync(string sessionId, string identifier, bool byEmail)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.SendFriendRequestAsync(sessionId, identifier, byEmail));
        }

        public Task RemoveFriendAsync(string sessionId, int friendAccountId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.RemoveFriendAsync(sessionId, friendAccountId));
        }

        private static (IFriendService Service, ICommunicationObject Channel) Connect()
        {
            var client = new FriendServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
