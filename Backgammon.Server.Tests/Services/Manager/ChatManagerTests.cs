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

        public enum DeliveryFailure
        {
            Connection,
            Timeout,
            Disposed
        }

        [TestMethod]
        public void JoinChat_NewLobby_ReturnsEmptyHistory()
        {
            LobbySession room = Room;
            var callback = new ChatRecorder();

            List<ChatMessage> history = ChatManager.JoinChat(room, TestRoom.Host.Session, callback);

            Assert.IsEmpty(history);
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

            Assert.AreSequenceEqual(new[] { first, second }, history);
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
        [TestCategory("Exception")]
        [DataRow(false, DeliveryFailure.Connection)]
        [DataRow(false, DeliveryFailure.Timeout)]
        [DataRow(false, DeliveryFailure.Disposed)]
        [DataRow(true, DeliveryFailure.Connection)]
        [DataRow(true, DeliveryFailure.Timeout)]
        [DataRow(true, DeliveryFailure.Disposed)]
        public void SendMessage_CallbackFails_OnlyRemovesFailedSubscription(bool hostFails, DeliveryFailure failure)
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            PlayerSession host = TestRoom.Host.Session;
            PlayerSession guest = TestRoom.Guest.Session;
            var disconnected = new ChatRecorder(CreateDeliveryError(failure));
            var connected = new ChatRecorder();
            ChatManager.JoinChat(room, host, hostFails ? disconnected : connected);
            ChatManager.JoinChat(room, guest, hostFails ? connected : disconnected);
            ChatManager.SendMessage(room, host, "First message.");

            ChatManager.SendMessage(room, host, "Second message.");

            Assert.AreEqual((1, 2), (disconnected.DeliveryAttempts, connected.Received.Count));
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
            Assert.IsEmpty(callback.Received);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void LeaveChat_HostUnsubscribes_GuestStillReceivesMessages()
        {
            TestRoom.JoinGuest();
            LobbySession room = Room;
            var host = new ChatRecorder();
            var guest = new ChatRecorder();
            ChatManager.JoinChat(room, TestRoom.Host.Session, host);
            ChatManager.JoinChat(room, TestRoom.Guest.Session, guest);

            ChatManager.LeaveChat(room, TestRoom.Host.Session);
            ChatManager.SendMessage(room, TestRoom.Guest.Session, "Still connected.");

            Assert.AreEqual((0, 1), (host.DeliveryAttempts, guest.DeliveryAttempts));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void LeaveChat_PlayerOutsideRoom_DoesNotRemoveHostSubscription()
        {
            LobbySession room = Room;
            var host = new ChatRecorder();
            ChatManager.JoinChat(room, TestRoom.Host.Session, host);

            ChatManager.LeaveChat(room, TestRoom.Guest.Session);
            ChatManager.SendMessage(room, TestRoom.Host.Session, "Still here.");

            Assert.AreEqual(1, host.DeliveryAttempts);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow("lobbySession")]
        [DataRow("playerSession")]
        [DataRow("chatCallback")]
        public void JoinChat_RequiredArgumentMissing_ThrowsForThatArgument(string missing)
        {
            LobbySession room = missing == "lobbySession" ? null : Room;
            PlayerSession player = missing == "playerSession" ? null : TestRoom.Host.Session;
            IChatCallback callback = missing == "chatCallback" ? null : new ChatRecorder();
            string parameterName = null;

            try
            {
                ChatManager.JoinChat(room, player, callback);
            }
            catch (ArgumentNullException error)
            {
                parameterName = error.ParamName;
            }

            Assert.AreEqual(missing, parameterName);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(true)]
        [DataRow(false)]
        public void SendMessage_MissingRoomOrSender_Throws(bool missingRoom)
        {
            LobbySession room = missingRoom ? null : Room;
            PlayerSession sender = missingRoom ? TestRoom.Host.Session : null;

            Assert.ThrowsExactly<ArgumentNullException>(() => ChatManager.SendMessage(room, sender, "Hello."));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(true)]
        [DataRow(false)]
        public void LeaveChat_MissingRoomOrPlayer_Throws(bool missingRoom)
        {
            LobbySession room = missingRoom ? null : Room;
            PlayerSession player = missingRoom ? TestRoom.Host.Session : null;

            Assert.ThrowsExactly<ArgumentNullException>(() => ChatManager.LeaveChat(room, player));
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

            Assert.AreSequenceEqual(new[] { sent }, current);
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

        private static Exception CreateDeliveryError(DeliveryFailure failure)
        {
            switch (failure)
            {
                case DeliveryFailure.Connection:
                    return new CommunicationException("Chat connection lost.");
                case DeliveryFailure.Timeout:
                    return new TimeoutException("Chat delivery timed out.");
                case DeliveryFailure.Disposed:
                    return new ObjectDisposedException("Chat callback");
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class ChatRecorder : IChatCallback
        {
            private readonly Exception _deliveryError;

            public ChatRecorder(Exception deliveryError = null)
            {
                _deliveryError = deliveryError;
            }

            public int DeliveryAttempts { get; private set; }

            public List<ChatMessage> Received { get; } = new List<ChatMessage>();

            public void OnMessageReceived(ChatMessage message)
            {
                DeliveryAttempts++;

                if (_deliveryError != null)
                {
                    throw _deliveryError;
                }

                Received.Add(message);
            }

            public void OnLobbyChatClosed()
            {
            }
        }
    }
}
