using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Controllers.Friends
{
    internal class FriendController
    {
        private readonly IFriendClient _friendClient;

        public FriendController()
            : this(new FriendClient())
        {
        }

        internal FriendController(IFriendClient friendClient)
        {
            _friendClient = friendClient;
        }

        public async Task<Friend[]> GetFriendsAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            Friend[] friends = await GetFriendsAsync(sessionId);
            return friends;
        }

        public async Task<Friend[]> GetFriendsAsync(string sessionId)
        {
            Friend[] friends = await _friendClient.GetFriendsAsync(sessionId);

            return friends;
        }

        public async Task<PendingFriendRequest[]> GetFriendRequestsAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            PendingFriendRequest[] friendRequests = await _friendClient.GetFriendRequestsAsync(sessionId);
            
            return friendRequests;
        }

        public async Task AcceptFriendRequestAsync(int friendRequestId)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            await _friendClient.AcceptFriendRequestAsync(sessionId, friendRequestId);
        }

        public async Task RejectFriendRequestAsync(int friendRequestId)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            await _friendClient.RejectFriendRequestAsync(sessionId, friendRequestId);
        }

        public async Task SendFriendRequestAsync(string identifier, bool byEmail)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            await _friendClient.SendFriendRequestAsync(sessionId, identifier, byEmail);
        }

        public async Task RemoveFriendAsync(int friendAccountId)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;

            await _friendClient.RemoveFriendAsync(sessionId, friendAccountId);
        }
    }
}
