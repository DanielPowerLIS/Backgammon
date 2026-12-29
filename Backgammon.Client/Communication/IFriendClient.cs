using System.Threading.Tasks;

using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Communication
{
    internal interface IFriendClient
    {
        Task<Friend[]> GetFriendsAsync(string sessionId);

        Task<PendingFriendRequest[]> GetFriendRequestsAsync(string sessionId);

        Task AcceptFriendRequestAsync(string sessionId, int friendRequestId);

        Task RejectFriendRequestAsync(string sessionId, int friendRequestId);

        Task SendFriendRequestAsync(string sessionId, string identifier, bool byEmail);

        Task RemoveFriendAsync(string sessionId, int friendAccountId);
    }
}
