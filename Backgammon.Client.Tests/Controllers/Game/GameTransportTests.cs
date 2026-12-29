using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Game;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.GameReference;

using SessionData = Backgammon.Client.MatchReference.MatchSession;

namespace Backgammon.Client.Tests.Controllers.Game
{
    [TestClass]
    [DoNotParallelize]
    public sealed class GameTransportTests
    {
        private const string SessionId = "game-session";
        private const string RoomId = "ABC123";
        private const string MatchId = "match-1";
        private const long CurrentVersion = 7;
        private const long ExpectedVersion = 9;
        private const int RoundNumber = 2;

        private readonly GameCallback _callback = new GameCallback();
        private readonly Transport _original = new Transport();
        private readonly Transport _replacement = new Transport();
        private readonly CheckerMove _move = new CheckerMove { SourcePointNumber = 24, DestinationPointNumber = 23 };
        private GameController _controller;
        private int _channelsCreated;

        public enum Operation
        {
            LoadState,
            LoadPreparation,
            Ready,
            OpeningRoll,
            RollDice,
            Move,
            Undo,
            Confirm
        }

        [TestInitialize]
        public void OpenMatch()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            var session = new SessionData { RoomId = RoomId, MatchId = MatchId };
            _controller = new GameController(session, _callback, CreateTransport);
            _callback.OnMatchStateUpdated(NewState(CurrentVersion));
        }

        [TestCleanup]
        public void CloseMatch()
        {
            _controller?.CloseConnection();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(Operation.LoadState)]
        [DataRow(Operation.LoadPreparation)]
        [DataRow(Operation.Ready)]
        [DataRow(Operation.OpeningRoll)]
        [DataRow(Operation.RollDice)]
        [DataRow(Operation.Move)]
        [DataRow(Operation.Undo)]
        [DataRow(Operation.Confirm)]
        public async Task Command_WithActiveSession_ForwardsArgumentsAndAppliesServiceSnapshot(Operation operation)
        {
            var expectedState = NewState(ExpectedVersion);
            var expectedPreparation = new MatchPreparation { RoomId = RoomId, MatchId = MatchId, Version = ExpectedVersion };
            _original.ReadState = () => Task.FromResult(expectedState);
            _original.Preparation = expectedPreparation;
            int notifications = 0;
            _controller.MatchStateUpdated += () => notifications++;
            _controller.MatchPreparationUpdated += () => notifications++;

            await Execute(operation);

            object snapshot = IsPreparation(operation) ? (object)_controller.CurrentPreparation : _controller.CurrentState;
            object expected = IsPreparation(operation) ? (object)expectedPreparation : expectedState;
            long detail = CommandArgument(operation);
            CheckerMove expectedMove = operation == Operation.Move ? _move : null;
            Assert.AreEqual(((operation, SessionId, RoomId, MatchId, detail, expectedMove), expected, 1),
                (_original.Requests[0], snapshot, notifications));
        }

        [TestMethod]
        [DataRow(Operation.LoadState)]
        [DataRow(Operation.LoadPreparation)]
        [DataRow(Operation.Ready)]
        [DataRow(Operation.OpeningRoll)]
        [DataRow(Operation.RollDice)]
        [DataRow(Operation.Move)]
        [DataRow(Operation.Undo)]
        [DataRow(Operation.Confirm)]
        public async Task Command_WithoutLocalSession_DoesNotSendRequest(Operation operation)
        {
            PlayerSessionContext.ClearSession();

            Exception error = await CaptureFailure(() => Execute(operation));

            Assert.AreEqual((typeof(NullReferenceException), 0), (error?.GetType(), _original.Requests.Count));
        }

        [TestMethod]
        [DataRow(Operation.LoadState)]
        [DataRow(Operation.LoadPreparation)]
        [DataRow(Operation.Ready)]
        [DataRow(Operation.OpeningRoll)]
        [DataRow(Operation.RollDice)]
        [DataRow(Operation.Move)]
        [DataRow(Operation.Undo)]
        [DataRow(Operation.Confirm)]
        public async Task Command_WhenTransportFails_PropagatesFailureAndReleasesChannel(Operation operation)
        {
            var failure = new CommunicationException("Game channel interrupted.");
            _original.Failure = failure;
            _original.FailOnCall = 1;

            Exception error = await CaptureFailure(() => Execute(operation));
            bool canCheckConnection = await _controller.CheckConnectionAsync();

            Assert.AreEqual(((Exception)failure, true, operation, Operation.LoadState),
                (error, canCheckConnection, _original.Requests[0].Operation, _original.Requests[1].Operation));
        }

