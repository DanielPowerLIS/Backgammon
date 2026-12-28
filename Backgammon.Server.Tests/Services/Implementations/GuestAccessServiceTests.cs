using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class GuestAccessServiceTests
    {
        private readonly GuestAccessService _service = new GuestAccessService();
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly List<string> _sessionIds = new List<string>();

        [TestCleanup]
        public void CloseGuestSessions()
        {
            foreach (string sessionId in _sessionIds)
            {
                _sessions.RemoveSession(sessionId);
            }
        }

        // CP-117.
        [TestMethod]
        public void AccessAsGuest_NewVisitor_RegistersAnIdleGuestSession()
        {
            PlayerSession guest = OpenGuestSession();

            PlayerSession stored = _sessions.GetSession(guest.SessionId, registerActivity: false);
            Assert.AreEqual((guest.PlayerId, true, false), (stored.PlayerId, stored.IsGuest, stored.IsPlaying));
        }

        // CP-118.
        [TestMethod]
        public void AccessAsGuest_SecondVisitor_AssignsDifferentPlayerId()
        {
            PlayerSession firstGuest = OpenGuestSession();

            PlayerSession secondGuest = OpenGuestSession();

            Assert.AreNotEqual(firstGuest.PlayerId, secondGuest.PlayerId);
        }

        private PlayerSession OpenGuestSession()
        {
            PlayerSession session = _service.AccessAsGuest();
            _sessionIds.Add(session.SessionId);
            return session;
        }
    }
}
