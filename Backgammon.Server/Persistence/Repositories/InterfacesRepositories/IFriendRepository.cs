using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    internal interface IFriendRepository
    {
        Task<List<Account>> GetFriendsAsync(int profileId);

        Task<int> GetFriendProfileIdAsync(int profileId, int friendAccountId);

        Task<List<FriendRequest>> GetIncomingRequestsAsync(int profileId);

        Task AcceptFriendRequestAsync(int profileId, int friendRequestId);

        Task RejectFriendRequestAsync(int profileId, int friendRequestId);

        Task SendFriendRequestAsync(int profileId, string identifier, bool byEmail);

        Task RemoveFriendAsync(int profileId, int friendAccountId);
    }
}
