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

        [TestMethod]
        public void LogOut_ActiveSession_PreventsSessionReuse()
        {
            var service = new LogOutService();

            service.LogOut(_sessionId);

            Assert.Throws<UnauthorizedAccessException>(() => _sessions.GetSession(_sessionId, registerActivity: false));
        }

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

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow(" ")]
        [DataRow("unknown-session")]
        public void LogOut_NoMatchingSession_KeepsOtherSessionActive(string invalidSession)
        {
            var service = new LogOutService();

            service.LogOut(invalidSession);

            Assert.AreEqual(PlayerId, _sessions.GetSession(_sessionId, false).PlayerId);
        }

        [TestMethod]
        public void LogOut_SameSessionTwice_RemainsSignedOut()
        {
            var service = new LogOutService();
            service.LogOut(_sessionId);

            service.LogOut(_sessionId);

            Assert.Throws<UnauthorizedAccessException>(() => _sessions.GetSession(_sessionId, false));
        }

        [TestMethod]
        public void LogOut_GuestSession_RevokesGuestAccess()
        {
            PlayerSession guest = _sessions.CreateGuestSession();
            var service = new LogOutService();

            service.LogOut(guest.SessionId);

            Assert.Throws<UnauthorizedAccessException>(() => _sessions.GetSession(guest.SessionId, false));
        }

        [TestMethod]
        public void LogOut_LastSession_PlayerIsReportedOffline()
        {
            var service = new LogOutService();

            service.LogOut(_sessionId);

            Assert.IsFalse(_sessions.IsPlayerOnline(PlayerId));
        }

        [TestMethod]
        public void LogOut_OnlyOneOfTwoSessions_PlayerIsStillOnline()
        {
            PlayerSession second = _sessions.CreateSession(PlayerId, Username);
            try
            {
                new LogOutService().LogOut(_sessionId);

                Assert.IsTrue(_sessions.IsPlayerOnline(PlayerId));
            }
            finally
            {
                _sessions.RemoveSession(second.SessionId);
            }
        }
    }
}
