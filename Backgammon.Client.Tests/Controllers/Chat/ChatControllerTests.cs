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

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Chat
{
    [TestClass]
    [DoNotParallelize]
    public sealed class ChatControllerTests
    {
        private const string SessionId = "chat-session";
        private const string RoomId = "ABC123";

        public enum SendFailure
        {
            Rejected,
            ConnectionLost,
            Timeout
        }

        [TestCleanup]
        public void ClearLobbyAndSession()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void TryJoinChat_NoPlayerSession_ReturnsFalseWithEmptyHistory()
        {
            var controller = new ChatController();
            PlayerSessionContext.ClearSession();
            LobbyContext.SaveLobby(new PreinitiationLobby { RoomId = "ABC123" });

            bool joined = controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((false, 0), (joined, history.Length));
        }

        [TestMethod]
        public void TryJoinChat_BlankRoomCode_ReturnsFalseWithEmptyHistory()
        {
            var controller = new ChatController();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "session-1" });
            LobbyContext.SaveLobby(new PreinitiationLobby { RoomId = " " });

            bool joined = controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((false, 0), (joined, history.Length));
        }

        [TestMethod]
        public async Task SendMessageAsync_ChatNotJoined_ReturnsNotSent()
        {
            var controller = new ChatController();

            ChatSendResult result = await controller.SendMessageAsync("Ready to play?");

            Assert.AreEqual(ChatSendResult.NotSent, result);
        }

        [TestMethod]
        public async Task JoinedChat_ReturnsHistoryAndUsesSameSessionAndRoomWhenSending()
        {
            var client = new ChatClientStub();
            ChatController controller = CreateJoinedController(client, out ChatMessage[] history);

            ChatSendResult status = await controller.SendMessageAsync("Ready?");

            Assert.AreEqual((client.History, (SessionId, RoomId, "Ready?"), ChatSendResult.Sent),
                (history, client.Sent, status));
        }

        [TestMethod]
        public async Task SendMessageAsync_JoinedButMessageIsWhitespace_DoesNotCallService()
        {
            var client = new ChatClientStub();
            ChatController controller = CreateJoinedController(client, out _);

            ChatSendResult status = await controller.SendMessageAsync(" \t");

            Assert.AreEqual((ChatSendResult.NotSent, (string)null), (status, client.Sent.Message));
        }

        [TestMethod]
        [DataRow(SendFailure.Rejected, false)]
        [DataRow(SendFailure.ConnectionLost, true)]
        [DataRow(SendFailure.Timeout, true)]
        public async Task SendMessageAsync_WhenServiceFails_AbortsChannelAndReportsOutcome(SendFailure failure, bool connection)
        {
            var client = new ChatClientStub { SendError = CreateSendError(failure) };
            ChatController controller = CreateJoinedController(client, out _);

            ChatSendResult status = await controller.SendMessageAsync("Ready?");

            ChatSendResult expected = connection ? ChatSendResult.ConnectionError : ChatSendResult.NotSent;
            Assert.AreEqual((expected, 1), (status, client.AbortCount));
        }

        [TestMethod]
        public async Task LeaveChat_JoinedChannel_NotifiesServiceAndPreventsFurtherSends()
        {
            var client = new ChatClientStub();
            ChatController controller = CreateJoinedController(client, out _);

            controller.LeaveChat();
            ChatSendResult status = await controller.SendMessageAsync("Ready?");

            Assert.AreEqual(((SessionId, RoomId), false, ChatSendResult.NotSent),
                (client.Left, client.IsOpen, status));
        }

        [TestMethod]
        public void Callbacks_ForwardReceivedMessageAndRoomClosureToSubscribers()
        {
            var callback = new ChatCallback();
            var controller = new ChatController(callback, context => throw new InvalidOperationException());
            var message = new ChatMessage { SenderUsername = "Rosa", Message = "Hello!" };
            ChatMessage received = null;
            int closures = 0;
            controller.MessageReceived += value => received = value;
            controller.LobbyChatClosed += () => closures++;

            callback.OnMessageReceived(message);
            callback.OnLobbyChatClosed();

            Assert.AreEqual((message, 1), (received, closures));
        }

        private static ChatController CreateJoinedController(ChatClientStub client, out ChatMessage[] history)
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            LobbyContext.SaveLobby(new PreinitiationLobby { RoomId = RoomId });
            var controller = new ChatController(new ChatCallback(), context => client);
            if (!controller.TryJoinChat(out history))
            {
                throw new InvalidOperationException("The simulated service should accept the join.");
            }
            return controller;
        }

        private static Exception CreateSendError(SendFailure failure)
        {
            switch (failure)
            {
                case SendFailure.Rejected:
                    return new FaultException<ChatFault>(new ChatFault());
                case SendFailure.ConnectionLost:
                    return new CommunicationException();
                default:
                    return new TimeoutException();
            }
        }

        private sealed class ChatClientStub : IChatClient
        {
            public ChatMessage[] History { get; } = new[] { new ChatMessage { Message = "Earlier message" } };
            public (string Session, string Room, string Message) Sent { get; private set; }
            public (string Session, string Room) Left { get; private set; }
            public Exception SendError { get; set; }
            public int AbortCount { get; private set; }
            public bool IsOpen { get; private set; }

            public void Open()
            {
                IsOpen = true;
            }

            public ChatMessage[] JoinLobbyChat(string sessionId, string roomId)
            {
                return History;
            }

            public Task SendMessageAsync(string sessionId, string roomId, string message)
            {
                Sent = (sessionId, roomId, message);
                return SendError == null ? Task.CompletedTask : Task.FromException(SendError);
            }

            public void LeaveLobbyChat(string sessionId, string roomId)
            {
                Left = (sessionId, roomId);
            }

            public void Close()
            {
                IsOpen = false;
            }

            public void Abort()
            {
                AbortCount++;
                IsOpen = false;
            }
        }
    }
}
