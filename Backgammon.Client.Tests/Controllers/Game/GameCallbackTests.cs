using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Game;
using Backgammon.Client.GameReference;
using Backgammon.Client.MatchReference;

namespace Backgammon.Client.Tests.Controllers.Game
{
    [TestClass]
    public sealed class GameCallbackTests
    {
        private const string RoomId = "ABC123";
        private const string MatchId = "match-current";
        private const long OriginalVersion = 5;

        private GameController _controller;
        private GameCallback _callback;

        [TestInitialize]
        public void CreateController()
        {
            var session = new MatchSession { RoomId = RoomId, MatchId = MatchId };
            _callback = new GameCallback();
            _controller = new GameController(session, _callback, CreateUnopenedClient);
        }

        [TestCleanup]
        public void CloseController()
        {
            _controller?.CloseConnection();
        }

        [TestMethod]
        [DataRow(RoomId, MatchId, 6L, true)]
        [DataRow(RoomId, MatchId, 5L, false)]
        [DataRow(RoomId, MatchId, 4L, false)]
        [DataRow("XYZ123", MatchId, 6L, false)]
        [DataRow(RoomId, "match-other", 6L, false)]
        public void StateCallback_PublishesOnlyNewerStateForCurrentMatch(string room, string match, long version, bool applied)
        {
            var original = new MatchState { RoomId = RoomId, MatchId = MatchId, Version = OriginalVersion };
            var update = new MatchState { RoomId = room, MatchId = match, Version = version };
            _callback.OnMatchStateUpdated(original);
            int notifications = 0;
            _controller.MatchStateUpdated += () => notifications++;

            _callback.OnMatchStateUpdated(update);

            Assert.AreEqual((applied ? update : original, applied ? 1 : 0), (_controller.CurrentState, notifications));
        }

        [TestMethod]
        [DataRow(RoomId, MatchId, 6L, true)]
        [DataRow(RoomId, MatchId, 5L, false)]
        [DataRow(RoomId, MatchId, 4L, false)]
        [DataRow("XYZ123", MatchId, 6L, false)]
        [DataRow(RoomId, "match-other", 6L, false)]
        public void PreparationCallback_PublishesOnlyNewerPreparationForCurrentMatch(
            string room, string match, long version, bool applied)
        {
            var original = new MatchPreparation { RoomId = RoomId, MatchId = MatchId, Version = OriginalVersion };
            var update = new MatchPreparation { RoomId = room, MatchId = match, Version = version };
            _callback.OnMatchPreparationUpdated(original);
            int notifications = 0;
            _controller.MatchPreparationUpdated += () => notifications++;

            _callback.OnMatchPreparationUpdated(update);

            Assert.AreEqual((applied ? update : original, applied ? 1 : 0), (_controller.CurrentPreparation, notifications));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Callback_NullPayload_DoesNotNotifyView(bool preparation)
        {
            int notifications = 0;
            _controller.MatchStateUpdated += () => notifications++;
            _controller.MatchPreparationUpdated += () => notifications++;

            if (preparation)
            {
                _callback.OnMatchPreparationUpdated(null);
            }
            else
            {
                _callback.OnMatchStateUpdated(null);
            }

            Assert.AreEqual(0, notifications);
        }

        [TestMethod]
        public void CloseConnection_DetachesBothCallbackHandlers()
        {
            int notifications = 0;
            _controller.MatchStateUpdated += () => notifications++;
            _controller.MatchPreparationUpdated += () => notifications++;

            _controller.CloseConnection();
            _callback.OnMatchStateUpdated(new MatchState { RoomId = RoomId, MatchId = MatchId, Version = OriginalVersion });
            _callback.OnMatchPreparationUpdated(
                new MatchPreparation { RoomId = RoomId, MatchId = MatchId, Version = OriginalVersion });

            Assert.AreEqual(0, notifications);
        }

        private static GameClient CreateUnopenedClient(InstanceContext callbackContext)
        {
            return new GameClient(callbackContext, new NetTcpBinding(),
                new EndpointAddress("net.tcp://localhost:8000/game"));
        }
    }
}
