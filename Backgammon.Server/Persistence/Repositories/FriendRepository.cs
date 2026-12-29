using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;

namespace Backgammon.Server.Persistence.Repositories
{
    internal class FriendRepository : IFriendRepository
    {
        private readonly Func<IBackgammonDataContext> _openContext;

        public FriendRepository()
            : this(() => new BackgammonEntities())
        {
        }

        internal FriendRepository(Func<IBackgammonDataContext> openContext)
        {
            _openContext = openContext;
        }

        public async Task<int> GetFriendProfileIdAsync(int profileId, int friendAccountId)
        {
            if (friendAccountId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(friendAccountId));
            }

            int friendProfileId;

            using (IBackgammonDataContext databaseContext = _openContext())
            {
                int ownAccountId = await databaseContext.Accounts
                    .Where(account => account.IdProfileFK == profileId)
                    .Select(account => account.IdAccountPK)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);

                if (ownAccountId <= 0)
                {
                    throw new KeyNotFoundException("The requesting account was not found.");
                }

                int firstAccountId = Math.Min(ownAccountId, friendAccountId);
                int secondAccountId = Math.Max(ownAccountId, friendAccountId);

                bool areFriends = await databaseContext.FriendShips
                    .AnyAsync(friendship =>
                        friendship.AccountOneId == firstAccountId &&
                        friendship.AccountTwoId == secondAccountId)
                    .ConfigureAwait(false);

                if (!areFriends)
                {
                    throw new KeyNotFoundException("The friendship was not found.");
                }

                friendProfileId = await databaseContext.Accounts
                    .Where(account => account.IdAccountPK == friendAccountId)
                    .Select(account => account.IdProfileFK)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);

