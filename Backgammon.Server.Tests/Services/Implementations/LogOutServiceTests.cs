using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class LogOutServiceTests
    {
        private const int PlayerId = 910003;
        private const string Username = "LogOutTestPlayer";
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private string _sessionId;

        [TestInitialize]
        public void OpenSession()
        {
            PlayerSession session = _sessions.CreateSession(PlayerId, Username);
            _sessionId = session.SessionId;
        }

        [TestCleanup]
        public void CloseSession()
        {
            _sessions.RemoveSession(_sessionId);
        }

        // CP-119.
        [TestMethod]
        public void LogOut_ActiveSession_PreventsSessionReuse()
        {
            var service = new LogOutService();

            service.LogOut(_sessionId);

            Assert.Throws<UnauthorizedAccessException>(() => _sessions.GetSession(_sessionId, registerActivity: false));
        }

        // CP-120.
        [TestMethod]
        public void LogOut_PlayerHasSecondSession_PreservesSecondSession()
        {
            var service = new LogOutService();
            PlayerSession secondSession = _sessions.CreateSession(PlayerId, Username);

            try
            {
                service.LogOut(_sessionId);

                PlayerSession remaining = _sessions.GetSession(secondSession.SessionId, registerActivity: false);
                Assert.AreEqual(secondSession.SessionId, remaining.SessionId);
            }
            finally
            {
                _sessions.RemoveSession(secondSession.SessionId);
            }
        }
    }
}
