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
    public sealed class GameServiceTimerFlowTests : LobbyTestBase
    {
        [TestMethod]
        [TestCategory("Normal")]
        public void CountdownElapsed_OpensDiceRoundAndPublishesPreparationToBothPlayers()
        {
            BeginCountdown();

            _service.HandleCountdownElapsed(_match);

            Assert.AreEqual((MatchPhase.OpeningRoll, MatchPhase.OpeningRoll, MatchPhase.OpeningRoll, true),
                (_match.Preparation.Phase, _host.Preparation.Phase, _guest.Preparation.Phase, _match.CountdownTimer == null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CountdownElapsed_MatchAlreadyRemoved_DoesNotNotifyPlayers()
        {
            BeginCountdown();
            MatchManager.RemoveMatch(_match.Session.RoomId);
            int updates = _guest.PreparationUpdates;

            _service.HandleCountdownElapsed(_match);

            Assert.AreEqual((updates, MatchPhase.StartingCountdown),
                (_guest.PreparationUpdates, _match.Preparation.Phase));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CountdownElapsed_HostDeliveryFails_StillNotifiesGuestAndClearsTimer()
        {
            BeginCountdown();
            _host.PreparationError = new CommunicationException("Host callback disconnected.");

            _service.HandleCountdownElapsed(_match);

            Assert.AreEqual((MatchPhase.OpeningRoll, true),
                (_guest.Preparation.Phase, _match.CountdownTimer == null));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(6, 2, true)]
        [DataRow(2, 6, false)]
        public void RollOpeningDie_BothPlayersRollDifferentValues_NotifiesBothOfFirstTurn(int hostDie, int guestDie, bool hostStarts)
        {
            BeginCountdown();
            _service.HandleCountdownElapsed(_match);
            var roll = OpeningRoll();
            _die = hostDie;
            _service.RollOpeningDie(TestRoom.Host.Session.SessionId, roll);
            _die = guestDie;

            MatchPreparation result = _service.RollOpeningDie(TestRoom.Guest.Session.SessionId, roll);

            int starter = hostStarts ? _match.Session.HostPlayerId : _match.Session.GuestPlayerId;
            Assert.AreEqual((MatchPhase.WaitingForRoll, starter, starter, true),
                (result.Phase, _host.State.Turn.CurrentPlayerId, _guest.State.Turn.CurrentPlayerId, _match.TurnTimer != null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void RollOpeningDie_Tie_PublishesPreparationWithoutStartingTurn()
        {
            BeginCountdown();
            _service.HandleCountdownElapsed(_match);
            var roll = OpeningRoll();
            _die = 4;
            _service.RollOpeningDie(TestRoom.Host.Session.SessionId, roll);

            MatchPreparation result = _service.RollOpeningDie(TestRoom.Guest.Session.SessionId, roll);

            Assert.AreEqual((MatchPhase.OpeningRoll, 4, 4, 0, 0, true),
                (result.Phase, _guest.Preparation.OpeningRoll.HostDieValue, _guest.Preparation.OpeningRoll.GuestDieValue,
                    _host.StateUpdates, _guest.StateUpdates, _match.TurnTimer == null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void TurnTimeElapsed_ClockStillRunning_RearmsTimerAndPublishesCurrentTurn()
        {
            StartHostTurn();
            _now = TimeSpan.FromSeconds(5);

            _service.HandleTurnTimeElapsed(_match);

            Assert.AreEqual((MatchPhase.WaitingForRoll, MatchPhase.WaitingForRoll, true),
                (_host.State.Phase, _guest.State.Phase, _match.TurnTimer != null));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void TurnTimeElapsed_DeadlineReached_PublishesWinnerAndStopsTimer()
        {
            StartHostTurn();
            _now = TimeSpan.FromSeconds(20);

            _service.HandleTurnTimeElapsed(_match);

            Assert.AreEqual((MatchEndReason.TimeExpired, _match.Session.GuestPlayerId, _match.Session.GuestPlayerId, true),
                (_guest.State.Result.Reason, _host.State.Result.WinnerPlayerId, _guest.State.Result.WinnerPlayerId,
                    _match.TurnTimer == null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void TurnTimeElapsed_MatchAlreadyRemoved_DoesNotNotifyPlayers()
        {
            StartHostTurn();
            MatchManager.RemoveMatch(_match.Session.RoomId);

            _service.HandleTurnTimeElapsed(_match);

            Assert.AreEqual((0, 0), (_host.StateUpdates, _guest.StateUpdates));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void TurnTimeElapsed_HostCallbackTimesOut_StillPublishesResultToGuest()
        {
            StartHostTurn();
            _host.StateError = new TimeoutException("Host stopped responding.");
            _now = TimeSpan.FromSeconds(20);

            _service.HandleTurnTimeElapsed(_match);

            Assert.AreEqual((1, MatchEndReason.TimeExpired, _match.Session.GuestPlayerId),
                (_host.StateUpdates, _guest.State.Result.Reason, _guest.State.Result.WinnerPlayerId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetMatchState_PreparationTimedOut_ReturnsSpecificFaultToParticipant()
        {
            _match.PreparationDeadlineUtc = DateTime.UtcNow.AddSeconds(-1);
            LobbyManager.CloseRoomIfPreparationExpired(_match);

            string error = ReadFault(() => _service.GetMatchState(
                TestRoom.Host.Session.SessionId, _match.Session.RoomId, _match.Session.MatchId));

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, error);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetMatchState_UnknownMatchId_ReturnsMatchUnavailable()
        {
            string unknownId = Guid.NewGuid().ToString();

            string error = ReadFault(() => _service.GetMatchState(
                TestRoom.Host.Session.SessionId, _match.Session.RoomId, unknownId));

            Assert.AreEqual(ErrorCodes.MatchUnavailable, error);
        }

        private readonly GameObserver _host = new GameObserver();
        private readonly GameObserver _guest = new GameObserver();
        private GameService _service;
        private ActiveMatch _match;
        private TimeSpan _now;
        private int _die;

        [TestInitialize]
        public void CreateMatch()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1), CreateClock);
            _match.HostCallback = _host;
            _match.GuestCallback = _guest;
            _service = new GameService(() => _host, ReadDie);
        }

        private void BeginCountdown()
        {
            _match.Preparation.Phase = MatchPhase.StartingCountdown;
            _match.Preparation.CountdownEndsAtUtc = DateTime.UtcNow.AddMinutes(1);
            var host = new MatchPlayer(_match.Session.HostPlayerId, _match.Session.RoomId, _match.Session.MatchId);
            MatchManager.StartCountdown(host, IgnoreTimer);
        }

        private void StartHostTurn()
        {
            _match.State.Phase = MatchPhase.WaitingForRoll;
            _match.State.Turn.CurrentPlayerId = _match.Session.HostPlayerId;
            _match.State.Clock.HostRemainingTime = TimeSpan.FromSeconds(10);
            _match.Clock.StartTurn(isHostTurn: true);
        }

        private PlayerOpeningRoll OpeningRoll()
        {
            return new PlayerOpeningRoll
            {
                RoomId = _match.Session.RoomId,
                MatchId = _match.Session.MatchId,
                RoundNumber = 1
            };
        }

        private MatchClock CreateClock(MatchClockState clock) => new MatchClock(clock, () => _now);

        private int ReadDie() => _die;

        private static void IgnoreTimer(object state)
        {
        }

        private static string ReadFault(Action operation)
        {
            return ServiceFaultCode.Read<MatchFault>(operation, fault => fault.ErrorCode);
        }

        private sealed class GameObserver : IGameCallback
        {
            public MatchPreparation Preparation { get; private set; }
            public MatchState State { get; private set; }
            public int PreparationUpdates { get; private set; }
            public int StateUpdates { get; private set; }
            public Exception PreparationError { get; set; }
            public Exception StateError { get; set; }

            public void OnMatchPreparationUpdated(MatchPreparation preparation)
            {
                PreparationUpdates++;
                if (PreparationError != null)
                {
                    throw PreparationError;
                }

                Preparation = preparation;
            }

            public void OnMatchStateUpdated(MatchState state)
            {
                StateUpdates++;
                if (StateError != null)
                {
                    throw StateError;
                }

                State = state;
            }
        }
    }
}
