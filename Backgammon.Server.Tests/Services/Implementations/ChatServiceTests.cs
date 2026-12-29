using System;
using System.Collections.Generic;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class ChatServiceTests : LobbyTestBase
    {
        private const int OverLimitMessageLength = 201;

        [TestMethod]
        public void SendMessage_OverLengthLimit_ReturnsInvalidRequest()
        {
            var service = new ChatService();
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;
            string message = new string('a', OverLimitMessageLength);

            string errorCode = GetFaultCode(
                () => service.SendMessage(sessionId, roomId, message));

            Assert.AreEqual(ErrorCodes.InvalidRequest, errorCode);
        }

        [TestMethod]
        public void SendMessage_PlayerOutsideLobby_ReturnsAccessDenied()
        {
            var service = new ChatService();
            string sessionId = TestRoom.Guest.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string errorCode = GetFaultCode(
                () => service.SendMessage(sessionId, roomId, "Hello!"));

            Assert.AreEqual(ErrorCodes.AccessDenied, errorCode);
        }

        [TestMethod]
        public void SendMessage_UnknownSession_ReturnsSessionExpired()
        {
            var service = new ChatService();
            string unknownSessionId = Guid.NewGuid().ToString();
            string roomId = TestRoom.RoomId;

            string errorCode = GetFaultCode(
                () => service.SendMessage(unknownSessionId, roomId, "Hello!"));

            Assert.AreEqual(ErrorCodes.SessionExpired, errorCode);
        }

        [TestMethod]
        public void JoinLobbyChat_WithExistingMessages_ReturnsHistoryAndSubscribesPlayer()
        {
            TestRoom.JoinGuest();
            var callback = new ChatRecorder();
            var service = new ChatService(() => callback);
            string roomId = TestRoom.RoomId;
            string hostId = TestRoom.Host.Session.SessionId;
            service.SendMessage(hostId, roomId, "Earlier.");

            List<ChatMessage> history = service.JoinLobbyChat(TestRoom.Guest.Session.SessionId, roomId);
            service.SendMessage(hostId, roomId, "Later.");

            Assert.AreEqual(("Earlier.", "Later."), (history[0].Message, callback.LastMessage.Message));
        }

        [TestMethod]
        [DataRow("missing-room", ErrorCodes.LobbyUnavailable)]
        [DataRow("closed-room", ErrorCodes.LobbyUnavailable)]
        [DataRow("outsider", ErrorCodes.AccessDenied)]
        [DataRow("expired-session", ErrorCodes.SessionExpired)]
        [DataRow("null-room", ErrorCodes.InvalidRequest)]
        public void JoinLobbyChat_InvalidConnection_ReturnsSpecificFault(string failure, string expected)
        {
            var callback = new ChatRecorder();
            var service = new ChatService(() => callback);
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;
            PrepareInvalidJoin(failure, ref sessionId, ref roomId);

            string code = GetFaultCode(() => service.JoinLobbyChat(sessionId, roomId));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        public void LeaveLobbyChat_RemovesSubscribedGuestWithoutRemovingLobby()
        {
            TestRoom.JoinGuest();
            var callback = new ChatRecorder();
            var service = new ChatService(() => callback);
            service.JoinLobbyChat(TestRoom.Guest.Session.SessionId, TestRoom.RoomId);

            service.LeaveLobbyChat(TestRoom.Guest.Session.SessionId, TestRoom.RoomId);
            service.SendMessage(TestRoom.Host.Session.SessionId, TestRoom.RoomId, "Are you still there?");

            Assert.IsNull(callback.LastMessage);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void LeaveLobbyChat_RoomAlreadyClosed_StillAllowsHostToUseChatInNewRoom()
        {
            var callback = new ChatRecorder();
            var service = new ChatService(() => callback);
            var host = TestRoom.Host;
            LobbyManager.LeaveRoomAsHost(host.Session, TestRoom.RoomId);
            service.LeaveLobbyChat(host.Session.SessionId, TestRoom.RoomId);
            Lobby room = LobbyManager.CreateRoom(host, TestRoom.HostNotifications);

            try
            {
                service.JoinLobbyChat(host.Session.SessionId, room.RoomId);
                service.SendMessage(host.Session.SessionId, room.RoomId, "Chat is available.");

                Assert.AreEqual("Chat is available.", callback.LastMessage?.Message);
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(host.Session, room.RoomId);
            }
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void LeaveLobbyChat_NullRoomIdentifier_ReturnsInvalidRequest()
        {
            var service = new ChatService();

            string code = GetFaultCode(() => service.LeaveLobbyChat(TestRoom.Host.Session.SessionId, null));

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        [TestMethod]
        public void SendMessage_AfterLobbyCloses_ReturnsLobbyUnavailable()
        {
            var service = new ChatService();
            LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, TestRoom.RoomId);

            string code = GetFaultCode(
                () => service.SendMessage(TestRoom.Host.Session.SessionId, TestRoom.RoomId, "Hello."));

            Assert.AreEqual(ErrorCodes.LobbyUnavailable, code);
        }

        private void PrepareInvalidJoin(string failure, ref string sessionId, ref string roomId)
        {
            switch (failure)
            {
                case "missing-room":
                    roomId = string.Empty;
                    break;
                case "closed-room":
                    LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, roomId);
                    break;
                case "outsider":
                    sessionId = TestRoom.Guest.Session.SessionId;
                    break;
                case "expired-session":
                    sessionId = Guid.NewGuid().ToString();
                    break;
                case "null-room":
                    roomId = null;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class ChatRecorder : IChatCallback
        {
            public ChatMessage LastMessage { get; private set; }

            public void OnMessageReceived(ChatMessage message)
            {
                LastMessage = message;
            }

            public void OnLobbyChatClosed()
            {
            }
        }

        private static string GetFaultCode(Action operation)
        {
            try
            {
                operation();
            }
            catch (FaultException<ChatFault> fault) when (fault.GetType() == typeof(FaultException<ChatFault>))
            {
                return fault.Detail?.ErrorCode;
            }

            return null;
        }
    }
}
