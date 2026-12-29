using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.LobbyReference;
using Backgammon.Client.PreinitiationReference;

using LobbyData = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Lobby
{
    [TestClass]
    [DoNotParallelize]
    public sealed class LobbyControllerTests
    {
        private const string SessionId = "lobby-session";
        private const string CurrentRoom = "ABC123";
        private const string RecoveredRoom = "DEF456";
        private readonly LobbyData _current = new LobbyData { RoomId = CurrentRoom };
        private LobbyController _controller;
        private (string Method, string Session, string Room) _request;
        private Exception _error;

        public enum Command { Leave, LeaveRecovered, Kick }

        public enum Failure { ServiceFault, ConnectionLost, Timeout }

        [TestInitialize]
        public void OpenLobby()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            LobbyContext.SaveLobby(_current);
            _controller = new LobbyController(Leave, Kick);
        }

        [TestCleanup]
        public void ClearState()
        {
            _controller?.StopListening();
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(Command.Leave)]
        [DataRow(Command.LeaveRecovered)]
        [DataRow(Command.Kick)]
        public async Task LobbyCommand_UsesCorrectRoomAndClearsContextOnlyForCurrentDeparture(Command command)
        {
            await Run(command);

            Assert.AreEqual((ExpectedRequest(command), command == Command.Leave ? null : _current),
                (_request, CurrentLobbyOrNull()));
        }

        [TestMethod]
        [DataRow(Command.Leave, Failure.ServiceFault)]
        [DataRow(Command.Leave, Failure.ConnectionLost)]
        [DataRow(Command.Leave, Failure.Timeout)]
        [DataRow(Command.LeaveRecovered, Failure.ServiceFault)]
        [DataRow(Command.LeaveRecovered, Failure.ConnectionLost)]
        [DataRow(Command.LeaveRecovered, Failure.Timeout)]
        [DataRow(Command.Kick, Failure.ServiceFault)]
        [DataRow(Command.Kick, Failure.ConnectionLost)]
        [DataRow(Command.Kick, Failure.Timeout)]
        public async Task LobbyCommand_WhenServiceFails_LeavesCurrentLobbyAvailable(Command command, Failure failure)
        {
            _error = FailureFor(failure);
            Exception actual = null;

            try
            {
                await Run(command);
            }
            catch (Exception error) when (error is CommunicationException || error is TimeoutException)
            {
                actual = error;
            }

            Assert.AreEqual((ExpectedRequest(command), _error, _current), (_request, actual, LobbyContext.GetLobby()));
        }

        [TestMethod]
        public void StartListening_Twice_SubscribesToLobbyEventsOnlyOnce()
        {
            int changes = 0;
            int closes = 0;
            _controller.LobbyUpdated += () => changes++;
            _controller.LobbyClosed += reason => closes++;
            _controller.StartListening();
            _controller.StartListening();

            LobbyContext.SaveLobby(_current);
            LobbyContext.CloseLobby(LobbyCloseReason.HostLeft);

            Assert.AreEqual((1, 1), (changes, closes));
        }

        [TestMethod]
        public void StopListening_SubsequentLobbyEvents_AreNotForwarded()
        {
            int events = 0;
            _controller.LobbyUpdated += () => events++;
            _controller.LobbyClosed += reason => events++;
            _controller.StartListening();
            _controller.StopListening();

            LobbyContext.SaveLobby(_current);
            LobbyContext.CloseLobby(LobbyCloseReason.PlayerKicked);

            Assert.AreEqual(0, events);
        }

        [TestMethod]
        public void ClearLobby_RemovesPendingMatchNotificationForSameRoom()
        {
            LobbyContext.RegisterMatchStarted(CurrentRoom, "abandoned-match");

            _controller.ClearLobby();
            LobbyContext.SaveLobby(_current);

            Assert.AreEqual(string.Empty, LobbyContext.ConsumePendingMatchId(CurrentRoom));
        }

        private Task Run(Command command)
        {
            switch (command)
            {
                case Command.Leave: return _controller.LeaveLobbyAsync();
                case Command.LeaveRecovered: return _controller.LeaveRecoveredLobbyAsync(RecoveredRoom);
                case Command.Kick: return _controller.KickGuestAsync();
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private Task Leave(string session, string room)
        {
            _request = ("Leave", session, room);
            return _error == null ? Task.CompletedTask : Task.FromException(_error);
        }

        private Task Kick(string session, string room)
        {
            _request = ("Kick", session, room);
            return _error == null ? Task.CompletedTask : Task.FromException(_error);
        }

        private static (string Method, string Session, string Room) ExpectedRequest(Command command)
        {
            return (command == Command.Kick ? "Kick" : "Leave", SessionId,
                command == Command.LeaveRecovered ? RecoveredRoom : CurrentRoom);
        }

        private static LobbyData CurrentLobbyOrNull()
        {
            try
            {
                return LobbyContext.GetLobby();
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        private static Exception FailureFor(Failure failure)
        {
            switch (failure)
            {
                case Failure.ServiceFault: return new FaultException<LobbyFault>(new LobbyFault());
                case Failure.ConnectionLost: return new CommunicationException();
                case Failure.Timeout: return new TimeoutException();
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }
    }
}
