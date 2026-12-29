using System;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class GameCommandContractTests : LobbyTestBase
    {
        private readonly GameObserver _host = new GameObserver();
        private readonly GameObserver _guest = new GameObserver();
        private IGameCallback _callback;
        private GameService _service;
        private ActiveMatch _match;

        public enum TurnCommand { Roll, Move, Undo, Confirm }

        public enum Rejection { ExpiredSession, MissingRequest, MissingMatch, Spectator, FutureVersion, WrongPlayer }

        public enum CallbackFailure { Communication, Timeout, Disposed }

        [TestInitialize]
        public void PrepareGame()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            _callback = _host;
            _service = new GameService(() => _callback);
        }

        [TestMethod]
        [DataRow(TurnCommand.Roll, Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(TurnCommand.Roll, Rejection.MissingRequest, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Roll, Rejection.MissingMatch, ErrorCodes.MatchUnavailable)]
        [DataRow(TurnCommand.Roll, Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Roll, Rejection.FutureVersion, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Roll, Rejection.WrongPlayer, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Move, Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(TurnCommand.Move, Rejection.MissingRequest, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Move, Rejection.MissingMatch, ErrorCodes.MatchUnavailable)]
        [DataRow(TurnCommand.Move, Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Move, Rejection.FutureVersion, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Move, Rejection.WrongPlayer, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Undo, Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(TurnCommand.Undo, Rejection.MissingRequest, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Undo, Rejection.MissingMatch, ErrorCodes.MatchUnavailable)]
        [DataRow(TurnCommand.Undo, Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Undo, Rejection.FutureVersion, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Undo, Rejection.WrongPlayer, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Confirm, Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(TurnCommand.Confirm, Rejection.MissingRequest, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Confirm, Rejection.MissingMatch, ErrorCodes.MatchUnavailable)]
        [DataRow(TurnCommand.Confirm, Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(TurnCommand.Confirm, Rejection.FutureVersion, ErrorCodes.InvalidInput)]
        [DataRow(TurnCommand.Confirm, Rejection.WrongPlayer, ErrorCodes.AccessDenied)]
        public void TurnCommand_RejectedRequest_PreservesVersionAndDoesNotNotifyPlayers(
            TurnCommand command, Rejection rejection, string expectedFault)
        {
            _match.State.Phase = MatchPhase.WaitingForRoll;
            _match.State.Turn.CurrentPlayerId = _match.Session.HostPlayerId;
            _match.HostCallback = _host;
            _match.GuestCallback = _guest;
            long version = _match.State.Version;
            long submittedVersion = rejection == Rejection.FutureVersion ? version + 1 : version;
            string session = SessionFor(rejection);
            string matchId = rejection == Rejection.MissingMatch ? Guid.NewGuid().ToString() : _match.Session.MatchId;
            PlayerTurn turn = rejection == Rejection.MissingRequest ? null : Turn(matchId, submittedVersion);

            string code = ReadFault(() => RunTurnCommand(command, session, turn));

            Assert.AreEqual((expectedFault, version, 0, 0), (code, _match.State.Version, _host.StateUpdates, _guest.StateUpdates));
        }

        [TestMethod]
        [DataRow(Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(Rejection.MissingRequest, ErrorCodes.InvalidRequest)]
        public void GetPreparation_InvalidRequest_ReturnsOperationSpecificFault(Rejection rejection, string expected)
        {
            string session = SessionFor(rejection);
            string room = rejection == Rejection.MissingRequest ? string.Empty : _match.Session.RoomId;

            string code = ReadFault(() => _service.GetMatchPreparation(session, room, _match.Session.MatchId));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        [DataRow(Rejection.ExpiredSession, ErrorCodes.SessionExpired)]
        [DataRow(Rejection.Spectator, ErrorCodes.AccessDenied)]
        [DataRow(Rejection.MissingRequest, ErrorCodes.InvalidInput)]
        public void RollOpeningDie_RejectedRequest_DoesNotAdvanceOpeningRound(Rejection rejection, string expected)
        {
            string session = SessionFor(rejection);
            var opening = rejection == Rejection.MissingRequest ? null : new PlayerOpeningRoll
            {
                RoomId = _match.Session.RoomId, MatchId = _match.Session.MatchId, RoundNumber = 1
            };
            long previous = _match.Preparation.Version;

            string code = ReadFault(() => _service.RollOpeningDie(session, opening));

            Assert.AreEqual((expected, previous), (code, _match.Preparation.Version));
        }

        [TestMethod]
        [DataRow(CallbackFailure.Communication)]
        [DataRow(CallbackFailure.Timeout)]
        [DataRow(CallbackFailure.Disposed)]
        public void RegisterReady_WhenHostCallbackFails_StillInformsGuest(CallbackFailure failure)
        {
            _service.RegisterPlayerReady(TestRoom.Host.Session.SessionId, _match.Session.RoomId, _match.Session.MatchId);
            _host.PreparationError = ErrorFor(failure);
            _callback = _guest;

            MatchPreparation ready = _service.RegisterPlayerReady(
                TestRoom.Guest.Session.SessionId, _match.Session.RoomId, _match.Session.MatchId);
            _match.StopCountdown();

            Assert.AreEqual((MatchPhase.StartingCountdown, ready.Version, 2),
                (_guest.Preparation.Phase, _guest.Preparation.Version, _host.PreparationAttempts));
        }

        [TestMethod]
        [DataRow(TurnCommand.Move, MatchPhase.MovingCheckers, false, 1)]
        [DataRow(TurnCommand.Undo, MatchPhase.MovingCheckers, false, 0)]
        [DataRow(TurnCommand.Confirm, MatchPhase.WaitingForRoll, true, 1)]
        public void GuestTurn_UsesPinkMovementRulesAndPublishesResultToBothPlayers(
            TurnCommand command, MatchPhase phase, bool nextIsHost, int destinationCount)
        {
            MatchSession session = _match.Session;
            _match.State.Phase = MatchPhase.MovingCheckers;
            _match.State.Turn.CurrentPlayerId = session.GuestPlayerId;
            _match.State.Turn.Dice.FirstDieValue = 1;
            _match.State.Turn.Dice.FirstDieRemainingUses = 1;
            _match.State.Board = new MatchBoardState();
            _match.State.Board.Points[0].Owner = CheckerColor.Pink;
            _match.State.Board.Points[0].Count = 2;
            _match.HostCallback = _host;
            _match.GuestCallback = _guest;
            string guestSession = TestRoom.Guest.Session.SessionId;
            var move = new PlayerCheckerMove
            {
                RoomId = session.RoomId,
                MatchId = session.MatchId,
                ExpectedVersion = _match.State.Version,
                Move = new CheckerMove { SourcePointNumber = 1, DestinationPointNumber = 2, FirstDieUses = 1 }
            };

            MatchState moved = _service.MoveChecker(guestSession, move);
            MatchState result = command == TurnCommand.Move ? moved :
                RunTurnCommand(command, guestSession, Turn(session.MatchId, moved.Version));

            int next = nextIsHost ? session.HostPlayerId : session.GuestPlayerId;
            Assert.AreEqual((phase, next, destinationCount, result.Version, result.Version),
                (result.Phase, result.Turn.CurrentPlayerId, result.Board.Points[1].Count, _host.State.Version, _guest.State.Version));
        }

        private PlayerTurn Turn(string matchId, long version)
        {
            return new PlayerTurn { RoomId = _match.Session.RoomId, MatchId = matchId, ExpectedVersion = version };
        }

        private MatchState RunTurnCommand(TurnCommand command, string session, PlayerTurn turn)
        {
            switch (command)
            {
                case TurnCommand.Roll: return _service.RollDice(session, turn);
                case TurnCommand.Move:
                    var move = turn == null ? null : new PlayerCheckerMove
                    {
                        RoomId = turn.RoomId, MatchId = turn.MatchId, ExpectedVersion = turn.ExpectedVersion,
                        Move = new CheckerMove { SourcePointNumber = 24, DestinationPointNumber = 23, FirstDieUses = 1 }
                    };
                    return _service.MoveChecker(session, move);
                case TurnCommand.Undo: return _service.UndoCheckerMove(session, turn);
                case TurnCommand.Confirm: return _service.ConfirmTurn(session, turn);
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private string SessionFor(Rejection rejection)
        {
            switch (rejection)
            {
                case Rejection.ExpiredSession: return Guid.NewGuid().ToString();
                case Rejection.Spectator: return TestRoom.CreatePlayer().Session.SessionId;
                case Rejection.WrongPlayer: return TestRoom.Guest.Session.SessionId;
                default: return TestRoom.Host.Session.SessionId;
            }
        }

        private static Exception ErrorFor(CallbackFailure failure)
        {
            switch (failure)
            {
                case CallbackFailure.Communication: return new CommunicationException();
                case CallbackFailure.Timeout: return new TimeoutException();
                case CallbackFailure.Disposed: return new ObjectDisposedException(nameof(GameObserver));
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private static string ReadFault(Action operation)
        {
            return ServiceFaultCode.Read<MatchFault>(operation, fault => fault.ErrorCode);
        }

        private sealed class GameObserver : IGameCallback
        {
            public MatchState State { get; private set; }
            public int StateUpdates { get; private set; }
            public MatchPreparation Preparation { get; private set; }
            public int PreparationAttempts { get; private set; }
            public Exception PreparationError { get; set; }

            public void OnMatchStateUpdated(MatchState state)
            {
                State = state;
                StateUpdates++;
            }

            public void OnMatchPreparationUpdated(MatchPreparation preparation)
            {
                PreparationAttempts++;
                if (PreparationError != null)
                {
                    throw PreparationError;
                }
                Preparation = preparation;
            }
        }
    }
}
