using System;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class GameServiceFlowTests : LobbyTestBase
    {
        private const int SourcePoint = 24;
        private const int DestinationPoint = 23;
        private readonly GameCallbackRecorder _hostNotifications = new GameCallbackRecorder();
        private readonly GameCallbackRecorder _guestNotifications = new GameCallbackRecorder();
        private ActiveMatch _match;
        private GameService _service;
        private IGameCallback _callback;
        private string HostSessionId => TestRoom.Host.Session.SessionId;
        private string GuestSessionId => TestRoom.Guest.Session.SessionId;

        public enum ReadyFailure
        {
            Outsider,
            UnknownMatch,
            MissingIdentifier
        }

        public enum DeliveryFailure
        {
            ConnectionLost,
            Timeout,
            Disposed
        }

        [TestInitialize]
        public void CreateMatch()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            _callback = _hostNotifications;
            _service = new GameService(() => _callback);
        }

        [TestMethod]
        [DataRow(false, MatchPhase.WaitingForPlayers)]
        [DataRow(true, MatchPhase.StartingCountdown)]
        public void RegisterPlayerReady_BroadcastsPreparationAndStartsWhenBothPlayersAreReady(
            bool bothPlayers, MatchPhase expected)
        {
            MatchPreparation preparation = _service.RegisterPlayerReady(HostSessionId, _match.Session.RoomId,
                _match.Session.MatchId);

            if (bothPlayers)
            {
                _callback = _guestNotifications;
                preparation = _service.RegisterPlayerReady(GuestSessionId, _match.Session.RoomId, _match.Session.MatchId);
                _match.StopCountdown();
            }

            Assert.AreEqual((expected, expected, bothPlayers ? (MatchPhase?)expected : null),
                (preparation.Phase, _hostNotifications.Preparation.Phase, _guestNotifications.Preparation?.Phase));
        }

        [TestMethod]
        [DataRow(ReadyFailure.Outsider, ErrorCodes.AccessDenied)]
        [DataRow(ReadyFailure.UnknownMatch, ErrorCodes.MatchUnavailable)]
        [DataRow(ReadyFailure.MissingIdentifier, ErrorCodes.InvalidRequest)]
        public void RegisterPlayerReady_InvalidRequest_MapsServiceFault(ReadyFailure reason, string expected)
        {
            string sessionId = reason == ReadyFailure.Outsider ? TestRoom.CreatePlayer().Session.SessionId : HostSessionId;
            string roomId = reason == ReadyFailure.MissingIdentifier ? string.Empty : _match.Session.RoomId;
            string matchId = reason == ReadyFailure.UnknownMatch ? Guid.NewGuid().ToString() : _match.Session.MatchId;

            string code = ReadFault(() => _service.RegisterPlayerReady(sessionId, roomId, matchId));

            Assert.AreEqual((expected, (MatchPreparation)null), (code, _hostNotifications.Preparation));
        }

        [TestMethod]
        public void RollOpeningDie_WithCurrentRound_PublishesResultToBothPlayers()
        {
            PlayerOpeningRoll request = BeginOpeningRoll();

            MatchPreparation preparation = _service.RollOpeningDie(HostSessionId, request);

            int rolled = preparation.OpeningRoll.HostDieValue;
            Assert.AreEqual((true, 0, rolled, rolled),
                (rolled >= 1 && rolled <= 6, preparation.OpeningRoll.GuestDieValue,
                    _hostNotifications.Preparation.OpeningRoll.HostDieValue,
                    _guestNotifications.Preparation.OpeningRoll.HostDieValue));
        }

        [TestMethod]
        public void RollOpeningDie_SecondAttemptInSameRound_ReportsInvalidInput()
        {
            PlayerOpeningRoll request = BeginOpeningRoll();
            MatchPreparation first = _service.RollOpeningDie(HostSessionId, request);

            string code = ReadFault(() => _service.RollOpeningDie(HostSessionId, request));

            Assert.AreEqual((ErrorCodes.InvalidInput, first.Version), (code, _hostNotifications.Preparation.Version));
        }

        [TestMethod]
        public void RollDice_OnCurrentTurn_BroadcastsDiceAndMovesAtNewVersion()
        {
            SetHostTurn();
            PlayerTurn turn = TurnRequest();

            MatchState state = _service.RollDice(HostSessionId, turn);

            Assert.AreEqual((MatchPhase.MovingCheckers, turn.ExpectedVersion + 1, state.Version, state.Version, true),
                (state.Phase, state.Version, _hostNotifications.State.Version, _guestNotifications.State.Version,
                    state.Turn.AvailableMoves.Length > 0));
        }

        [TestMethod]
        [DataRow(DeliveryFailure.ConnectionLost)]
        [DataRow(DeliveryFailure.Timeout)]
        [DataRow(DeliveryFailure.Disposed)]
        public void RollDice_WhenHostCallbackFails_StillPublishesStateToGuest(DeliveryFailure failure)
        {
            SetHostTurn();
            _hostNotifications.StateDeliveryError = DeliveryError(failure);

            MatchState state = _service.RollDice(HostSessionId, TurnRequest());

            Assert.AreEqual((MatchPhase.MovingCheckers, state.Version, 1),
                (state.Phase, _guestNotifications.State.Version, _hostNotifications.StateAttempts));
        }

        [TestMethod]
        public void MoveChecker_CapturingOpponent_PublishesBarAndCaptureScore()
        {
            PlayerCheckerMove request = SetCaptureMove();
            int startingPot = _match.State.SharedPot;

            MatchState state = _service.MoveChecker(HostSessionId, request);

            Assert.AreEqual((1, startingPot + 10, true, state.Version),
                (state.Board.PinkOnBar, state.SharedPot, state.Turn.CanUndo, _guestNotifications.State.Version));
        }

        [TestMethod]
        public void UndoCheckerMove_AfterCapture_RestoresBoardAndBroadcastsReversion()
        {
            PlayerCheckerMove request = SetCaptureMove();
            int startingPot = _match.State.SharedPot;
            _service.MoveChecker(HostSessionId, request);

            MatchState restored = _service.UndoCheckerMove(HostSessionId, TurnRequest());

            Assert.AreEqual((0, startingPot, CheckerColor.Pink, 1, false, restored.Version),
                (restored.Board.PinkOnBar, restored.SharedPot, restored.Board.Points[DestinationPoint - 1].Owner,
                    restored.Turn.Dice.FirstDieRemainingUses, restored.Turn.CanUndo, _guestNotifications.State.Version));
        }

        [TestMethod]
        public void ConfirmTurn_AfterLastLegalMove_HandsControlToGuest()
        {
            PlayerCheckerMove request = SetCaptureMove();
            _service.MoveChecker(HostSessionId, request);

            MatchState state = _service.ConfirmTurn(HostSessionId, TurnRequest());

            Assert.AreEqual((MatchPhase.WaitingForRoll, _match.Session.GuestPlayerId, state.Version, false),
                (state.Phase, state.Turn.CurrentPlayerId, _guestNotifications.State.Version, state.Turn.CanUndo));
        }

        [TestMethod]
        public void ConfirmTurn_WhileLegalMoveRemains_RejectsAndKeepsSameTurn()
        {
            SetCaptureMove();
            PlayerTurn turn = TurnRequest();

            string code = ReadFault(() => _service.ConfirmTurn(HostSessionId, turn));

            Assert.AreEqual((ErrorCodes.InvalidInput, _match.Session.HostPlayerId, turn.ExpectedVersion, (MatchState)null),
                (code, _match.State.Turn.CurrentPlayerId, _match.State.Version, _guestNotifications.State));
        }

        private void SetHostTurn()
        {
            _match.State.Phase = MatchPhase.WaitingForRoll;
            _match.State.Turn.CurrentPlayerId = _match.Session.HostPlayerId;
            _match.Clock.StartTurn(isHostTurn: true);
            _match.HostCallback = _hostNotifications;
            _match.GuestCallback = _guestNotifications;
        }

        private PlayerCheckerMove SetCaptureMove()
        {
            SetHostTurn();
            _match.State.Phase = MatchPhase.MovingCheckers;
            _match.State.Turn.Dice.FirstDieValue = 1;
            _match.State.Turn.Dice.FirstDieRemainingUses = 1;
            MatchPointState destination = _match.State.Board.Points[DestinationPoint - 1];
            destination.Count = 1;
            destination.Owner = CheckerColor.Pink;
            return new PlayerCheckerMove
            {
                RoomId = _match.Session.RoomId,
                MatchId = _match.Session.MatchId,
                ExpectedVersion = _match.State.Version,
                Move = new CheckerMove
                {
                    SourcePointNumber = SourcePoint,
                    DestinationPointNumber = DestinationPoint,
                    FirstDieUses = 1
                }
            };
        }

        private PlayerOpeningRoll BeginOpeningRoll()
        {
            MatchSession session = _match.Session;
            _service.RegisterPlayerReady(HostSessionId, session.RoomId, session.MatchId);
            _callback = _guestNotifications;
            _service.RegisterPlayerReady(GuestSessionId, session.RoomId, session.MatchId);
            _match.StopCountdown();
            MatchManager.CompleteCountdown(_match);
            return new PlayerOpeningRoll { RoomId = session.RoomId, MatchId = session.MatchId, RoundNumber = 1 };
        }

        private PlayerTurn TurnRequest()
        {
            return new PlayerTurn
            {
                RoomId = _match.Session.RoomId,
                MatchId = _match.Session.MatchId,
                ExpectedVersion = _match.State.Version
            };
        }

        private static string ReadFault(Action operation)
        {
            return ServiceFaultCode.Read<MatchFault>(operation, fault => fault.ErrorCode);
        }

        private static Exception DeliveryError(DeliveryFailure failure)
        {
            switch (failure)
            {
                case DeliveryFailure.ConnectionLost:
                    return new CommunicationException();
                case DeliveryFailure.Timeout:
                    return new TimeoutException();
                case DeliveryFailure.Disposed:
                    return new ObjectDisposedException(nameof(GameCallbackRecorder));
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class GameCallbackRecorder : IGameCallback
        {
            public MatchPreparation Preparation { get; private set; }
            public MatchState State { get; private set; }
            public int StateAttempts { get; private set; }
            public Exception StateDeliveryError { get; set; }

            public void OnMatchPreparationUpdated(MatchPreparation preparation)
            {
                Preparation = preparation;
            }

            public void OnMatchStateUpdated(MatchState state)
            {
                StateAttempts++;
                if (StateDeliveryError != null)
                {
                    throw StateDeliveryError;
                }
                State = state;
            }
        }
    }
}
