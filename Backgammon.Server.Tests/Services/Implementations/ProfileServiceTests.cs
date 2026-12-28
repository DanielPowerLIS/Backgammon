using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class ProfileServiceTests
    {
        private readonly ProfileService _service = new ProfileService();

        // CP-107.
        [TestMethod]
        public void GetPlayerProfile_UnknownSession_ReturnsSessionExpired()
        {
            string unknownSessionId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.GetPlayerProfile(unknownSessionId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        // CP-108.
        [TestMethod]
        public void GetFriendProfile_AccountIdIsZero_ReturnsInvalidRequest()
        {
            const int ownProfileId = 910002;
            const int invalidFriendAccountId = 0;
            var sessions = new PlayerSessionManager();
            PlayerSession session = sessions.CreateSession(ownProfileId, "ProfileTestPlayer");
            string sessionId = session.SessionId;

            try
            {
                string code = ServiceFaultCode.Read<PlayerProfileFault>(
                    () => _service.GetFriendProfile(sessionId, invalidFriendAccountId),
                    detail => detail.ErrorCode);

                Assert.AreEqual(ErrorCodes.InvalidRequest, code);
            }
            finally
            {
                sessions.RemoveSession(sessionId);
            }
        }

        // CP-109.
        [TestMethod]
        public void ChangeAvatar_BlankSession_ReturnsSessionExpired()
        {
            const int avatarId = 1;

            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.ChangeAvatar(string.Empty, avatarId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        // CP-110.
        [TestMethod]
        public void UpdateDescription_MissingSession_ReturnsSessionExpired()
        {
            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.UpdateDescription(null, "Ready for a match."),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }
    }
}
