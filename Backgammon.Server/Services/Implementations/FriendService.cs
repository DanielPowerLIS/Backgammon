using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.ServiceModel;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Friends;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;
using Backgammon.Server.SupportServices.Logging;

using PersistenceAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Services.Implementations
{
    public class FriendService : IFriendService
    {
        private readonly IFriendRepository _friendRepository;
        private readonly PlayerSessionManager _playerSessionManager;
        private static readonly IApplicationLogger ApplicationLogger =
         new Log4NetApplicationLogger(typeof(FriendService));

        public FriendService()
            : this(new FriendRepository())
        {
        }

        internal FriendService(IFriendRepository friendRepository)
        {
            _friendRepository = friendRepository;
            _playerSessionManager = new PlayerSessionManager();
        }
        public List<Friend> GetFriends(string sessionId)
        {
            int profileId;

            try
            {
                profileId = _playerSessionManager.GetProfileId(sessionId);  
            }
            catch (FaultException<PlayerProfileFault>)
            {
                FaultException<FriendFault> friendFault = CreateFriendFault(ErrorCodes.SessionExpired);

                throw friendFault;
            }

            List<PersistenceAccount> friendAccounts = FetchFriends(profileId);
            List<Friend> friends = MapFriends(friendAccounts);

            return friends;
        }

        public List<PendingFriendRequest> GetFriendRequests(string sessionId)
        {
            int profileId;

            try
            {
                profileId = _playerSessionManager.GetProfileId(sessionId);
            }
            catch (FaultException<PlayerProfileFault>)
            {
                FaultException<FriendFault> friendFault = CreateFriendFault(ErrorCodes.SessionExpired);

                throw friendFault;
            }

            List<FriendRequest> friendRequests = FetchFriendRequests(profileId);
            List<PendingFriendRequest> pendingFriendRequests = MapFriendRequests(friendRequests);

            return pendingFriendRequests;
        }

        public void AcceptFriendRequest(string sessionId, int friendRequestId)
        {
            int profileId = GetFriendProfileId(sessionId);

            ProcessFriendRequest(profileId, friendRequestId, true);
        }

        public void RejectFriendRequest(string sessionId, int friendRequestId)
        {
            int profileId = GetFriendProfileId(sessionId);

            ProcessFriendRequest(profileId, friendRequestId, false);
        }

        public void SendFriendRequest(string sessionId, string identifier, bool byEmail)
        {
            int profileId = GetFriendProfileId(sessionId);

            try
            {
                _friendRepository.SendFriendRequestAsync(profileId, identifier, byEmail)
                    .GetAwaiter().GetResult();
            }
            catch (FriendRequestRejectedException rejection)
            {
                ApplicationLogger.LogWarning("Friend request rejected. Code: {0}", rejection.ErrorCode);
                throw CreateFriendFault(rejection.ErrorCode);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Friend request sending was rejected because a required account was not found. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateFriendFault(ErrorCodes.InvalidRequest);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Friend request sending was rejected because the account identifier is invalid or the request" +
                    " is not allowed. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateFriendFault(ErrorCodes.InvalidRequest);
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(updateException, "The friend request could not be saved.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException, "Friend request creation failed because " +
                    "entity validation failed.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException, "An Entity Framework failure " +
                    "prevented friend request creation.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException, "A SQL failure prevented friend request creation.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public void RemoveFriend(string sessionId, int friendAccountId)
        {
            int profileId = GetFriendProfileId(sessionId);

            try
            {
                _friendRepository.RemoveFriendAsync(profileId, friendAccountId)
                    .GetAwaiter().GetResult();
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Friend removal was rejected because the account identifier is invalid. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateFriendFault(ErrorCodes.InvalidRequest);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Friend removal was rejected because the requesting account or friendship was not found. Code: {0}",
                    ErrorCodes.FriendshipNotFound);

                throw CreateFriendFault(ErrorCodes.FriendshipNotFound);
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(updateException, "The friendship removal could not be saved.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException, "Friend removal failed because " +
                    "entity validation failed.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented friendship removal.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException, "A SQL failure prevented friendship removal.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private int GetFriendProfileId(string sessionId)
        {
            try
            {
                int profileId = _playerSessionManager.GetProfileId(sessionId);

                return profileId;
            }
            catch (FaultException<PlayerProfileFault>)
            {
                throw CreateFriendFault(ErrorCodes.SessionExpired);
            }
        }

        private void ProcessFriendRequest(int profileId, int friendRequestId, bool accept)
        {
            try
            {
                if (accept)
                {
                    _friendRepository.AcceptFriendRequestAsync(profileId, friendRequestId)
                        .GetAwaiter().GetResult();
                }
                else
                {
                    _friendRepository.RejectFriendRequestAsync(profileId, friendRequestId)
                        .GetAwaiter().GetResult();
                }
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Friend request processing was rejected because the incoming request was not found. Code: {0}",
                    ErrorCodes.RequestNotFound);

                throw CreateFriendFault(ErrorCodes.RequestNotFound);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Friend request processing was rejected because the request identifier is invalid " +
                    "or the friendship already exists. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateFriendFault(ErrorCodes.InvalidRequest);
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(updateException, "The friend request change could not be saved.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException, "Friend request processing failed " +
                    "because entity validation failed.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException, "An Entity Framework failure " +
                    "prevented friend request processing.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException, "A SQL failure prevented friend request processing.");

                throw CreateFriendFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private List<PersistenceAccount> FetchFriends(int profileId)
        {
            try
            {
                List<PersistenceAccount> friendAccounts = _friendRepository.GetFriendsAsync(profileId).GetAwaiter()
                    .GetResult();

                return friendAccounts;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(
                    entityException,
                    "An Entity Framework failure prevented friends from loading.");

                FaultException<FriendFault> friendFault =
                    CreateFriendFault(ErrorCodes.ServiceUnavailable);

                throw friendFault;
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException,
                    "A SQL Server failure prevented friends from loading.");

                FaultException<FriendFault> friendFault =
                    CreateFriendFault(ErrorCodes.ServiceUnavailable);

                throw friendFault;
            }
        }

        private List<Friend> MapFriends(List<PersistenceAccount> friendAccounts)
        {
            List<Friend> friends = new List<Friend>();

            foreach (PersistenceAccount friendAccount in friendAccounts)
            {
                if (friendAccount.Profile != null)
                {
                    Friend friend = new Friend
                    {
                        AccountId = friendAccount.IdAccountPK,
                        Username = friendAccount.Profile.Username,
                        Status = GetFriendStatus(friendAccount.Profile.IdProfilePK)
                    };

                    friends.Add(friend);
                }
            }

            return friends;
        }

        private FriendStatus GetFriendStatus(int playerId)
        {
            FriendStatus status = FriendStatus.Offline;

            if (_playerSessionManager.IsPlayerOnline(playerId))
            {
                status = FriendStatus.Available;

                if (LobbyManager.IsPlayerInRoom(playerId))
                {
                    status = FriendStatus.Busy;
                }
            }

            return status;
        }

        private FaultException<FriendFault> CreateFriendFault(string errorCode)
        {
            var friendFaultDetail = new FriendFault
            {
                ErrorCode = errorCode
            };

            var friendFault = new FaultException<FriendFault>(friendFaultDetail);

            return friendFault;
        }

        private List<FriendRequest> FetchFriendRequests(int profileId)
        {
            try
            {
                List<FriendRequest> friendRequests = _friendRepository.GetIncomingRequestsAsync(profileId)
                    .GetAwaiter().GetResult();

                return friendRequests;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException, "An Entity Framework failure prevented friend requests from loading.");

                FaultException<FriendFault> friendFault = CreateFriendFault(ErrorCodes.ServiceUnavailable);

                throw friendFault;
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException, "A SQL Server failure prevented friend requests from loading.");

                FaultException<FriendFault> friendFault = CreateFriendFault(ErrorCodes.ServiceUnavailable);

                throw friendFault;
            }
        }

        private List<PendingFriendRequest> MapFriendRequests(List<FriendRequest> friendRequests)
        {
            List<PendingFriendRequest> pendingFriendRequests = new List<PendingFriendRequest>();

            foreach (FriendRequest friendRequest in friendRequests)
            {
                if (friendRequest.Account != null && friendRequest.Account.Profile != null)
                {
                    PendingFriendRequest pendingFriendRequest = new PendingFriendRequest
                    {
                        FriendRequestId = friendRequest.IdFriendRequestPK,
                        SenderUsername = friendRequest.Account.Profile.Username
                    };

                    pendingFriendRequests.Add(pendingFriendRequest);
                }
            }

            return pendingFriendRequests;
        }
    }
}