        [TestMethod]
        [DataRow(1, 1, MatchPhase.Finished, false)]
        [DataRow(2, 3, MatchPhase.Finished, false)]
        [DataRow(0, 4, MatchPhase.WaitingForRoll, true)]
        public async Task Reconnect_LoadsPreparationOnlyIfMatchRemainsActive(
            int finishOnRead, int expectedCalls, MatchPhase expectedPhase, bool expectPreparation)
        {
            int reads = 0;
            Task<MatchState> Read()
            {
                reads++;
                MatchPhase phase = reads == finishOnRead ? MatchPhase.Finished : MatchPhase.WaitingForRoll;
                return Task.FromResult(NewState(ExpectedVersion + reads, phase));
            }
            _replacement.ReadState = Read;
            int preparationUpdates = 0;
            _controller.MatchPreparationUpdated += () => preparationUpdates++;

            await _controller.ReconnectAsync();

            Assert.AreEqual((expectedCalls, expectedPhase, expectPreparation ? 1 : 0, 1, 0),
                (_replacement.Requests.Count, _controller.CurrentState.Phase, preparationUpdates,
                    _original.AbortCount, _replacement.AbortCount));
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        public async Task Reconnect_FailureAtAnyStage_AbortsReplacementAndKeepsCurrentChannel(int failingCall)
        {
            var failure = new TimeoutException("Reconnect did not finish.");
            _replacement.Failure = failure;
            _replacement.FailOnCall = failingCall;

            Exception error = await CaptureFailure(_controller.ReconnectAsync);
            bool canCheckOriginal = await _controller.CheckConnectionAsync();

            Assert.AreEqual(((Exception)failure, 0, 1, failingCall, 1, true),
                (error, _original.AbortCount, _replacement.AbortCount, _replacement.Requests.Count,
                    _original.Requests.Count, canCheckOriginal));
        }

        [TestMethod]
        public async Task Reconnect_AfterChannelReplacement_SendsNextTurnCommandToReplacement()
        {
            await _controller.ReconnectAsync();

            await _controller.UndoCheckerMoveAsync(ExpectedVersion);

            Assert.AreEqual((0, Operation.Undo, ExpectedVersion),
                (_original.Requests.Count, _replacement.Requests[4].Operation, _replacement.Requests[4].Detail));
        }

        [TestMethod]
        public async Task Reconnect_AfterClosing_RejectsWithoutCreatingAnotherChannel()
        {
            _controller.CloseConnection();

            Exception error = await CaptureFailure(_controller.ReconnectAsync);

            Assert.AreEqual((typeof(InvalidOperationException), 1, 1),
                (error?.GetType(), _channelsCreated, _original.CloseCount));
        }

        [TestMethod]
        public async Task CheckConnection_WhenCommandOwnsChannel_DoesNotQueueAnotherRequest()
        {
            var pending = new TaskCompletionSource<MatchState>(TaskCreationOptions.RunContinuationsAsynchronously);
            _original.ReadState = () => pending.Task;
            Task loading = _controller.LoadMatchStateAsync();

            bool busyCheck = await _controller.CheckConnectionAsync();
            pending.SetResult(NewState(ExpectedVersion));
            await loading;

            Assert.AreEqual((false, 1), (busyCheck, _original.Requests.Count));
        }

        [TestMethod]
        public async Task MoveChecker_NullMove_RejectsWithoutSendingAndLeavesChannelAvailable()
        {
            Exception error = await CaptureFailure(() => _controller.MoveCheckerAsync(null, ExpectedVersion));

            bool available = await _controller.CheckConnectionAsync();

            Assert.AreEqual((typeof(ArgumentNullException), true, Operation.LoadState),
                (error?.GetType(), available, _original.Requests[0].Operation));
        }

        [TestMethod]
        public async Task LoadState_LateReplyAfterNewerCallback_DoesNotOverwriteBoard()
        {
            var pending = new TaskCompletionSource<MatchState>(TaskCreationOptions.RunContinuationsAsynchronously);
            _original.ReadState = () => pending.Task;
            Task loading = _controller.LoadMatchStateAsync();
            MatchState latest = NewState(ExpectedVersion + 1);

            _callback.OnMatchStateUpdated(latest);
            pending.SetResult(NewState(ExpectedVersion));
            await loading;

            Assert.AreSame(latest, _controller.CurrentState);
        }

        private IGameClient CreateTransport(InstanceContext context)
        {
            return _channelsCreated++ == 0 ? _original : _replacement;
        }

        private Task Execute(Operation operation)
        {
            switch (operation)
            {
                case Operation.LoadState: return _controller.LoadMatchStateAsync();
                case Operation.LoadPreparation: return _controller.LoadMatchPreparationAsync();
                case Operation.Ready: return _controller.RegisterPlayerReadyAsync();
                case Operation.OpeningRoll: return _controller.RollOpeningDieAsync(RoundNumber);
                case Operation.RollDice: return _controller.RollDiceAsync();
                case Operation.Move: return _controller.MoveCheckerAsync(_move, ExpectedVersion);
                case Operation.Undo: return _controller.UndoCheckerMoveAsync(ExpectedVersion);
                case Operation.Confirm: return _controller.ConfirmTurnAsync(ExpectedVersion);
                default: throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

        private static bool IsPreparation(Operation operation)
        {
            return operation == Operation.LoadPreparation || operation == Operation.Ready || operation == Operation.OpeningRoll;
        }

        private static long CommandArgument(Operation operation)
        {
            switch (operation)
            {
                case Operation.OpeningRoll: return RoundNumber;
                case Operation.RollDice: return CurrentVersion;
                case Operation.Move:
                case Operation.Undo:
                case Operation.Confirm: return ExpectedVersion;
                default: return 0;
            }
        }

        private static async Task<Exception> CaptureFailure(Func<Task> command)
        {
            try
            {
                await command();
                return null;
            }
            catch (Exception error) when (error is CommunicationException || error is TimeoutException ||
                error is InvalidOperationException || error is ArgumentNullException || error is NullReferenceException)
            {
                return error;
            }
        }

        private static MatchState NewState(long version, MatchPhase phase = MatchPhase.WaitingForRoll)
        {
            return new MatchState { RoomId = RoomId, MatchId = MatchId, Version = version, Phase = phase };
        }

        private sealed class Transport : IGameClient
        {
            public List<(Operation Operation, string Session, string Room, string Match, long Detail, CheckerMove Move)> Requests
                { get; } = new List<(Operation, string, string, string, long, CheckerMove)>();
            public Func<Task<MatchState>> ReadState { get; set; } = () => Task.FromResult(NewState(ExpectedVersion));
            public MatchPreparation Preparation { get; set; } = new MatchPreparation
            {
                RoomId = RoomId, MatchId = MatchId, Version = ExpectedVersion
            };
            public Exception Failure { get; set; }
            public int FailOnCall { get; set; }
            public int CloseCount { get; private set; }
            public int AbortCount { get; private set; }

            public Task<MatchState> GetMatchStateAsync(string sessionId, string roomId, string matchId)
            {
                return SendState(Operation.LoadState, sessionId, roomId, matchId);
            }

            public Task<MatchPreparation> GetMatchPreparationAsync(string sessionId, string roomId, string matchId)
            {
                return SendPreparation(Operation.LoadPreparation, sessionId, roomId, matchId);
            }

            public Task<MatchPreparation> RegisterPlayerReadyAsync(string sessionId, string roomId, string matchId)
            {
                return SendPreparation(Operation.Ready, sessionId, roomId, matchId);
            }

            public Task<MatchPreparation> RollOpeningDieAsync(string sessionId, PlayerOpeningRoll roll)
            {
                return SendPreparation(Operation.OpeningRoll, sessionId, roll.RoomId, roll.MatchId, roll.RoundNumber);
            }

            public Task<MatchState> RollDiceAsync(string sessionId, PlayerTurn turn)
            {
                return SendState(Operation.RollDice, sessionId, turn.RoomId, turn.MatchId, turn.ExpectedVersion);
            }

            public Task<MatchState> MoveCheckerAsync(string sessionId, PlayerCheckerMove move)
            {
                return SendState(Operation.Move, sessionId, move.RoomId, move.MatchId, move.ExpectedVersion, move.Move);
            }

            public Task<MatchState> UndoCheckerMoveAsync(string sessionId, PlayerTurn turn)
            {
                return SendState(Operation.Undo, sessionId, turn.RoomId, turn.MatchId, turn.ExpectedVersion);
            }

            public Task<MatchState> ConfirmTurnAsync(string sessionId, PlayerTurn turn)
            {
                return SendState(Operation.Confirm, sessionId, turn.RoomId, turn.MatchId, turn.ExpectedVersion);
            }

            public void Close() => CloseCount++;

            public void Abort() => AbortCount++;

            private Task<MatchState> SendState(Operation operation, string session, string room, string match,
                long detail = 0, CheckerMove move = null)
            {
                Requests.Add((operation, session, room, match, detail, move));
                return Requests.Count == FailOnCall ? Task.FromException<MatchState>(Failure) : ReadState();
            }

            private Task<MatchPreparation> SendPreparation(Operation operation, string session, string room, string match,
                long detail = 0)
            {
                Requests.Add((operation, session, room, match, detail, null));
                return Requests.Count == FailOnCall ? Task.FromException<MatchPreparation>(Failure) : Task.FromResult(Preparation);
            }
        }
    }
}
