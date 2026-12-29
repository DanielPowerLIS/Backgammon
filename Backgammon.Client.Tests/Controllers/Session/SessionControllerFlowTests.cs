using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.GuestAccess;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Tests.Communication;

using GuestSession = Backgammon.Client.GuestAccessReference.PlayerSession;

namespace Backgammon.Client.Tests.Controllers.Session
{
    [TestClass]
    [DoNotParallelize]
    public sealed class SessionControllerFlowTests
    {
        [TestCleanup]
        public void ClearCurrentSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task AccessAsGuestAsync_Success_MapsSessionAndAnnouncesIt()
        {
            var guest = new GuestSession
            {
                SessionId = "guest-session",
                PlayerId = -11,
                Username = "Guest-10001",
                IsGuest = true,
                ExpiresAtUtc = new DateTime(2026, 1, 1, 13, 0, 0, DateTimeKind.Utc),
                IsPlaying = false
            };
            var service = new RecordingSessionServices { Response = guest };
            var channel = new RecordingChannel();
            var controller = new GuestAccessController(new GuestAccessClient(() => (service, channel)));
            PlayerSession announced = null;
            void Record(PlayerSession value) => announced = value;
            PlayerSessionContext.SessionSaved += Record;

            try
            {
                await controller.AccessAsGuestAsync();
            }
            finally
            {
                PlayerSessionContext.SessionSaved -= Record;
            }

            PlayerSession saved = PlayerSessionContext.GetSession();
            Assert.AreEqual((guest.SessionId, guest.PlayerId, guest.Username, guest.IsGuest, guest.ExpiresAtUtc,
                guest.IsPlaying, saved), (saved.SessionId, saved.PlayerId, saved.Username, saved.IsGuest,
                    saved.ExpiresAtUtc, saved.IsPlaying, announced));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task AccessAsGuestAsync_ServiceFault_KeepsPreviouslyStoredSession()
        {
            var previous = new PlayerSession { SessionId = "existing-player" };
            PlayerSessionContext.SaveSession(previous);
            var error = new FaultException("Guest access unavailable.");
            var service = new RecordingSessionServices { OperationError = error };
            var channel = new RecordingChannel();
            var controller = new GuestAccessController(new GuestAccessClient(() => (service, channel)));
            FaultException reportedError = null;

            try
            {
                await controller.AccessAsGuestAsync();
            }
            catch (FaultException failure)
            {
                reportedError = failure;
            }

            Assert.AreEqual((error, previous), (reportedError, PlayerSessionContext.GetSession()));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task LogOutAsync_SessionExists_SendsIdentifierAndClearsLocalSession()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "active-player" });
            var service = new RecordingSessionServices();
            var channel = new RecordingChannel();
            var controller = new LogOutController(new LogOutClient(() => (service, channel)));

            await controller.LogOutAsync();

            bool hasSession = PlayerSessionContext.TryGetSession(out _);
            Assert.AreEqual(("active-player", false), ((string)service.Call.Last(), hasSession));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task LogOutAsync_ConnectionDrops_ClearsLocalSessionAndReportsFailure()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "active-player" });
            var error = new CommunicationException("Log out connection dropped.");
            var service = new RecordingSessionServices { OperationError = error };
            var channel = new RecordingChannel();
            var controller = new LogOutController(new LogOutClient(() => (service, channel)));
            CommunicationException reportedError = null;

            try
            {
                await controller.LogOutAsync();
            }
            catch (CommunicationException failure)
            {
                reportedError = failure;
            }

            bool hasSession = PlayerSessionContext.TryGetSession(out _);
            Assert.AreEqual((error, false), (reportedError, hasSession));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task LogOutAsync_AlreadySignedOut_LeavesServerUntouched()
        {
            PlayerSessionContext.ClearSession();
            var service = new RecordingSessionServices();
            var channel = new RecordingChannel();
            var controller = new LogOutController(new LogOutClient(() => (service, channel)));
            NullReferenceException reportedError = null;

            try
            {
                await controller.LogOutAsync();
            }
            catch (NullReferenceException error)
            {
                reportedError = error;
            }

            Assert.AreEqual(("No player session has been stored.", (object[])null),
                (reportedError?.Message, service.Call));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void ClearSession_ClearsBeforeNotifyingSubscribers()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "active-player" });
            bool? hasSessionDuringNotification = null;
            void ReadSession() => hasSessionDuringNotification = PlayerSessionContext.TryGetSession(out _);
            PlayerSessionContext.SessionCleared += ReadSession;

            try
            {
                PlayerSessionContext.ClearSession();
            }
            finally
            {
                PlayerSessionContext.SessionCleared -= ReadSession;
            }

            Assert.IsFalse(hasSessionDuringNotification.GetValueOrDefault(true));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveSession_NullValue_RejectsMissingSession()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => PlayerSessionContext.SaveSession(null));
        }
    }
}
