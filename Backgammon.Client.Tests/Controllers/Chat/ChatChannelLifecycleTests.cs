using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.ChatReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Chat;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;

using LobbyData = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Chat
{
    [TestClass]
    [DoNotParallelize]
    public sealed class ChatChannelLifecycleTests
    {
        private const string SessionId = "chat-session";
        private const string Room = "ABC123";
        private readonly Channel _first = new Channel();
        private readonly Channel _second = new Channel();
        private ChatController _controller;
        private int _openedChannels;

        public enum Failure { Rejected, Disconnected, Timeout }

        [TestInitialize]
        public void PrepareRoom()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            LobbyContext.SaveLobby(new LobbyData { RoomId = Room });
            _controller = new ChatController(new ChatCallback(), CreateChannel);
        }

        [TestCleanup]
        public void ClearContext()
        {
            _controller?.LeaveChat();
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(true, Failure.Rejected)]
        [DataRow(true, Failure.Disconnected)]
        [DataRow(true, Failure.Timeout)]
        [DataRow(false, Failure.Rejected)]
        [DataRow(false, Failure.Disconnected)]
        [DataRow(false, Failure.Timeout)]
        public void JoinChat_ChannelOpenOrJoinFails_AbortsAndReturnsNoHistory(bool duringOpen, Failure failure)
        {
            if (duringOpen)
            {
                _first.OpenError = MakeError(failure);
            }
            else
            {
                _first.JoinError = MakeError(failure);
            }

            bool joined = _controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((false, 0, 1, duringOpen ? 0 : 1),
                (joined, history.Length, _first.Aborts, _first.JoinCalls));
        }

        [TestMethod]
        public void JoinChat_AfterFirstAttemptFails_UsesFreshChannel()
        {
            _first.OpenError = new TimeoutException();
            _controller.TryJoinChat(out _);

            bool joined = _controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((true, 2, 1, (SessionId, Room), 1),
                (joined, _openedChannels, _first.Aborts, _second.Joined, history.Length));
        }

        [TestMethod]
        public void JoinChat_AlreadyJoined_DoesNotSendAnotherJoinRequest()
        {
            _controller.TryJoinChat(out _);

            bool joined = _controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((true, 1, 1, 0), (joined, _openedChannels, _first.JoinCalls, history.Length));
        }

        [TestMethod]
        public void JoinChat_AfterLeaving_UsesMostRecentRoomAndSession()
        {
            _controller.TryJoinChat(out _);
            _controller.LeaveChat();
            LobbyContext.SaveLobby(new LobbyData { RoomId = "XYZ123" });
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "new-session" });

            bool joined = _controller.TryJoinChat(out _);

            Assert.AreEqual((true, 1, ("new-session", "XYZ123")), (joined, _first.Closes, _second.Joined));
        }

        [TestMethod]
        [DataRow(Failure.Rejected)]
        [DataRow(Failure.Disconnected)]
        [DataRow(Failure.Timeout)]
        public async Task LeaveChat_WhenServerCannotConfirmDeparture_ClosesLocalChannel(Failure failure)
        {
            _controller.TryJoinChat(out _);
            _first.LeaveError = MakeError(failure);

            _controller.LeaveChat();
            ChatSendResult status = await _controller.SendMessageAsync("Late message");

            Assert.AreEqual((1, 1, ChatSendResult.NotSent), (_first.LeaveCalls, _first.Closes, status));
        }

        [TestMethod]
        [DataRow(Failure.Disconnected)]
        [DataRow(Failure.Timeout)]
        public void LeaveChat_WhenCloseFails_AbortsChannelAndAllowsRejoin(Failure failure)
        {
            _controller.TryJoinChat(out _);
            _first.CloseError = MakeError(failure);

            _controller.LeaveChat();
            bool joined = _controller.TryJoinChat(out _);

            Assert.AreEqual((1, 1, true, 2), (_first.Closes, _first.Aborts, joined, _openedChannels));
        }

        [TestMethod]
        public void LeaveChat_WhenNeverJoined_DoesNotCreateChannel()
        {
            _controller.LeaveChat();

            Assert.AreEqual(0, _openedChannels);
        }

        private IChatClient CreateChannel(InstanceContext context)
        {
            return _openedChannels++ == 0 ? _first : _second;
        }

        private static Exception MakeError(Failure failure)
        {
            switch (failure)
            {
                case Failure.Rejected: return new FaultException<ChatFault>(new ChatFault());
                case Failure.Disconnected: return new CommunicationException();
                case Failure.Timeout: return new TimeoutException();
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class Channel : IChatClient
        {
            public Exception OpenError { get; set; }
            public Exception JoinError { get; set; }
            public Exception LeaveError { get; set; }
            public Exception CloseError { get; set; }
            public bool IsOpen { get; private set; }
            public int JoinCalls { get; private set; }
            public int LeaveCalls { get; private set; }
            public int Closes { get; private set; }
            public int Aborts { get; private set; }
            public (string Session, string Room) Joined { get; private set; }

            public void Open()
            {
                ThrowIfFailed(OpenError);
                IsOpen = true;
            }

            public ChatMessage[] JoinLobbyChat(string session, string room)
            {
                JoinCalls++;
                ThrowIfFailed(JoinError);
                Joined = (session, room);
                return new[] { new ChatMessage { Message = "Ready." } };
            }

            public Task SendMessageAsync(string session, string room, string message)
            {
                throw new InvalidOperationException("A closed chat must not contact the server.");
            }

            public void LeaveLobbyChat(string session, string room)
            {
                LeaveCalls++;
                ThrowIfFailed(LeaveError);
            }

            public void Close()
            {
                Closes++;
                ThrowIfFailed(CloseError);
                IsOpen = false;
            }

            public void Abort()
            {
                Aborts++;
                IsOpen = false;
            }

            private static void ThrowIfFailed(Exception error)
            {
                if (error != null)
                {
                    throw error;
                }
            }
        }
    }
}
