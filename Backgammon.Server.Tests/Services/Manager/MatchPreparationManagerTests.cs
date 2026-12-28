using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class MatchPreparationManagerTests : LobbyTestBase
    {
        private const int FirstRound = 1;
        private const int MinimumDieValue = 1;
        private const int MaximumDieValue = 6;
        private const int NoDieValue = 0;

        private readonly IGameCallback _hostCallback = new GameCallbackStub();
        private readonly IGameCallback _guestCallback = new GameCallbackStub();
        private ActiveMatch _match;
        private MatchPlayer _host;
        private MatchPlayer _guest;

        [TestInitialize]
        public void CreateMatchInPreparation()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            MatchSession session = _match.Session;
            _host = new MatchPlayer(session.HostPlayerId, session.RoomId, session.MatchId);
            _guest = new MatchPlayer(session.GuestPlayerId, session.RoomId, session.MatchId);
        }

        // CP-061.
        [TestMethod]
        public void GetMatchPreparation_ExistingMatch_ReturnsWaitingPhase()
        {
            MatchPreparation preparation = MatchManager.GetMatchPreparation(_host);

            Assert.AreEqual(MatchPhase.WaitingForPlayers, preparation.Phase);
        }

        // CP-062.
        [TestMethod]
        public void GetMatchPreparation_UnknownMatchId_ThrowsKeyNotFoundException()
        {
            var player = new MatchPlayer(_host.PlayerId, _host.RoomId, Guid.NewGuid().ToString());

            Assert.Throws<KeyNotFoundException>(() => MatchManager.GetMatchPreparation(player));
        }

        // CP-063.
        [TestMethod]
        public void RegisterPlayerReady_OnlyHostIsReady_KeepsWaitingForPlayers()
        {
            MatchPreparation preparation = MatchManager.RegisterPlayerReady(_host, _hostCallback);

            Assert.AreEqual(MatchPhase.WaitingForPlayers, preparation.Phase);
        }

        // CP-064.
        [TestMethod]
        public void RegisterPlayerReady_BothPlayersAreReady_SetsCountdown()
        {
            MatchManager.RegisterPlayerReady(_host, _hostCallback);

            MatchPreparation preparation = MatchManager.RegisterPlayerReady(_guest, _guestCallback);

            bool hasCountdownDeadline = preparation.CountdownEndsAtUtc != DateTime.MinValue;
            Assert.AreEqual((MatchPhase.StartingCountdown, true), (preparation.Phase, hasCountdownDeadline));
        }

        // CP-065.
        [TestMethod]
        public void RegisterPlayerReady_HostWasAlreadyReady_KeepsPreparationVersion()
        {
            MatchPreparation first = MatchManager.RegisterPlayerReady(_host, _hostCallback);

            MatchPreparation repeated = MatchManager.RegisterPlayerReady(_host, _hostCallback);

            Assert.AreEqual(first.Version, repeated.Version);
        }

        // CP-066.
        [TestMethod]
        public void GetGameCallbacks_BothPlayersAreReady_ReturnsBothCallbacks()
        {
            RegisterBothPlayers();

            IGameCallback[] callbacks = MatchManager.GetGameCallbacks(_host);

            CollectionAssert.AreEquivalent(new[] { _hostCallback, _guestCallback }, callbacks);
        }

        // CP-067.
        [TestMethod]
        public void CompleteCountdown_CountdownStarted_OpensFirstRoll()
        {
            RegisterBothPlayers();

            MatchPreparation preparation = MatchManager.CompleteCountdown(_match);

            Assert.AreEqual((MatchPhase.OpeningRoll, DateTime.MinValue),
                (preparation.Phase, preparation.CountdownEndsAtUtc));
        }

        // CP-068.
        [TestMethod]
        public void RollOpeningDie_HostRollsFirst_SetsOnlyHostDie()
        {
            StartOpeningRoll();

            MatchPreparation preparation = MatchManager.RollOpeningDie(_host, FirstRound);

            MatchOpeningRollState roll = preparation.OpeningRoll;
            bool hasValidHostDie = roll.HostDieValue >= MinimumDieValue && roll.HostDieValue <= MaximumDieValue;
            Assert.AreEqual((true, NoDieValue), (hasValidHostDie, roll.GuestDieValue));
        }

        // CP-069.
        [TestMethod]
        public void RollOpeningDie_HostAlreadyRolled_ThrowsArgumentException()
        {
            StartOpeningRoll();
            MatchManager.RollOpeningDie(_host, FirstRound);

            Assert.Throws<ArgumentException>(() => MatchManager.RollOpeningDie(_host, FirstRound));
        }

        // CP-070.
        [TestMethod]
        public void RollOpeningDie_PreviousRoundTied_OpensNextRound()
        {
            StartOpeningRoll();
            const int tiedDie = 4;
            int nextRound = FirstRound + 1;
            _match.Preparation.OpeningRoll.HostDieValue = tiedDie;
            _match.Preparation.OpeningRoll.GuestDieValue = tiedDie;

            MatchPreparation preparation = MatchManager.RollOpeningDie(_host, nextRound);

            Assert.AreEqual((nextRound, NoDieValue),
                (preparation.OpeningRoll.RoundNumber, preparation.OpeningRoll.GuestDieValue));
        }

        private void RegisterBothPlayers()
        {
            MatchManager.RegisterPlayerReady(_host, _hostCallback);
            MatchManager.RegisterPlayerReady(_guest, _guestCallback);
        }

        private void StartOpeningRoll()
        {
            RegisterBothPlayers();
            MatchManager.CompleteCountdown(_match);
            _match.StopPreparationTimer();
        }

        private sealed class GameCallbackStub : IGameCallback
        {
            public void OnMatchStateUpdated(MatchState matchState)
            {
            }

            public void OnMatchPreparationUpdated(MatchPreparation preparation)
            {
            }
        }
    }
}
