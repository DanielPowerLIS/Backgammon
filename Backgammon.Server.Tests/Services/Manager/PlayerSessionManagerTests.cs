using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public class PlayerSessionManagerTests
    {
        [TestMethod]
        public void GetSession_Unknown_ThrowsUnauthorizedAccess()
        {
            var manager = new PlayerSessionManager();
            string sessionId = "invalid-session-id";

            Assert.Throws<UnauthorizedAccessException>(
                () => manager.GetSession(sessionId, false));
        }

        [TestMethod]
        public void CreateSession_Valid_StoresId()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(1, "TestUser");

            try
            {
                PlayerSession stored = manager.GetSession(session.SessionId, false);

                Assert.AreEqual(session.SessionId, stored.SessionId);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_Valid_StoresPlayerId()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(1, "TestUser");

            try
            {
                PlayerSession stored = manager.GetSession(session.SessionId, false);

                Assert.AreEqual(1, stored.PlayerId);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_Valid_StoresName()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(1, "TestUser");

            try
            {
                PlayerSession stored = manager.GetSession(session.SessionId, false);

                Assert.AreEqual("TestUser", stored.Username);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void RemoveSession_Existing_RejectsReuse()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(1, "TestUser");

            manager.RemoveSession(session.SessionId);

            Assert.Throws<UnauthorizedAccessException>(
                () => manager.GetSession(session.SessionId, false));
        }
    }
}
