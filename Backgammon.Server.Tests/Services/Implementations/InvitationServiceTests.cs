using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class InvitationServiceTests
    {
        private const int FriendAccountId = 41001;
        private static int _lastProfileId = 920000;

        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly InvitationService _service = new InvitationService();
        private PlayerSession _host;
        private PlayerSession _recipient;
        private string _roomId;

        [TestInitialize]
        public void CreateLobbyAndRecipient()
        {
            _host = _sessions.CreateSession(Interlocked.Increment(ref _lastProfileId), "InvitationHost");
            _recipient = _sessions.CreateSession(Interlocked.Increment(ref _lastProfileId), "InvitationRecipient");
            _roomId = CreateRoom(_host);
            InvitationManager.Register(_recipient.SessionId, _recipient.PlayerId, new InvitationCallbackStub());
        }

        [TestCleanup]
        public void CloseLobbyAndRecipient()
        {
            try
            {
                if (_roomId != null)
                {
                    LobbyManager.LeaveRoomAsHost(_host, _roomId);
                }
            }
            finally
            {
                InvitationManager.Unregister(_recipient?.SessionId);
                _sessions.RemoveSession(_recipient?.SessionId);
                _sessions.RemoveSession(_host?.SessionId);
            }
        }

        // CP-131.
        [TestMethod]
        public void Register_GuestSession_ReturnsAccessDenied()
        {
            PlayerSession guest = _sessions.CreateGuestSession();
            string sessionId = guest.SessionId;

            try
            {
                string code = ServiceFaultCode.Read<InvitationFault>(
                    () => _service.Register(sessionId),
                    detail => detail.ErrorCode);

                Assert.AreEqual(ErrorCodes.AccessDenied, code);
            }
            finally
            {
                _sessions.RemoveSession(sessionId);
            }
        }

        // CP-132.
        [TestMethod]
        public void AcceptInvitation_UnknownSession_ReturnsSessionExpired()
        {
            string invitationId = QueueInvitation().InvitationId;
            string sessionId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.AcceptInvitation(sessionId, invitationId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        // CP-133.
        [TestMethod]
        public void SendInvitation_RequestFromPlayerWhoIsNotHost_ReturnsAccessDenied()
        {
            string sessionId = _recipient.SessionId;

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.SendInvitation(sessionId, _roomId, FriendAccountId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        // CP-134.
        [TestMethod]
        public void SendInvitation_LobbyAlreadyFull_ReturnsInvalidRequest()
        {
            LobbyManager.JoinRoom(CreateLobbyPlayer(_recipient), _roomId, new LobbyCloseRecorder());
            string sessionId = _host.SessionId;

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.SendInvitation(sessionId, _roomId, FriendAccountId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        // CP-135.
        [TestMethod]
        public void AcceptInvitation_ActiveInvitationWithFreeSlot_ReturnsInvitedRoom()
        {
            string invitationId = QueueInvitation().InvitationId;

            string roomId = _service.AcceptInvitation(_recipient.SessionId, invitationId);

            Assert.AreEqual(_roomId, roomId);
        }

        // CP-136.
        [TestMethod]
        public void AcceptInvitation_UnknownInvitationId_ReturnsRequestNotFound()
        {
            QueueInvitation();
            string unknownInvitationId = Guid.NewGuid().ToString();
            string sessionId = _recipient.SessionId;

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.AcceptInvitation(sessionId, unknownInvitationId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.RequestNotFound, code);
        }

        // CP-137.
        [TestMethod]
        public void AcceptInvitation_TargetRoomClosed_ReturnsLobbyUnavailable()
        {
            string invitationId = QueueInvitation().InvitationId;
            string sessionId = _recipient.SessionId;
            LobbyManager.LeaveRoomAsHost(_host, _roomId);
            _roomId = null;

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.AcceptInvitation(sessionId, invitationId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.LobbyUnavailable, code);
        }

        // CP-138.
        [TestMethod]
        public void AcceptInvitation_RecipientAlreadyInAnotherRoom_ReturnsInvalidRequest()
        {
            string otherRoomId = CreateRoom(_recipient);

            try
            {
                string invitationId = QueueInvitation().InvitationId;
                string sessionId = _recipient.SessionId;

                string code = ServiceFaultCode.Read<InvitationFault>(
                    () => _service.AcceptInvitation(sessionId, invitationId),
                    detail => detail.ErrorCode);

                Assert.AreEqual(ErrorCodes.InvalidRequest, code);
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(_recipient, otherRoomId);
            }
        }

        // CP-139.
        [TestMethod]
        public void AcceptInvitation_ActiveInvitationPastDeadline_ReturnsRequestExpired()
        {
            InvitationInbox inbox = GetRecipientInbox();
            string sessionId = _recipient.SessionId;
            string code;

            // Prevent the background timer from removing the expired invitation before acceptance.
            lock (inbox.Queue)
            {
                InvitationEntry invitation = QueueInvitation();
                invitation.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);
                string invitationId = invitation.InvitationId;

                code = ServiceFaultCode.Read<InvitationFault>(
                    () => _service.AcceptInvitation(sessionId, invitationId),
                    detail => detail.ErrorCode);
            }

            Assert.AreEqual(ErrorCodes.RequestExpired, code);
        }

        // CP-140.
        [TestMethod]
        public void RejectInvitation_NoActiveInvitation_ReturnsRequestNotFound()
        {
            string sessionId = _recipient.SessionId;
            string invitationId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<InvitationFault>(
                () => _service.RejectInvitation(sessionId, invitationId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.RequestNotFound, code);
        }

        private InvitationEntry QueueInvitation()
        {
            var entry = new InvitationEntry
            {
                RoomId = _roomId,
                HostPlayerId = _host.PlayerId,
                HostUsername = _host.Username,
                RecipientPlayerId = _recipient.PlayerId
            };

            InvitationManager.Enqueue(entry);
            return entry;
        }

        private InvitationInbox GetRecipientInbox()
        {
            const string inboxesFieldName = "InvitationInboxes";
            FieldInfo field = typeof(InvitationManager)
                .GetField(inboxesFieldName, BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new MissingFieldException(typeof(InvitationManager).FullName, inboxesFieldName);
            var inboxes = (ConcurrentDictionary<int, InvitationInbox>)field.GetValue(null);
            return inboxes[_recipient.PlayerId];
        }

        private static string CreateRoom(PlayerSession host)
        {
            return LobbyManager.CreateRoom(CreateLobbyPlayer(host), new LobbyCloseRecorder()).RoomId;
        }

        private static LobbyPlayer CreateLobbyPlayer(PlayerSession session)
        {
            return new LobbyPlayer { Session = session, AvatarBytes = Array.Empty<byte>() };
        }

        private sealed class InvitationCallbackStub : IInvitationCallback
        {
            public void OnInvitationReceived(Invitation invitation)
            {
            }

            public void OnInvitationClosed(string invitationId)
            {
            }
        }
    }
}
