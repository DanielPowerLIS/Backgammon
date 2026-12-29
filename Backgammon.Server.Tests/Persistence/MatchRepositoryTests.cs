using System;
using System.Data;
using System.Linq;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Services.Data.Match;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Persistence
{
    [TestClass]
    public sealed class MatchRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(0, 100)]
        [DataRow(38, 138)]
        public void SaveWinner_RegisteredWinner_ReturnsPotPlusVictoryBonus(int pot, int expected)
        {
            var context = CreateContext();
            var repository = new MatchRepository(() => context);
            CompletedMatch match = CreateMatch();
            match.SharedPot = pot;

            Assert.AreEqual(expected, repository.SaveWinner(match));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void SaveWinner_RegisteredWinner_StoresResultWithCorrectAccountAndDates()
        {
            var context = CreateContext();
            var repository = new MatchRepository(() => context);
            CompletedMatch match = CreateMatch();

            repository.SaveWinner(match);

            Match result = context.Matches.Single();
            Assert.AreEqual((match.MatchId, 11, 138, match.StartedAtUtc, match.EndedAtUtc),
                (result.MatchId, result.WinnerPlayer, result.WinnerPoints, result.StartTime, result.EndTime));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void SaveWinner_RegisteredWinner_UpdatesPointsAndWins()
        {
            var context = CreateContext();
            var repository = new MatchRepository(() => context);

            repository.SaveWinner(CreateMatch());

            Profile profile = context.Accounts.First().Profile;
            Assert.AreEqual((158, 4), (profile.Points, profile.Wins));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void SaveWinner_NewResult_CommitsOneWrite()
        {
            var context = CreateContext();
            var repository = new MatchRepository(() => context);

            repository.SaveWinner(CreateMatch());

            Assert.AreEqual((1, 1, 1, 1),
                (context.Saves, context.Commits, context.TransactionDisposals, context.Disposals));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(0)]
        [DataRow(-1)]
        public void SaveWinner_GuestWinner_ReturnsZeroWithoutOpeningContext(int profileId)
        {
            int openings = 0;
            InMemoryDataContext OpenContext()
            {
                openings++;
                return new InMemoryDataContext();
            }
            var repository = new MatchRepository(OpenContext);
            CompletedMatch match = CreateMatch();
            match.WinnerProfileId = profileId;

            int result = repository.SaveWinner(match);

            Assert.AreEqual((0, 0), (result, openings));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void SaveWinner_AlreadySaved_ReturnsRecordedPointsWithoutWritingAgain()
        {
            var context = CreateContext();
            var repository = new MatchRepository(() => context);
            CompletedMatch match = CreateMatch();
            context.Matches.Add(new Match { MatchId = match.MatchId, WinnerPoints = 115 });

            int points = repository.SaveWinner(match);

            Profile profile = context.Accounts.First().Profile;
            Assert.AreEqual((115, 1, 0, 20, 3),
                (points, context.Matches.Count(), context.Saves, profile.Points, profile.Wins));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveWinner_NullMatch_Throws()
        {
            var repository = new MatchRepository(() => new InMemoryDataContext());

            Assert.ThrowsExactly<ArgumentNullException>(() => repository.SaveWinner(null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveWinner_MissingWinner_Throws()
        {
            var repository = new MatchRepository(() => new InMemoryDataContext());

            Assert.ThrowsExactly<InvalidOperationException>(() => repository.SaveWinner(CreateMatch()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveWinner_PotAndBonusOverflow_Throws()
        {
            var repository = new MatchRepository(() => CreateContext());
            CompletedMatch match = CreateMatch();
            match.SharedPot = int.MaxValue;

            Assert.ThrowsExactly<OverflowException>(() => repository.SaveWinner(match));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(int.MaxValue, 3)]
        [DataRow(20, int.MaxValue)]
        public void SaveWinner_UpdatedStatisticsOverflow_Throws(int points, int wins)
        {
            var context = CreateContext();
            Profile profile = context.Accounts.First().Profile;
            profile.Points = points;
            profile.Wins = wins;
            var repository = new MatchRepository(() => context);

            Assert.ThrowsExactly<OverflowException>(() => repository.SaveWinner(CreateMatch()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveWinner_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Result write failed.");
            var repository = new MatchRepository(() => context);

            Assert.ThrowsExactly<DataException>(() => repository.SaveWinner(CreateMatch()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SaveWinner_WriteFails_DoesNotCommit()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Result write failed.");
            var repository = new MatchRepository(() => context);

            try
            {
                repository.SaveWinner(CreateMatch());
            }
            catch (DataException)
            {
            }

            Assert.AreEqual((1, 0, 1, 1),
                (context.Saves, context.Commits, context.TransactionDisposals, context.Disposals));
        }

        private static CompletedMatch CreateMatch()
        {
            return new CompletedMatch
            {
                MatchId = Guid.Parse("ca49fdb9-9141-4dfa-87bd-1409edb4e609"),
                WinnerProfileId = 101,
                StartedAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                EndedAtUtc = new DateTime(2026, 1, 1, 12, 15, 0, DateTimeKind.Utc),
                SharedPot = 38
            };
        }

        private static InMemoryDataContext CreateContext()
        {
            var context = new InMemoryDataContext();
            var profile = new Profile { IdProfilePK = 101, Points = 20, Wins = 3 };
            context.Accounts.Add(new Account { IdAccountPK = 11, IdProfileFK = 101, Profile = profile });
            return context;
        }
    }
}