                if (friendProfileId <= 0)
                {
                    throw new KeyNotFoundException("The friend's profile was not found.");
                }
            }

            return friendProfileId;
        }

        public async Task<List<Account>> GetFriendsAsync(int profileId)
        {
            List<Account> friendAccounts;

            using (IBackgammonDataContext databaseContext = _openContext())
            {
                int accountId = await (from account in databaseContext.Accounts
                    where account.IdProfileFK == profileId
                    select account.IdAccountPK)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);

                if (accountId <= 0)
                {
                    friendAccounts = new List<Account>();
                    return friendAccounts;
                }

                IQueryable<int> friendsFromFirstSide = from friendship in databaseContext.FriendShips
                    where friendship.AccountOneId == accountId
                        && friendship.AccountTwoId != accountId
                    select friendship.AccountTwoId;

                IQueryable<int> friendsFromSecondSide = from friendship in databaseContext.FriendShips 
                    where friendship.AccountTwoId == accountId
                        && friendship.AccountOneId != accountId
                    select friendship.AccountOneId;

                List<int> friendAccountIds = await friendsFromFirstSide.Union(friendsFromSecondSide).ToListAsync()
                    .ConfigureAwait(false);

                IQueryable<Account> friendAccountQuery = from account in databaseContext.Accounts
                    where friendAccountIds.Contains(account.IdAccountPK)
                    select account;

                friendAccounts = await friendAccountQuery
                    .Include("Profile")
                    .AsNoTracking()
                    .ToListAsync()
                    .ConfigureAwait(false);
            }

            return friendAccounts;
        }

        public async Task<List<FriendRequest>> GetIncomingRequestsAsync(int profileId)
        {
            List<FriendRequest> friendRequests = new List<FriendRequest>();

            using (IBackgammonDataContext databaseContext = _openContext())
            {
                int accountId = await(
                    from account in databaseContext.Accounts
                    where account.IdProfileFK == profileId
                    select account.IdAccountPK)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);

                if (accountId > 0)
                {
                    IQueryable<FriendRequest> friendRequestQuery =
                        from friendRequest in databaseContext.FriendRequests
                        where friendRequest.ReceivingAccountFK == accountId
                        select friendRequest;

                    friendRequests = await friendRequestQuery
                        .Include("Account.Profile")
                        .AsNoTracking()
                        .OrderBy(friendRequest => friendRequest.IdFriendRequestPK)
                        .ToListAsync()
                        .ConfigureAwait(false);
                }
            }

            return friendRequests;
        }

        public async Task AcceptFriendRequestAsync(int profileId, int friendRequestId)
        {
            using (IBackgammonDataContext databaseContext = _openContext())
            using (var transaction = databaseContext.BeginTransaction())
            {
                FriendRequest friendRequest = await FindIncomingRequestAsync(
                    databaseContext, profileId, friendRequestId).ConfigureAwait(false);

                int firstAccountId = Math.Min(friendRequest.IssuingAccountFK, friendRequest.ReceivingAccountFK);
                int secondAccountId = Math.Max(friendRequest.IssuingAccountFK, friendRequest.ReceivingAccountFK);

                bool friendshipExists = await databaseContext.FriendShips.AnyAsync(friendships =>
                    friendships.AccountOneId == firstAccountId &&
                    friendships.AccountTwoId == secondAccountId).ConfigureAwait(false);

                if (friendshipExists)
                {
                    throw new ArgumentException("The friendship already exists.", nameof(friendRequestId));
                }

                var friendship = new FriendShip
                {
                    AccountOneId = firstAccountId,
                    AccountTwoId = secondAccountId
                };

                databaseContext.FriendShips.Add(friendship);
                databaseContext.FriendRequests.Remove(friendRequest);

                await databaseContext.SaveChangesAsync().ConfigureAwait(false);
                transaction.Commit();
            }
        }

        public async Task RejectFriendRequestAsync(int profileId, int friendRequestId)
        {
            using (IBackgammonDataContext databaseContext = _openContext())
            {
                FriendRequest friendRequest = await FindIncomingRequestAsync(
                    databaseContext, profileId, friendRequestId).ConfigureAwait(false);

                databaseContext.FriendRequests.Remove(friendRequest);

                await databaseContext.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        public async Task RemoveFriendAsync(int profileId, int friendAccountId)
        {
            if (friendAccountId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(friendAccountId));
            }

            using (IBackgammonDataContext databaseContext = _openContext())
            {
                int ownAccountId = await databaseContext.Accounts
                    .Where(account => account.IdProfileFK == profileId)
                    .Select(account => account.IdAccountPK)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);

                if (ownAccountId <= 0)
                {
                    throw new KeyNotFoundException("The requesting account was not found.");
                }

                int firstAccountId = Math.Min(ownAccountId, friendAccountId);
                int secondAccountId = Math.Max(ownAccountId, friendAccountId);

                FriendShip friendship = await databaseContext.FriendShips
                    .FirstOrDefaultAsync(item =>
                        item.AccountOneId == firstAccountId &&
                        item.AccountTwoId == secondAccountId)
                    .ConfigureAwait(false);

                if (friendship == null)
                {
                    throw new KeyNotFoundException("The friendship was not found.");
                }

                databaseContext.FriendShips.Remove(friendship);
                await databaseContext.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        private async Task<FriendRequest> FindIncomingRequestAsync(
            IBackgammonDataContext databaseContext, int profileId, int friendRequestId)
        {
            if (friendRequestId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(friendRequestId));
            }

            FriendRequest friendRequest = await databaseContext.FriendRequests
                .FirstOrDefaultAsync(item =>
                    item.IdFriendRequestPK == friendRequestId &&
                    item.Account1.IdProfileFK == profileId)
                .ConfigureAwait(false);

            if (friendRequest == null)
            {
                throw new KeyNotFoundException("The incoming friend request was not found.");
            }

            return friendRequest;
        }

        public async Task SendFriendRequestAsync(int profileId, string identifier, bool byEmail)
        {
            string value = NormalizeIdentifier(identifier, byEmail);

            using (IBackgammonDataContext databaseContext = _openContext())
            using (var transaction = databaseContext.BeginTransaction(IsolationLevel.Serializable))
            {
                Account sender = await databaseContext.Accounts
                    .SingleOrDefaultAsync(account => account.IdProfileFK == profileId)
                    .ConfigureAwait(false);

                if (sender == null)
                {
                    throw new KeyNotFoundException("The requesting account was not found.");
                }

                Account recipient = await FindRecipientAsync(databaseContext, value, byEmail)
                    .ConfigureAwait(false);

                await ValidateRelationshipAsync(
                    databaseContext, sender.IdAccountPK, recipient.IdAccountPK).ConfigureAwait(false);

                var friendRequest = new FriendRequest
                {
                    IssuingAccountFK = sender.IdAccountPK,
                    ReceivingAccountFK = recipient.IdAccountPK
                };

                databaseContext.FriendRequests.Add(friendRequest);
                await databaseContext.SaveChangesAsync().ConfigureAwait(false);

                transaction.Commit();
            }
        }

        private string NormalizeIdentifier(string identifier, bool byEmail)
        {
            if (string.IsNullOrWhiteSpace(identifier))
            {
                throw new FriendRequestRejectedException(ErrorCodes.InvalidInput);
            }

            string value = identifier.Trim();

            if (byEmail && (value.Length > 100 || !value.Contains("@")))
            {
                throw new FriendRequestRejectedException(ErrorCodes.InvalidInput);
            }

            if (!byEmail)
            {
                if (value.Length != 8)
                {
                    throw new FriendRequestRejectedException(ErrorCodes.InvalidInput);
                }

                value = value.ToUpperInvariant();
            }

            return value;
        }

        private async Task<Account> FindRecipientAsync( 
            IBackgammonDataContext databaseContext, string identifier, bool byEmail)
        {
            IQueryable<Account> accounts = databaseContext.Accounts;

            if (byEmail)
            {
                accounts = accounts.Where(account => account.Email == identifier);
            }
            else
            {
                accounts = accounts.Where(account => account.AccountCode == identifier);
            }

            Account recipient = await accounts.FirstOrDefaultAsync().ConfigureAwait(false);

            if (recipient == null)
            {
                throw new FriendRequestRejectedException(ErrorCodes.FriendRecipientNotFound);
            }

            return recipient;
        }

        private async Task ValidateRelationshipAsync(IBackgammonDataContext databaseContext, int senderId, int recipientId)
        {
            if (senderId == recipientId)
            {
                throw new FriendRequestRejectedException(ErrorCodes.CannotAddSelf);
            }

            int firstAccountId = Math.Min(senderId, recipientId);
            int secondAccountId = Math.Max(senderId, recipientId);

            bool areFriends = await databaseContext.FriendShips.AnyAsync(friendship =>
                friendship.AccountOneId == firstAccountId &&
                friendship.AccountTwoId == secondAccountId).ConfigureAwait(false);

            if (areFriends)
            {
                throw new FriendRequestRejectedException(ErrorCodes.AlreadyFriends);
            }

            bool friendRequestExists = await databaseContext.FriendRequests.AnyAsync(friendRequest =>
                (friendRequest.IssuingAccountFK == senderId && friendRequest.ReceivingAccountFK == recipientId) ||
                (friendRequest.IssuingAccountFK == recipientId && friendRequest.ReceivingAccountFK == senderId))
                .ConfigureAwait(false);

            if (friendRequestExists)
            {
                throw new FriendRequestRejectedException(ErrorCodes.FriendRequestAlreadyPending);
            }
        }

    }
}
