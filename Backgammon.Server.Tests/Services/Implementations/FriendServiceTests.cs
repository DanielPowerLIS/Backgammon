using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Friends;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class FriendServiceTests
    {
        private const int AccountProfileId = 910001;
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly FriendService _service = new FriendService();
        private string _sessionId;

        [TestInitialize]
        public void OpenSession()
        {
            PlayerSession session = _sessions.CreateSession(AccountProfileId, "FriendTestPlayer");
            _sessionId = session.SessionId;
        }

        [TestCleanup]
        public void CloseSession()
        {
            _sessions.RemoveSession(_sessionId);
        }

        // CP-101.
        [TestMethod]
        public void SendFriendRequest_BlankRecipient_ReturnsInvalidInput()
        {
            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, " ", byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-102.
        [TestMethod]
        public void SendFriendRequest_EmailWithoutAtSign_ReturnsInvalidInput()
        {
            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, "player.example.test", byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-103.
        [TestMethod]
        public void SendFriendRequest_EmailAboveLengthLimit_ReturnsInvalidInput()
        {
            string email = new string('a', 60) + "@" + new string('b', 27) + ".example.test";

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, email, byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-104.
        [TestMethod]
        public void SendFriendRequest_AccountCodeTooShort_ReturnsInvalidInput()
        {
            const string shortAccountCode = "ABC1234";

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, shortAccountCode, byEmail: false),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-105.
        [TestMethod]
        public void RemoveFriend_AccountIdIsZero_ReturnsInvalidRequest()
        {
            const int invalidAccountId = 0;

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.RemoveFriend(_sessionId, invalidAccountId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        // CP-106.
        [TestMethod]
        public void GetFriends_UnknownSession_ReturnsSessionExpired()
        {
            string unknownSessionId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.GetFriends(unknownSessionId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }
    }
}
