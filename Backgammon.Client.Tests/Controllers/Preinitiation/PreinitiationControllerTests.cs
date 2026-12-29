using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Preinitiation;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.PreinitiationReference;

using LobbyData = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Preinitiation
{
    [TestClass]
    [DoNotParallelize]
    public sealed class PreinitiationControllerTests
    {
        private const string SessionId = "room-session";
        private const string RoomCode = "ABC123";

        [TestInitialize]
        public void SetSession()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
        }

        [TestCleanup]
        public void ClearContext()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("ABC12")]
        [DataRow("ABC123 ")]
        [DataRow("abc123")]
        [DataRow("AB_123")]
        public async Task JoinLobby_WithInvalidCode_ReportsFieldWithoutCallingService(string roomId)
        {
            var controller = CreateController(join: UnexpectedJoin);

            InputValidationResult result = await controller.JoinLobbyAsync(roomId);

            Assert.AreEqual((false, ErrorCodes.InvalidRoomCode, nameof(LobbyData.RoomId)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public void CreateLobby_UsesActiveSessionAndStoresServiceResponse()
        {
            var lobby = new LobbyData { RoomId = RoomCode };
            string submittedSession = null;
            LobbyData Create(string sessionId)
            {
                submittedSession = sessionId;
                return lobby;
            }
            var controller = CreateController(create: Create);

            bool created = controller.CreateLobby();

            Assert.AreEqual((true, SessionId, lobby), (created, submittedSession, LobbyContext.GetLobby()));
        }

        [TestMethod]
        public void CreateLobby_WhenServerRejectsRequest_PreservesPreviousLobby()
        {
            var previous = new LobbyData { RoomId = "XYZ123" };
            LobbyContext.SaveLobby(previous);
            var fault = new FaultException<PreinitiationFault>(
                new PreinitiationFault { ErrorCode = ErrorCodes.ServiceUnavailable });
            var controller = CreateController(create: session => throw fault);

            try
            {
                controller.CreateLobby();
                throw new InvalidOperationException("The controller should propagate the service fault.");
            }
            catch (FaultException<PreinitiationFault> error)
            {
                Assert.AreEqual((fault, previous), (error, LobbyContext.GetLobby()));
            }
        }

        [TestMethod]
        public async Task JoinLobby_WithValidCode_SendsIdentifiersAndStoresJoinedLobby()
        {
            var joined = new LobbyData { RoomId = RoomCode, HostUsername = "Rosa" };
            (string Session, string Room) src = default;
            Task<LobbyData> Join(string session, string roomId)
            {
                src = (session, roomId);
                return Task.FromResult(joined);
            }
            var controller = CreateController(join: Join);

            InputValidationResult result = await controller.JoinLobbyAsync(RoomCode);

            Assert.AreEqual((true, (SessionId, RoomCode), joined), (result.IsValid, src, LobbyContext.GetLobby()));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task JoinLobby_WhenServiceFails_PropagatesErrorWithoutReplacingLobby(bool transport)
        {
            var previous = new LobbyData { RoomId = "XYZ123" };
            LobbyContext.SaveLobby(previous);
            Exception submittedError = transport ? (Exception)new CommunicationException("Connection lost.") :
                new FaultException<PreinitiationFault>(new PreinitiationFault { ErrorCode = ErrorCodes.LobbyFull });
            var controller = CreateController(join: (session, roomId) => Task.FromException<LobbyData>(submittedError));

            try
            {
                await controller.JoinLobbyAsync(RoomCode);
                throw new InvalidOperationException("The join unexpectedly succeeded.");
            }
            catch (CommunicationException error)
            {
                Assert.AreEqual((submittedError, previous), ((Exception)error, LobbyContext.GetLobby()));
            }
        }

        [TestMethod]
        public async Task JoinLobby_WithNoSession_StopsBeforeCallingService()
        {
            PlayerSessionContext.ClearSession();
            var controller = CreateController(join: UnexpectedJoin);

            await Assert.ThrowsAsync<NullReferenceException>(() => controller.JoinLobbyAsync(RoomCode));
        }

        [TestMethod]
        public void CloseConnection_ForwardsCleanupToActiveChannel()
        {
            int closes = 0;
            var controller = CreateController(close: () => closes++);

            controller.CloseConnection();

            Assert.AreEqual(1, closes);
        }

        private static PreinitiationController CreateController(Func<string, LobbyData> create = null,
            Func<string, string, Task<LobbyData>> join = null, Action close = null)
        {
            return new PreinitiationController(new PreinitiationCallback(), create, join, close);
        }

        private static Task<LobbyData> UnexpectedJoin(string session, string room)
        {
            throw new InvalidOperationException("The controller should validate local state before contacting the service.");
        }
    }
}
