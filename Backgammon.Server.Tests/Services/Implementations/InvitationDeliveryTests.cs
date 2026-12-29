using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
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
    public sealed class InvitationDeliveryTests
    {
        private const int FriendAccount = 73;
        private static int _nextId = 970000;
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly List<PlayerSession> _players = new List<PlayerSession>();
        private readonly List<(PlayerSession Owner, string Room)> _rooms = new List<(PlayerSession, string)>();
        private readonly FriendRepositoryStub _friends = new FriendRepositoryStub();
        private readonly RecipientObserver _recipientObserver = new RecipientObserver();
        private IInvitationCallback _callback;
        private InvitationService _service;
        private PlayerSession _host;
        private PlayerSession _recipient;
        private string _room;
        private (int Host, int Friend) _friendLookup;

        public enum Operation { Register, Send, Accept, Reject }

        public enum RecipientState { Offline, InLobby, NotSubscribed }

        public enum FriendshipFailure { InvalidAccount, MissingRelationship, StorageFailure }

        [TestInitialize]
        public void StartInvitationFlow()
        {
            _host = CreatePlayer("Host");
            _recipient = CreatePlayer("Recipient");
            _room = CreateRoom(_host);
            _friends.ReadFriendProfileId = ResolveFriend;
            _callback = _recipientObserver;
            _service = new InvitationService(_friends, () => _callback);
        }

        [TestCleanup]
        public void CleanUp()
        {
            foreach (var room in _rooms)
            {
                try
                {
                    LobbyManager.LeaveRoomAsHost(room.Owner, room.Room);
                }
                catch (KeyNotFoundException)
                {
                    // The case already closed the room.
                }
            }
            foreach (PlayerSession player in _players)
            {
                InvitationManager.Unregister(player.SessionId);
                _sessions.RemoveSession(player.SessionId);
            }
        }

        [TestMethod]
        [DataRow(Operation.Register, false, ErrorCodes.SessionExpired)]
        [DataRow(Operation.Send, false, ErrorCodes.SessionExpired)]
        [DataRow(Operation.Reject, false, ErrorCodes.SessionExpired)]
        [DataRow(Operation.Send, true, ErrorCodes.AccessDenied)]
        [DataRow(Operation.Accept, true, ErrorCodes.AccessDenied)]
        [DataRow(Operation.Reject, true, ErrorCodes.AccessDenied)]
        public void InvitationOperation_WithoutRegisteredSession_RejectsBeforeLookup(Operation operation, bool guest, string expected)
        {
            PlayerSession denied = CreatePlayer("Unregistered", guest);
            if (!guest)
            {
                _sessions.RemoveSession(denied.SessionId);
            }

            string code = Fault(() => Run(operation, denied.SessionId));

            Assert.AreEqual((expected, (0, 0), 0), (code, _friendLookup, _recipientObserver.Received.Count));
        }

        [TestMethod]
        [DataRow(FriendshipFailure.InvalidAccount, ErrorCodes.InvalidRequest)]
        [DataRow(FriendshipFailure.MissingRelationship, ErrorCodes.FriendshipNotFound)]
        [DataRow(FriendshipFailure.StorageFailure, ErrorCodes.ServiceUnavailable)]
        public void SendInvitation_FriendshipCannotBeResolved_ReturnsSpecificFault(FriendshipFailure failure, string expected)
        {
            Exception error = FriendshipError(failure);
            _friends.ReadFriendProfileId = (host, account) => throw error;
            _service.Register(_recipient.SessionId);

            string code = Fault(() => _service.SendInvitation(_host.SessionId, _room, FriendAccount));

            Assert.AreEqual((expected, 0), (code, _recipientObserver.Received.Count));
        }

        [TestMethod]
        [DataRow(RecipientState.Offline)]
        [DataRow(RecipientState.InLobby)]
        [DataRow(RecipientState.NotSubscribed)]
        public void SendInvitation_UnavailableRecipient_DoesNotDeliverInvitation(RecipientState state)
        {
            if (state == RecipientState.Offline)
            {
                _service.Register(_recipient.SessionId);
                _sessions.RemoveSession(_recipient.SessionId);
            }
            else if (state == RecipientState.InLobby)
            {
                _service.Register(_recipient.SessionId);
                CreateRoom(_recipient);
            }

            string code = Fault(() => _service.SendInvitation(_host.SessionId, _room, FriendAccount));

            Assert.AreEqual((ErrorCodes.InvalidRequest, (_host.PlayerId, FriendAccount), 0),
                (code, _friendLookup, _recipientObserver.Received.Count));
        }

        [TestMethod]
        public void SendInvitation_RegisteredAvailableFriend_DeliversActualRoomAndHostIdentity()
        {
            _service.Register(_recipient.SessionId);

            _service.SendInvitation(_host.SessionId, _room, FriendAccount);

            Invitation notice = _recipientObserver.Received[0];
            string acceptedRoom = _service.AcceptInvitation(_recipient.SessionId, notice.InvitationId);
            Assert.AreEqual(((_host.PlayerId, FriendAccount), _room, _host.Username, true),
                (_friendLookup, acceptedRoom, notice.HostUsername, notice.ExpiresAtUtc > DateTime.UtcNow));
        }

        [TestMethod]
        public void SendInvitation_ClosedRoom_StopsBeforeCheckingFriendship()
        {
            LobbyManager.LeaveRoomAsHost(_host, _room);

            string code = Fault(() => _service.SendInvitation(_host.SessionId, _room, FriendAccount));

            Assert.AreEqual((ErrorCodes.LobbyUnavailable, (0, 0)), (code, _friendLookup));
        }

        [TestMethod]
        public void AcceptInvitation_RoomFillsAfterDelivery_ConsumesInvitationAndReturnsLobbyUnavailable()
        {
            _service.Register(_recipient.SessionId);
            _service.SendInvitation(_host.SessionId, _room, FriendAccount);
            string invitation = _recipientObserver.Received[0].InvitationId;
            PlayerSession other = CreatePlayer("Another visitor");
            LobbyManager.JoinRoom(new LobbyPlayer { Session = other }, _room, new LobbyCloseRecorder());

            string first = Fault(() => _service.AcceptInvitation(_recipient.SessionId, invitation));
            string retry = Fault(() => _service.AcceptInvitation(_recipient.SessionId, invitation));

            Assert.AreEqual((ErrorCodes.LobbyUnavailable, ErrorCodes.RequestNotFound), (first, retry));
        }

        [TestMethod]
        public void RejectInvitation_WithSecondRoomQueued_DeliversNextRoomAndCanAcceptIt()
        {
            _service.Register(_recipient.SessionId);
            _service.SendInvitation(_host.SessionId, _room, FriendAccount);
            PlayerSession nextHost = CreatePlayer("Next host");
            string nextRoom = CreateRoom(nextHost);
            _service.SendInvitation(nextHost.SessionId, nextRoom, FriendAccount);

            _service.RejectInvitation(_recipient.SessionId, _recipientObserver.Received[0].InvitationId);
            string accepted = _service.AcceptInvitation(_recipient.SessionId, _recipientObserver.Received[1].InvitationId);

            Assert.AreEqual((_host.Username, nextHost.Username, nextRoom),
                (_recipientObserver.Received[0].HostUsername, _recipientObserver.Received[1].HostUsername, accepted));
        }

        [TestMethod]
        public void Unregister_WithInvitationWaiting_RemovesSubscriptionWithoutEndingSession()
        {
            _service.Register(_recipient.SessionId);
            _service.SendInvitation(_host.SessionId, _room, FriendAccount);

            _service.Unregister(_recipient.SessionId);
            string code = Fault(() => _service.SendInvitation(_host.SessionId, _room, FriendAccount));

            Assert.AreEqual((ErrorCodes.InvalidRequest, _recipient.PlayerId, 1),
                (code, _sessions.GetProfileId(_recipient.SessionId), _recipientObserver.Received.Count));
        }

        [TestMethod]
        public void Register_ReplacingCallback_DeliversExistingInvitationToNewConnection()
        {
            _service.Register(_recipient.SessionId);
            _service.SendInvitation(_host.SessionId, _room, FriendAccount);
            var replacement = new RecipientObserver();

            _callback = replacement;
            _service.Register(_recipient.SessionId);

            Assert.AreEqual((_recipientObserver.Received[0].InvitationId, _host.Username),
                (replacement.Received[0].InvitationId, replacement.Received[0].HostUsername));
        }

        private void Run(Operation operation, string session)
        {
            switch (operation)
            {
                case Operation.Register: _service.Register(session); break;
                case Operation.Send: _service.SendInvitation(session, _room, FriendAccount); break;
                case Operation.Accept: _service.AcceptInvitation(session, "missing"); break;
                case Operation.Reject: _service.RejectInvitation(session, "missing"); break;
                default: throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

        private PlayerSession CreatePlayer(string name, bool guest = false)
        {
            PlayerSession player = guest ? _sessions.CreateGuestSession()
                : _sessions.CreateSession(Interlocked.Increment(ref _nextId), name);
            _players.Add(player);
            return player;
        }

        private string CreateRoom(PlayerSession host)
        {
            Lobby lobby = LobbyManager.CreateRoom(new LobbyPlayer { Session = host }, new LobbyCloseRecorder());
            _rooms.Add((host, lobby.RoomId));
            return lobby.RoomId;
        }

        private int ResolveFriend(int host, int account)
        {
            _friendLookup = (host, account);
            return _recipient.PlayerId;
        }

        private static string Fault(Action operation)
        {
            return ServiceFaultCode.Read<InvitationFault>(operation, fault => fault.ErrorCode);
        }

        private static Exception FriendshipError(FriendshipFailure failure)
        {
            switch (failure)
            {
                case FriendshipFailure.InvalidAccount: return new ArgumentException();
                case FriendshipFailure.MissingRelationship: return new KeyNotFoundException();
                case FriendshipFailure.StorageFailure: return new EntityException();
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class RecipientObserver : IInvitationCallback
        {
            public List<Invitation> Received { get; } = new List<Invitation>();

            public void OnInvitationReceived(Invitation invitation) => Received.Add(invitation);

            public void OnInvitationClosed(string invitationId) { }
        }
    }
}
