using System;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class ChatServiceTests : LobbyTestBase
    {
        private const int OverLimitMessageLength = 201;

        // CP-018.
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

        // CP-019.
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

        // CP-020.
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
