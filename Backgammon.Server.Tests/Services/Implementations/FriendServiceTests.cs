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

        [TestMethod]
        [DataRow("requests")]
        [DataRow("accept")]
        [DataRow("reject")]
        [DataRow("remove")]
        public void FriendshipOperations_WithoutActiveSession_ReturnSessionExpired(string operation)
        {
            Action request = CreateRequestWithoutSession(operation);

            string code = ServiceFaultCode.Read<FriendFault>(request, detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        private Action CreateRequestWithoutSession(string operation)
        {
            switch (operation)
            {
                case "requests":
                    return () => _service.GetFriendRequests(null);
                case "accept":
                    return () => _service.AcceptFriendRequest(null, 1);
                case "reject":
                    return () => _service.RejectFriendRequest(null, 1);
                case "remove":
                    return () => _service.RemoveFriend(null, 1);
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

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

        [TestMethod]
        public void SendFriendRequest_BlankRecipient_ReturnsInvalidInput()
        {
            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, " ", byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        public void SendFriendRequest_EmailWithoutAtSign_ReturnsInvalidInput()
        {
            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, "player.example.test", byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        public void SendFriendRequest_EmailAboveLengthLimit_ReturnsInvalidInput()
        {
            string email = new string('a', 60) + "@" + new string('b', 27) + ".example.test";

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, email, byEmail: true),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        public void SendFriendRequest_AccountCodeTooShort_ReturnsInvalidInput()
        {
            const string shortAccountCode = "ABC1234";

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.SendFriendRequest(_sessionId, shortAccountCode, byEmail: false),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        public void RemoveFriend_AccountIdIsZero_ReturnsInvalidRequest()
        {
            const int invalidAccountId = 0;

            string code = ServiceFaultCode.Read<FriendFault>(
                () => _service.RemoveFriend(_sessionId, invalidAccountId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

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
