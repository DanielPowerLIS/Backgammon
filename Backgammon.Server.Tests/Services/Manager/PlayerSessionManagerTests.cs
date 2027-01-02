using System;
using System.Threading;
using System.Threading.Tasks;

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

        [TestMethod]
        public void CreateSession_Token_ContainsThirtyTwoBytes()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                byte[] token = Convert.FromBase64String(session.SessionId);

                Assert.AreEqual(32, token.Length);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_SameAccount_GeneratesDistinctTokens()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                Assert.AreNotEqual(first.SessionId, second.SessionId);
            }
            finally
            {
                manager.RemoveSession(first.SessionId);
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_SameAccount_RevokesPreviousSession()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                Assert.Throws<UnauthorizedAccessException>(
                    () => manager.GetSession(first.SessionId, false));
            }
            finally
            {
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_DifferentAccount_PreservesFirstSession()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId + 1, "Alex");

            try
            {
                Assert.AreEqual(ProfileId,
                    manager.GetSession(first.SessionId, false).PlayerId);
            }
            finally
            {
                manager.RemoveSession(first.SessionId);
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void CreateSession_ConcurrentSignIns_KeepOneSession()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first;
            PlayerSession second;

            using (var start = new ManualResetEventSlim(false))
            {
                Task<PlayerSession> firstCreation = Task.Run(() =>
                {
                    start.Wait();
                    PlayerSession session = manager.CreateSession(ProfileId, "Rosa");
                    return session;
                });
                Task<PlayerSession> secondCreation = Task.Run(() =>
                {
                    start.Wait();
                    PlayerSession session = manager.CreateSession(ProfileId, "Rosa");
                    return session;
                });

                start.Set();
                first = firstCreation.Result;
                second = secondCreation.Result;
            }

            try
            {
                int activeCount = 0;

                if (IsSessionActive(manager, first.SessionId))
                {
                    activeCount++;
                }

                if (IsSessionActive(manager, second.SessionId))
                {
                    activeCount++;
                }

                Assert.AreEqual(1, activeCount);
            }
            finally
            {
                manager.RemoveSession(first.SessionId);
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void RemoveSession_ReplacedSession_KeepsCurrentAccessible()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                manager.RemoveSession(first.SessionId);

                Assert.AreEqual(ProfileId, manager.GetSession(second.SessionId, false).PlayerId);
            }
            finally
            {
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void RemoveSession_ReplacedSession_KeepsPlayerOnline()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                manager.RemoveSession(first.SessionId);

                Assert.IsTrue(manager.IsPlayerOnline(ProfileId));
            }
            finally
            {
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void RemoveSession_CurrentSession_MarksPlayerOffline()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateSession(ProfileId, "Rosa");
            PlayerSession second = manager.CreateSession(ProfileId, "Rosa");

            manager.RemoveSession(first.SessionId);
            manager.RemoveSession(second.SessionId);

            Assert.IsFalse(manager.IsPlayerOnline(ProfileId));
        }

        [TestMethod]
        public void IsPlayerOnline_UnknownPlayer_ReturnsFalse()
        {
            var manager = new PlayerSessionManager();

            Assert.IsFalse(manager.IsPlayerOnline(int.MaxValue));
        }

        [TestMethod]
        public void CreateGuestSession_PlayerId_IsNegative()
        {
            var manager = new PlayerSessionManager();
            PlayerSession guest = manager.CreateGuestSession();

            try
            {
                Assert.IsLessThan(0, guest.PlayerId);
            }
            finally
            {
                manager.RemoveSession(guest.SessionId);
            }
        }

        [TestMethod]
        public void CreateGuestSession_TwoGuests_HaveDifferentIds()
        {
            var manager = new PlayerSessionManager();
            PlayerSession first = manager.CreateGuestSession();
            PlayerSession second = manager.CreateGuestSession();

            try
            {
                Assert.AreNotEqual(first.PlayerId, second.PlayerId);
            }
            finally
            {
                manager.RemoveSession(first.SessionId);
                manager.RemoveSession(second.SessionId);
            }
        }

        [TestMethod]
        public void CreateGuestSession_GuestFlag_IsTrue()
        {
            var manager = new PlayerSessionManager();
            PlayerSession guest = manager.CreateGuestSession();

            try
            {
                Assert.IsTrue(manager.GetSession(guest.SessionId, false).IsGuest);
            }
            finally
            {
                manager.RemoveSession(guest.SessionId);
            }
        }

        [TestMethod]
        public void GetSession_EditingReturnedExpiry_DoesNotChangeStoredExpiry()
        {
            var manager = new PlayerSessionManager();
            PlayerSession session = manager.CreateSession(ProfileId, "Rosa");

            try
            {
                PlayerSession copy = manager.GetSession(session.SessionId, false);
                copy.ExpiresAtUtc = DateTime.MinValue;

                Assert.AreEqual(session.ExpiresAtUtc,
                    manager.GetSession(session.SessionId, false).ExpiresAtUtc);
            }
            finally
            {
                manager.RemoveSession(session.SessionId);
            }
        }

        private static bool IsSessionActive(PlayerSessionManager manager, string sessionId)
        {
            try
            {
                manager.GetSession(sessionId, false);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
