using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Services.Data.Friends;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;

using PlayerSession = Backgammon.Server.Services.Data.Accounts.PlayerSession;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class FriendServiceFlowTests
    {
        private const int ProfileId = 920060;
        private const int FriendAccountId = 72;
        private const int RequestId = 75;
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly FriendRepositoryStub _repository = new FriendRepositoryStub();
        private readonly List<string> _sessionIds = new List<string>();
        private FriendService _service;
        private string _sessionId;

        public enum RepositoryFailure
        {
            MissingRecord,
            InvalidArgument,
            UpdateFailed,
            ValidationFailed,
            DatabaseUnavailable
        }

        [TestInitialize]
        public void OpenSession()
        {
            _sessionId = CreateSession(ProfileId, "Rosa").SessionId;
            _service = new FriendService(_repository);
        }

        [TestCleanup]
        public void CloseSessions()
        {
            foreach (string sessionId in _sessionIds)
            {
                _sessions.RemoveSession(sessionId);
            }
        }

        [TestMethod]
        [DataRow("alex@example.com", true)]
        [DataRow("ABCD12", false)]
        public void SendFriendRequest_ForwardsRecipientAndLookupMode(string recipient, bool byEmail)
        {
            (int ProfileId, string Recipient, bool ByEmail) submitted = default;
            void Send(int profileId, string identifier, bool email)
            {
                submitted = (profileId, identifier, email);
            }
            _repository.SendRequest = Send;

            _service.SendFriendRequest(_sessionId, recipient, byEmail);

            Assert.AreEqual((ProfileId, recipient, byEmail), submitted);
        }

        [TestMethod]
        [DataRow(ErrorCodes.FriendRecipientNotFound)]
        [DataRow(ErrorCodes.CannotAddSelf)]
        [DataRow(ErrorCodes.AlreadyFriends)]
        [DataRow(ErrorCodes.FriendRequestAlreadyPending)]
        public void SendFriendRequest_WhenRepositoryRejectsRequest_PreservesSpecificReason(string expected)
        {
            var error = new FriendRequestRejectedException(expected);
            _repository.SendRequest = (profile, identifier, email) => throw error;

            string code = ReadFault(() => _service.SendFriendRequest(_sessionId, "ABCD12", false));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        [DataRow(RepositoryFailure.MissingRecord, ErrorCodes.InvalidRequest)]
        [DataRow(RepositoryFailure.InvalidArgument, ErrorCodes.InvalidRequest)]
        [DataRow(RepositoryFailure.UpdateFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(RepositoryFailure.ValidationFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(RepositoryFailure.DatabaseUnavailable, ErrorCodes.ServiceUnavailable)]
        public void SendFriendRequest_WhenRepositoryFails_ReturnsCorrespondingFault(RepositoryFailure failure, string expected)
        {
            Exception error = Failure(failure);
            _repository.SendRequest = (profile, identifier, email) => throw error;

            string code = ReadFault(() => _service.SendFriendRequest(_sessionId, "ABCD12", false));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void RespondToRequest_ForwardsActionAndRequestId(bool accepted)
        {
            (int Profile, int Request, bool Accepted) captured = default;
            void Respond(int profile, int request, bool accept)
            {
                captured = (profile, request, accept);
            }
            _repository.RespondToRequest = Respond;

            RespondToRequest(accepted);

            Assert.AreEqual((ProfileId, RequestId, accepted), captured);
        }

        [TestMethod]
        [DataRow(true, RepositoryFailure.MissingRecord, ErrorCodes.RequestNotFound)]
        [DataRow(false, RepositoryFailure.MissingRecord, ErrorCodes.RequestNotFound)]
        [DataRow(true, RepositoryFailure.UpdateFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(false, RepositoryFailure.UpdateFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(true, RepositoryFailure.InvalidArgument, ErrorCodes.InvalidRequest)]
        [DataRow(false, RepositoryFailure.InvalidArgument, ErrorCodes.InvalidRequest)]
        [DataRow(true, RepositoryFailure.ValidationFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(false, RepositoryFailure.ValidationFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(true, RepositoryFailure.DatabaseUnavailable, ErrorCodes.ServiceUnavailable)]
        [DataRow(false, RepositoryFailure.DatabaseUnavailable, ErrorCodes.ServiceUnavailable)]
        public void RespondToRequest_WhenOperationFails_ReturnsMatchingFault(
            bool accepted, RepositoryFailure failure, string expected)
        {
            Exception error = Failure(failure);
            _repository.RespondToRequest = (profile, request, accept) => throw error;

            string code = ReadFault(() => RespondToRequest(accepted));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        public void RemoveFriend_ForwardsActiveProfileAndFriendAccount()
        {
            (int Profile, int Friend) captured = default;
            _repository.RemoveFriend = (profile, friend) => captured = (profile, friend);

            _service.RemoveFriend(_sessionId, FriendAccountId);

            Assert.AreEqual((ProfileId, FriendAccountId), captured);
        }

        [TestMethod]
        [DataRow(RepositoryFailure.MissingRecord, ErrorCodes.FriendshipNotFound)]
        [DataRow(RepositoryFailure.InvalidArgument, ErrorCodes.InvalidRequest)]
        [DataRow(RepositoryFailure.UpdateFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(RepositoryFailure.ValidationFailed, ErrorCodes.ServiceUnavailable)]
        [DataRow(RepositoryFailure.DatabaseUnavailable, ErrorCodes.ServiceUnavailable)]
        public void RemoveFriend_WhenRemovalIsRejected_ReturnsCorrespondingFault(RepositoryFailure failure, string expected)
        {
            Exception error = Failure(failure);
            _repository.RemoveFriend = (profile, friend) => throw error;

            string code = ReadFault(() => _service.RemoveFriend(_sessionId, FriendAccountId));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        public void GetFriends_MapsOfflineAvailableAndBusyPlayersAndSkipsMissingProfiles()
        {
            PlayerSession available = CreateSession(ProfileId + 1, "Alex");
            PlayerSession busy = CreateSession(ProfileId + 2, "Luis");
            Lobby room = LobbyManager.CreateRoom(new LobbyPlayer { Session = busy }, new LobbyCloseRecorder());
            _repository.ReadFriends = id => new List<Account>
            {
                StoredFriend(70, ProfileId + 3, "Sofia"),
                StoredFriend(71, available.PlayerId, available.Username),
                new Account { IdAccountPK = 72 },
                StoredFriend(73, busy.PlayerId, busy.Username)
            };

            try
            {
                var actual = _service.GetFriends(_sessionId)
                    .Select(friend => (friend.AccountId, friend.Username, friend.Status)).ToArray();

                Assert.AreSequenceEqual(new[]
                    {
                        (70, "Sofia", FriendStatus.Offline), (71, "Alex", FriendStatus.Available),
                        (73, "Luis", FriendStatus.Busy)
                    }, actual);
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(busy, room.RoomId);
            }
        }

        [TestMethod]
        public void GetFriendRequests_ReturnsSendersWithProfiles()
        {
            _repository.ReadIncoming = id => new List<FriendRequest>
            {
                new FriendRequest { IdFriendRequestPK = 70 },
                new FriendRequest { IdFriendRequestPK = 71, Account = new Account() },
                new FriendRequest { IdFriendRequestPK = RequestId, Account = StoredFriend(72, ProfileId + 1, "Alex") }
            };

            PendingFriendRequest result = _service.GetFriendRequests(_sessionId).Single();

            Assert.AreEqual((RequestId, "Alex"), (result.FriendRequestId, result.SenderUsername));
        }

        [TestMethod]
        public void GetFriendRequests_WhenStorageFails_ReturnsServiceUnavailable()
        {
            _repository.ReadIncoming = id => throw new EntityException("Connections could not be loaded.");

            string code = ReadFault(() => _service.GetFriendRequests(_sessionId));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetFriends_WhenStorageFails_ReturnsServiceUnavailable()
        {
            _repository.ReadFriends = id => throw new EntityException("Friend list could not be loaded.");

            string code = ReadFault(() => _service.GetFriends(_sessionId));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        private void RespondToRequest(bool accept)
        {
            if (accept)
            {
                _service.AcceptFriendRequest(_sessionId, RequestId);
            }
            else
            {
                _service.RejectFriendRequest(_sessionId, RequestId);
            }
        }

        private PlayerSession CreateSession(int profileId, string username)
        {
            PlayerSession session = _sessions.CreateSession(profileId, username);
            _sessionIds.Add(session.SessionId);
            return session;
        }

        private static string ReadFault(Action operation)
        {
            return ServiceFaultCode.Read<FriendFault>(operation, fault => fault.ErrorCode);
        }

        private static Exception Failure(RepositoryFailure failure)
        {
            switch (failure)
            {
                case RepositoryFailure.MissingRecord:
                    return new KeyNotFoundException();
                case RepositoryFailure.InvalidArgument:
                    return new ArgumentException();
                case RepositoryFailure.UpdateFailed:
                    return new DbUpdateException();
                case RepositoryFailure.ValidationFailed:
                    return new DbEntityValidationException();
                case RepositoryFailure.DatabaseUnavailable:
                    return new EntityException();
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private static Account StoredFriend(int accountId, int profileId, string name)
        {
            return new Account { IdAccountPK = accountId, Profile = new Profile { IdProfilePK = profileId, Username = name } };
        }
    }
}
