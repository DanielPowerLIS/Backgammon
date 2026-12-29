using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchPreparationFactoryTests
    {
        [TestMethod]
        public void CreateInitial_Null_ThrowsArgumentNull()
        {
            Assert.Throws<ArgumentNullException>(
                () => MatchPreparationFactory.CreateInitial(null));
        }

        [TestMethod]
        public void CreateInitial_Valid_CopiesMatchId()
        {
            var session = new MatchSession
            {
                MatchId = "match-1",
                RoomId = "room-1"
            };

            MatchPreparation preparation = MatchPreparationFactory.CreateInitial(session);

            Assert.AreEqual("match-1", preparation.MatchId);
        }

        [TestMethod]
        public void CreateInitial_Valid_CopiesRoomId()
        {
            var session = new MatchSession
            {
                MatchId = "match-1",
                RoomId = "room-1"
            };

            MatchPreparation preparation = MatchPreparationFactory.CreateInitial(session);

            Assert.AreEqual("room-1", preparation.RoomId);
        }

        [TestMethod]
        public void CreateInitial_Valid_WaitsForPlayers()
        {
            var session = new MatchSession
            {
                MatchId = "match-1",
                RoomId = "room-1"
            };

            MatchPreparation preparation = MatchPreparationFactory.CreateInitial(session);

            Assert.AreEqual(MatchPhase.WaitingForPlayers, preparation.Phase);
        }

        [TestMethod]
        public void Copy_Null_ThrowsArgumentNull()
        {
            Assert.Throws<ArgumentNullException>(
                () => MatchPreparationFactory.Copy(null));
        }

        [TestMethod]
        public void Copy_Valid_KeepsVersion()
        {
            MatchPreparation preparation = CreatePreparation();

            MatchPreparation copy = MatchPreparationFactory.Copy(preparation);

            Assert.AreEqual(4L, copy.Version);
        }

        [TestMethod]
        public void Copy_Valid_KeepsPhase()
        {
            MatchPreparation preparation = CreatePreparation();

            MatchPreparation copy = MatchPreparationFactory.Copy(preparation);

            Assert.AreEqual(MatchPhase.OpeningRoll, copy.Phase);
        }

        [TestMethod]
        public void Copy_Valid_KeepsCountdown()
        {
            MatchPreparation preparation = CreatePreparation();

            MatchPreparation copy = MatchPreparationFactory.Copy(preparation);

            Assert.AreEqual(preparation.CountdownEndsAtUtc, copy.CountdownEndsAtUtc);
        }

        [TestMethod]
        public void Copy_RollChanged_KeepsOriginal()
        {
            MatchPreparation preparation = CreatePreparation();

            MatchPreparation copy = MatchPreparationFactory.Copy(preparation);
            copy.OpeningRoll.RoundNumber = 3;

            Assert.AreEqual(2, preparation.OpeningRoll.RoundNumber);
        }

        [TestMethod]
        public void Copy_Valid_RefreshesServerTime()
        {
            MatchPreparation preparation = CreatePreparation();

            MatchPreparation copy = MatchPreparationFactory.Copy(preparation);

            Assert.IsGreaterThan(preparation.ServerTimeUtc, copy.ServerTimeUtc);
        }

        private static MatchPreparation CreatePreparation()
        {
            var preparation = new MatchPreparation
            {
                MatchId = "match-1",
                RoomId = "room-1",
                Phase = MatchPhase.OpeningRoll,
                Version = 4,
                CountdownEndsAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                ServerTimeUtc = DateTime.MinValue
            };

            preparation.OpeningRoll.RoundNumber = 2;

            return preparation;
        }
    }
}
