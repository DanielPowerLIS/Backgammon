using System;
using System.Threading;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public class PlayerSessionManagerTests
    {
        private const int ProfileId = 920073;

        [TestMethod]
        public void GetSession_ReadWithoutActivity_PreservesExpiration()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                PlayerSession read = manager.GetSession(session.SessionId, registerActivity: false);

                Assert.AreEqual(session.ExpiresAtUtc, read.ExpiresAtUtc);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void GetSession_RegisteringActivity_ExtendsSessionExpiration()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");
            DateTime beforeActivity = DateTime.UtcNow;

            try
            {
                if (!SpinWait.SpinUntil(() => DateTime.UtcNow > beforeActivity, TimeSpan.FromSeconds(1)))
                {
                    throw new TimeoutException("The clock did not advance.");
                }
                PlayerSession read = manager.GetSession(session.SessionId, registerActivity: true);

                Assert.IsGreaterThan(session.ExpiresAtUtc, read.ExpiresAtUtc);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void GetSession_EditingReturnedCopy_DoesNotChangeSavedIdentity()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                PlayerSession copy = manager.GetSession(session.SessionId, false);
                copy.PlayerId = 0;
                copy.Username = "Edited";
                PlayerSession stored = manager.GetSession(session.SessionId, false);

                Assert.AreEqual((ProfileId, "Rosa"), (stored.PlayerId, stored.Username));
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void GetProfileId_ActiveSession_ReturnsPlayerProfile()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                int profileId = manager.GetProfileId(session.SessionId);

                Assert.AreEqual(ProfileId, profileId);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void GetProfileId_RemovedSession_ReturnsTypedSessionExpiredFault()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");
            manager.RemoveSession(session.SessionId);

            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => manager.GetProfileId(session.SessionId), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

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
