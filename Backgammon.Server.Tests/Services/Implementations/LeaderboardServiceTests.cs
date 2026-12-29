using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class LeaderboardServiceTests
    {
        [TestMethod]
        public void GetLeaderboard_WhenNoProfilesExist_ReturnsEmptyStandings()
        {
            LeaderboardService service = ServiceWithProfiles();

            PlayerStanding[] standings = service.GetLeaderboard();

            Assert.AreEqual(0, standings.Length);
        }

        [TestMethod]
        public void GetLeaderboard_OfPlayersWithDifferentWins_OrdersByWinsDescending()
        {
            LeaderboardService service = ServiceWithProfiles(
                Profile("Rosa", wins: 3, points: 900), Profile("Luis", wins: 1, points: 300),
                Profile("Alex", wins: 7, points: 400));

            string[] names = service.GetLeaderboard().Select(entry => entry.Username).ToArray();

            CollectionAssert.AreEqual(new[] { "Alex", "Rosa", "Luis" }, names);
        }

        [TestMethod]
        public void GetLeaderboard_WithTiedWins_RetainsRepositoryOrderWithinTie()
        {
            LeaderboardService service = ServiceWithProfiles(
                Profile("Rosa", wins: 3, points: 600), Profile("Alex", wins: 3, points: 900),
                Profile("Luis", wins: 4, points: 300));

            string[] names = service.GetLeaderboard().Select(entry => entry.Username).ToArray();

            CollectionAssert.AreEqual(new[] { "Luis", "Rosa", "Alex" }, names);
        }

        [TestMethod]
        public void GetLeaderboard_ProjectsUsernameWinsPointsAndAvatar()
        {
            LeaderboardService service = ServiceWithProfiles(Profile("Rosa", wins: 3, points: 600, avatarId: 12));

            PlayerStanding entry = service.GetLeaderboard().Single();

            Assert.AreEqual(("Rosa", 3, 600, 12), (entry.Username, entry.Wins, entry.Points, entry.AvatarId));
        }

        [TestMethod]
        public void GetLeaderboard_IncludesPlayerWhoHasNotWonAnyMatches()
        {
            LeaderboardService service = ServiceWithProfiles(
                Profile("Rosa", wins: 0, points: 0), Profile("Alex", wins: 1, points: 25));

            PlayerStanding entry = service.GetLeaderboard().Single(standing => standing.Username == "Rosa");

            Assert.AreEqual((0, 0), (entry.Wins, entry.Points));
        }

        [TestMethod]
        public void GetLeaderboard_AfterNewResult_ReadsUpdatedStandings()
        {
            var profiles = new List<Profile> { Profile("Rosa", wins: 0, points: 0) };
            var service = new LeaderboardService(() => Task.FromResult(profiles));
            PlayerStanding previous = service.GetLeaderboard().Single();
            profiles[0].Wins = 1;
            profiles[0].Points = 25;

            PlayerStanding current = service.GetLeaderboard().Single();

            Assert.AreEqual((0, 1, 25), (previous.Wins, current.Wins, current.Points));
        }

        [TestMethod]
        public void GetLeaderboard_WhenPersistenceFails_ReturnsServiceUnavailableFault()
        {
            var error = new EntityException("Profile storage is unavailable.");
            var service = new LeaderboardService(() => Task.FromException<List<Profile>>(error));

            string code = ServiceFaultCode.Read<LeaderboardFault>(() => service.GetLeaderboard(), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        public void GetLeaderboard_WithTwoDigitWinCount_SortsNumerically()
        {
            LeaderboardService service = ServiceWithProfiles(Profile("Rosa", 9, 0), Profile("Alex", 10, 0));

            int[] wins = service.GetLeaderboard().Select(entry => entry.Wins).ToArray();

            CollectionAssert.AreEqual(new[] { 10, 9 }, wins);
        }

        [TestMethod]
        public void GetLeaderboard_WhenSorting_KeepsAvatarAndPointsWithCorrectPlayer()
        {
            LeaderboardService service = ServiceWithProfiles(Profile("Rosa", 1, 90, 4), Profile("Alex", 2, 10, 7));

            var standings = service.GetLeaderboard().Select(entry => (entry.Username, entry.Points, entry.AvatarId)).ToArray();

            CollectionAssert.AreEqual(new[] { ("Alex", 10, 7), ("Rosa", 90, 4) }, standings);
        }

        [TestMethod]
        public void GetLeaderboard_WithMultipleProfiles_ReadsRepositoryOncePerRequest()
        {
            int reads = 0;
            Task<List<Profile>> Read()
            {
                reads++;
                return Task.FromResult(new List<Profile> { Profile("Rosa", 1, 10), Profile("Alex", 2, 20) });
            }
            var service = new LeaderboardService(Read);

            PlayerStanding[] standings = service.GetLeaderboard();

            Assert.AreEqual((1, 2), (reads, standings.Length));
        }

        private static Profile Profile(string name, int wins, int points, int avatarId = 1)
        {
            return new Profile { Username = name, Wins = wins, Points = points, IdAvatarFK = avatarId };
        }

        private static LeaderboardService ServiceWithProfiles(params Profile[] profiles)
        {
            var records = profiles.ToList();
            return new LeaderboardService(() => Task.FromResult(records));
        }
    }
}
