using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Leaderboard;
using Backgammon.Client.LeaderboardReference;
using Backgammon.Client.Tests.Communication;

namespace Backgammon.Client.Tests.Controllers.Leaderboard
{
    [TestClass]
    public sealed class LeaderboardControllerFlowTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetLeaderboardAsync_WithStandings_PreservesServerOrder()
        {
            var first = new PlayerStanding();
            var second = new PlayerStanding();
            var service = new RecordingSessionServices { Response = new[] { first, second } };
            var channel = new RecordingChannel();
            var controller = new LeaderboardController(new LeaderboardClient(() => (service, channel)));

            PlayerStanding[] result = await controller.GetLeaderboardAsync();

            Assert.AreSequenceEqual(new[] { first, second }, result);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetLeaderboardAsync_NoStandings_ReturnsEmptyList()
        {
            var service = new RecordingSessionServices { Response = Array.Empty<PlayerStanding>() };
            var channel = new RecordingChannel();
            var controller = new LeaderboardController(new LeaderboardClient(() => (service, channel)));

            Assert.IsEmpty(await controller.GetLeaderboardAsync());
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetLeaderboardAsync_ServiceUnavailable_PropagatesFault()
        {
            var service = new RecordingSessionServices { OperationError = new FaultException("Ranking unavailable.") };
            var channel = new RecordingChannel();
            var controller = new LeaderboardController(new LeaderboardClient(() => (service, channel)));

            await Assert.ThrowsExactlyAsync<FaultException>(controller.GetLeaderboardAsync);
        }
    }
}
