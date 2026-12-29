using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.GameReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class GameClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetMatchStateAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchState();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.GetMatchStateAsync("session-1", "room-1", "match-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.GetMatchStateAsync), "session-1", "room-1", "match-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetMatchPreparationAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchPreparation();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.GetMatchPreparationAsync("session-1", "room-1", "match-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.GetMatchPreparationAsync), "session-1", "room-1", "match-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RegisterPlayerReadyAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchPreparation();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.RegisterPlayerReadyAsync("session-1", "room-1", "match-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.RegisterPlayerReadyAsync), "session-1", "room-1", "match-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RollOpeningDieAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var payload = new PlayerOpeningRoll();
            var reply = new MatchPreparation();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.RollOpeningDieAsync("session-1", payload);

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.RollOpeningDieAsync), "session-1", payload, reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RollDiceAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var payload = new PlayerTurn();
            var reply = new MatchState();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.RollDiceAsync("session-1", payload);

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.RollDiceAsync), "session-1", payload, reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task MoveCheckerAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var payload = new PlayerCheckerMove();
            var reply = new MatchState();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.MoveCheckerAsync("session-1", payload);

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.MoveCheckerAsync), "session-1", payload, reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UndoCheckerMoveAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var payload = new PlayerTurn();
            var reply = new MatchState();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.UndoCheckerMoveAsync("session-1", payload);

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.UndoCheckerMoveAsync), "session-1", payload, reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ConfirmTurnAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var payload = new PlayerTurn();
            var reply = new MatchState();
            var service = new RecordingGameService { Response = reply };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            var result = await client.ConfirmTurnAsync("session-1", payload);

            Assert.AreSequenceEqual(
                new object[] { nameof(GameClient.ConfirmTurnAsync), "session-1", payload, reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Constructor_MissingCallback_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => new GameClient((InstanceContext)null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetMatchStateAsync_RepeatedCalls_KeepDuplexChannelOpen()
        {
            var service = new RecordingGameService { Response = new MatchState() };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            await client.GetMatchStateAsync("session-1", "room-1", "match-1");
            await client.GetMatchStateAsync("session-1", "room-1", "match-1");

            Assert.AreEqual((CommunicationState.Opened, 0, 0), (channel.State, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RollDiceAsync_ApplicationFault_KeepsHealthyChannelOpen()
        {
            var service = new RecordingGameService { OperationError = new FaultException("Stale turn.") };
            var channel = new RecordingChannel();
            var client = new GameClient(service, channel);

            try
            {
                await client.RollDiceAsync("session-1", new PlayerTurn());
            }
            catch (FaultException)
            {
            }

            Assert.AreEqual((CommunicationState.Opened, 0), (channel.State, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task MoveCheckerAsync_FaultedChannel_AbortsBeforeReturningError()
        {
            var failure = new CommunicationException("Connection dropped.");
            var service = new RecordingGameService { OperationError = failure };
            var channel = new RecordingChannel { State = CommunicationState.Faulted };
            var client = new GameClient(service, channel);
            CommunicationException reportedError = null;

            try
            {
                await client.MoveCheckerAsync("session-1", new PlayerCheckerMove());
            }
            catch (CommunicationException error)
            {
                reportedError = error;
            }

            Assert.AreEqual((failure, CommunicationState.Closed, 1),
                (reportedError, channel.State, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Close_HealthyChannel_ClosesWithoutAborting()
        {
            var channel = new RecordingChannel();
            var client = new GameClient(new RecordingGameService(), channel);

            client.Close();

            Assert.AreEqual((CommunicationState.Closed, 1, 0),
                (channel.State, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void Close_FaultedChannel_AbortsWithoutClosingGracefully()
        {
            var channel = new RecordingChannel { State = CommunicationState.Faulted };
            var client = new GameClient(new RecordingGameService(), channel);

            client.Close();

            Assert.AreEqual((CommunicationState.Closed, 0, 1),
                (channel.State, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Close_GracefulCloseTimesOut_AbortsAndPropagatesError()
        {
            var failure = new TimeoutException("Channel close timed out.");
            var channel = new RecordingChannel { CloseError = failure };
            var client = new GameClient(new RecordingGameService(), channel);
            TimeoutException reportedError = null;

            try
            {
                client.Close();
            }
            catch (TimeoutException error)
            {
                reportedError = error;
            }

            Assert.AreEqual((failure, CommunicationState.Closed, 1),
                (reportedError, channel.State, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void Abort_ChannelAlreadyClosed_DoesNotAbortAgain()
        {
            var channel = new RecordingChannel();
            var client = new GameClient(new RecordingGameService(), channel);

            client.Abort();
            client.Abort();

            Assert.AreEqual((CommunicationState.Closed, 1), (channel.State, channel.AbortCalls));
        }
    }
}
