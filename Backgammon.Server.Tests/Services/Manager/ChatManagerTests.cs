using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class ChatManagerTests : LobbyTestBase
    {
        private const int MessageLengthLimit = 200;

        private LobbySession Room => LobbyManager.FindSavedLobbySession(TestRoom.RoomId);

        [TestMethod]
        public void JoinChat_NewLobby_ReturnsEmptyHistory()
        {
            LobbySession room = Room;
            var callback = new ChatRecorder();

            List<ChatMessage> history = ChatManager.JoinChat(room, TestRoom.Host.Session, callback);

            Assert.HasCount(0, history);
        }

        [TestMethod]
        public void JoinChat_ExistingMessages_ReturnsHistoryInSendOrder()
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;
            ChatMessage first = ChatManager.SendMessage(room, host, "Ready to play?");
            ChatMessage second = ChatManager.SendMessage(room, host, "I am ready.");
            var callback = new ChatRecorder();

            List<ChatMessage> history = ChatManager.JoinChat(room, TestRoom.Guest.Session, callback);

            CollectionAssert.AreEqual(new[] { first, second }, history);
        }

        [TestMethod]
        public void SendMessage_TrimmedTextAtLengthLimit_ReturnsAcceptedText()
        {
            LobbySession room = Room;
            string expected = new string('a', MessageLengthLimit);
            string paddedMessage = " " + expected + " ";

            ChatMessage sent = ChatManager.SendMessage(room, TestRoom.Host.Session, paddedMessage);

            Assert.AreEqual(expected, sent.Message);
        }

        [TestMethod]
        public void SendMessage_WhitespaceOnly_ThrowsArgumentException()
        {
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;

            Assert.Throws<ArgumentException>(() => ChatManager.SendMessage(room, host, "  \t  "));
        }

        [TestMethod]
        public void SendMessage_BothPlayersSubscribed_DeliversOnceToEach()
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            var hostCallback = new ChatRecorder();
            var guestCallback = new ChatRecorder();
            ChatManager.JoinChat(room, TestRoom.Host.Session, hostCallback);
            ChatManager.JoinChat(room, TestRoom.Guest.Session, guestCallback);

            ChatMessage sent = ChatManager.SendMessage(room, TestRoom.Guest.Session, "Hello!");

            Assert.AreEqual((sent, sent), (hostCallback.Received.Single(), guestCallback.Received.Single()));
        }

        [TestMethod]
        public void SendMessage_GuestCallbackFails_RemovesFailedSubscription()
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;
            var callback = new ChatRecorder(failDelivery: true);
            ChatManager.JoinChat(room, TestRoom.Guest.Session, callback);
            ChatManager.SendMessage(room, host, "First message.");

            ChatManager.SendMessage(room, host, "Second message.");

            Assert.AreEqual(1, callback.DeliveryAttempts);
        }

        [TestMethod]
        public void LeaveChat_GuestUnsubscribes_StopsReceivingMessages()
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            var callback = new ChatRecorder();
            ChatManager.JoinChat(room, TestRoom.Guest.Session, callback);

            ChatManager.LeaveChat(room, TestRoom.Guest.Session);

            ChatManager.SendMessage(room, TestRoom.Host.Session, "Are you there?");
            Assert.HasCount(0, callback.Received);
        }

        [TestMethod]
        public void JoinChat_MutatingReturnedHistory_DoesNotRemoveStoredMessages()
        {
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;
            ChatMessage sent = ChatManager.SendMessage(room, host, "Keep this message.");
            List<ChatMessage> history = ChatManager.JoinChat(room, host, new ChatRecorder());
            history.Clear();

            List<ChatMessage> current = ChatManager.JoinChat(room, host, new ChatRecorder());

            CollectionAssert.AreEqual(new[] { sent }, current);
        }

        [TestMethod]
        public void JoinChat_SamePlayerReconnects_ReplacesPreviousCallback()
        {
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;
            var first = new ChatRecorder();
            var second = new ChatRecorder();
            ChatManager.JoinChat(room, host, first);
            ChatManager.JoinChat(room, host, second);

            ChatManager.SendMessage(room, host, "Only the new subscription receives this.");

            Assert.AreEqual((0, 1), (first.DeliveryAttempts, second.DeliveryAttempts));
        }

        [TestMethod]
        public void JoinChat_PlayerOutsideRoom_RefusesToSubscribeCallback()
        {
            LobbySession room = Room;
            var callback = new ChatRecorder();

            Assert.Throws<UnauthorizedAccessException>(() => ChatManager.JoinChat(room, TestRoom.Guest.Session, callback));
        }

        private sealed class ChatRecorder : IChatCallback
        {
            private readonly bool _failDelivery;

            public ChatRecorder(bool failDelivery = false)
            {
                _failDelivery = failDelivery;
            }

            public int DeliveryAttempts { get; private set; }

            public List<ChatMessage> Received { get; } = new List<ChatMessage>();

            public void OnMessageReceived(ChatMessage message)
            {
                DeliveryAttempts++;

                if (_failDelivery)
                {
                    throw new CommunicationException("Simulated chat delivery failure.");
                }

                Received.Add(message);
            }

            public void OnLobbyChatClosed()
            {
            }
        }
    }
}
