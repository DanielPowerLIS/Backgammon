using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class FriendRepositoryStub : IFriendRepository
    {
        public Func<int, List<Account>> ReadFriends { get; set; }
        public Func<int, List<FriendRequest>> ReadIncoming { get; set; }
        public Func<int, int, int> ReadFriendProfileId { get; set; }
        public Action<int, int, bool> RespondToRequest { get; set; }
        public Action<int, string, bool> SendRequest { get; set; }
        public Action<int, int> RemoveFriend { get; set; }

        public Task<List<Account>> GetFriendsAsync(int profileId)
        {
            return Task.FromResult(ReadFriends(profileId));
        }

        public Task<int> GetFriendProfileIdAsync(int profileId, int friendAccountId)
        {
            return Task.FromResult(ReadFriendProfileId(profileId, friendAccountId));
        }

        public Task<List<FriendRequest>> GetIncomingRequestsAsync(int profileId)
        {
            return Task.FromResult(ReadIncoming(profileId));
        }

        public Task AcceptFriendRequestAsync(int profileId, int friendRequestId)
        {
            RespondToRequest(profileId, friendRequestId, true);
            return Task.CompletedTask;
        }

        public Task RejectFriendRequestAsync(int profileId, int friendRequestId)
        {
            RespondToRequest(profileId, friendRequestId, false);
            return Task.CompletedTask;
        }

        public Task SendFriendRequestAsync(int profileId, string identifier, bool byEmail)
        {
            SendRequest(profileId, identifier, byEmail);
            return Task.CompletedTask;
        }

        public Task RemoveFriendAsync(int profileId, int friendAccountId)
        {
            RemoveFriend(profileId, friendAccountId);
            return Task.CompletedTask;
        }
    }
}
