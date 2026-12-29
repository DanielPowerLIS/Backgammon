using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.GameReference;

using MatchServiceSession = Backgammon.Client.MatchReference.MatchSession;

namespace Backgammon.Client.Controllers.Game
{
    internal class GameController
    {
        private IGameClient _gameClient;
        private readonly Func<InstanceContext, IGameClient> _createClient;
        private readonly SemaphoreSlim _channelGate = new SemaphoreSlim(1, 1);
        private readonly GameCallback _gameCallback;

        private readonly string _roomId;
        private readonly string _matchId;
        private readonly Entrance _queue;
        private MatchPreparation _currentPreparation;
        private MatchState _currentState;
        private bool _isClosed;

        public GameController(MatchServiceSession matchSession)
            : this(matchSession, new GameCallback(), CreateGameClient)
        {
        }

        internal GameController(MatchServiceSession matchSession, GameCallback callback,
            Func<InstanceContext, IGameClient> createClient)
        {
            if (matchSession == null)
            {
                throw new ArgumentNullException(nameof(matchSession));
            }

            if (string.IsNullOrWhiteSpace(matchSession.RoomId) || string.IsNullOrWhiteSpace(matchSession.MatchId))
            {
                throw new ArgumentException("Room and match identifiers are required.", nameof(matchSession));
            }

            _roomId = matchSession.RoomId;
            _matchId = matchSession.MatchId;
            _queue = new Entrance();

            _currentPreparation = null;

            _gameCallback = callback;
            _createClient = createClient;
            _gameCallback.MatchStateUpdated += ApplyMatchState;
            _gameCallback.MatchPreparationUpdated += ApplyMatchPreparation;

            var callbackContext = new InstanceContext(_gameCallback);
            _gameClient = _createClient(callbackContext);
        }

        private static GameClient CreateGameClient(InstanceContext callbackContext)
        {
            return new GameClient(callbackContext);
        }

        public event Action MatchStateUpdated;

        public event Action MatchPreparationUpdated;

        public MatchState CurrentState
        {
            get
            {
                lock (_queue)
                {
                    if (_currentState == null)
                    {
                        throw new KeyNotFoundException("The match state has not been loaded.");
                    }

                    return _currentState;
                }
            }
        }

        public MatchPreparation CurrentPreparation
        {
            get
            {
                lock (_queue)
                {
                    if (_currentPreparation == null)
                    {
                        throw new KeyNotFoundException(
                            "The match preparation has not been loaded.");
                    }

                    MatchPreparation preparation = _currentPreparation;

                    return preparation;
                }
            }
        }

        public async Task LoadMatchStateAsync()
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                MatchState matchState = await _gameClient.GetMatchStateAsync(sessionId, _roomId, _matchId);

                ApplyMatchState(matchState);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task LoadMatchPreparationAsync()
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                MatchPreparation preparation = await _gameClient.GetMatchPreparationAsync(sessionId, _roomId, _matchId);

                ApplyMatchPreparation(preparation);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task RegisterPlayerReadyAsync()
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                MatchPreparation preparation = await _gameClient.RegisterPlayerReadyAsync(sessionId, _roomId, _matchId);

                ApplyMatchPreparation(preparation);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task RollOpeningDieAsync(int roundNumber)
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                var playerRoll = new PlayerOpeningRoll
                {
                    RoomId = _roomId,
                    MatchId = _matchId,
                    RoundNumber = roundNumber
                };

                MatchPreparation preparation = await _gameClient.RollOpeningDieAsync(sessionId, playerRoll);

                ApplyMatchPreparation(preparation);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task RollDiceAsync()
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                MatchState currentState = CurrentState;

                var playerRoll = new PlayerTurn
                {
                    RoomId = _roomId,
                    MatchId = _matchId,
                    ExpectedVersion = currentState.Version
                };

                MatchState matchState = await _gameClient.RollDiceAsync(sessionId, playerRoll);

                ApplyMatchState(matchState);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task MoveCheckerAsync(CheckerMove selectedMove, long expectedVersion)
        {
            await _channelGate.WaitAsync();
            try
            {
                if (selectedMove == null)
                {
                    throw new ArgumentNullException(nameof(selectedMove));
                }

                string sessionId = PlayerSessionContext.GetSession().SessionId;

                var playerMove = new PlayerCheckerMove
                {
                    RoomId = _roomId,
                    MatchId = _matchId,
                    ExpectedVersion = expectedVersion,
                    Move = selectedMove
                };

                MatchState matchState = await _gameClient.MoveCheckerAsync(sessionId, playerMove);

                ApplyMatchState(matchState);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task UndoCheckerMoveAsync(long expectedVersion)
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                var playerTurn = new PlayerTurn
                {
                    RoomId = _roomId,
                    MatchId = _matchId,
                    ExpectedVersion = expectedVersion
                };

                MatchState matchState = await _gameClient.UndoCheckerMoveAsync(sessionId, playerTurn);

                ApplyMatchState(matchState);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task ConfirmTurnAsync(long expectedVersion)
        {
            await _channelGate.WaitAsync();
            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;

                var playerTurn = new PlayerTurn
                {
                    RoomId = _roomId,
                    MatchId = _matchId,
                    ExpectedVersion = expectedVersion
                };

                MatchState matchState = await _gameClient.ConfirmTurnAsync(sessionId, playerTurn);

                ApplyMatchState(matchState);
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public void CloseConnection()
        {
            _channelGate.Wait();
            try
            {
            lock (_queue)
            {
                if (_isClosed)
                {
                    return;
                }

                _isClosed = true;
            }

            _gameCallback.MatchStateUpdated -= ApplyMatchState;
            _gameCallback.MatchPreparationUpdated -= ApplyMatchPreparation;
            _gameClient.Close();
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task<bool> CheckConnectionAsync()
        {
            bool hasChannelAccess = await _channelGate.WaitAsync(0);
            if (!hasChannelAccess)
            {
                return false;
            }

            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;
                MatchState state = await _gameClient.GetMatchStateAsync(sessionId, _roomId, _matchId);
                ApplyMatchState(state);
                return true;
            }
            finally
            {
                _channelGate.Release();
            }
        }

        public async Task ReconnectAsync()
        {
            await _channelGate.WaitAsync();
            try
            {
                lock (_queue)
                {
                    if (_isClosed)
                    {
                        throw new InvalidOperationException("The game connection is closed.");
                    }
                }

                IGameClient replacementClient = _createClient(new InstanceContext(_gameCallback));
                bool clientReplaced = false;

                try
                {
                    string sessionId = PlayerSessionContext.GetSession().SessionId;
                    MatchState state = await replacementClient.GetMatchStateAsync(sessionId, _roomId, _matchId);
                    MatchPreparation preparation = null;

                    if (state.Phase != MatchPhase.Finished)
                    {
                        await replacementClient.RegisterPlayerReadyAsync(sessionId, _roomId, _matchId);
                        state = await replacementClient.GetMatchStateAsync(sessionId, _roomId, _matchId);

                        if (state.Phase != MatchPhase.Finished)
                        {
                            preparation = await replacementClient.GetMatchPreparationAsync(
                                sessionId, _roomId, _matchId);
                        }
                    }

                    IGameClient previousClient = _gameClient;
                    _gameClient = replacementClient;
                    clientReplaced = true;

                    ApplyMatchState(state);
                    if (preparation != null)
                    {
                        ApplyMatchPreparation(preparation);
                    }

                    previousClient.Abort();
                }
                finally
                {
                    if (!clientReplaced)
                    {
                        replacementClient.Abort();
                    }
                }
            }
            finally
            {
                _channelGate.Release();
            }
        }

        private void ApplyMatchState(MatchState matchState)
        {
            if (matchState == null)
            {
                return;
            }

            bool sameRoom = string.Equals(matchState.RoomId, _roomId, StringComparison.Ordinal);

            bool sameMatch = string.Equals(matchState.MatchId, _matchId, StringComparison.Ordinal);

            if (!sameRoom || !sameMatch)
            {
                return;
            }

            lock (_queue)
            {
                if (_isClosed)
                {
                    return;
                }

                if (_currentState != null && matchState.Version <= _currentState.Version)
                {
                    return;
                }

                _currentState = matchState;
            }

            Action stateUpdatedHandler = MatchStateUpdated;

            if (stateUpdatedHandler != null)
            {
                stateUpdatedHandler.Invoke();
            }
        }

        private void ApplyMatchPreparation(MatchPreparation preparation)
        {
            if (preparation == null)
            {
                return;
            }

            bool sameRoom = string.Equals(preparation.RoomId, _roomId, StringComparison.Ordinal);

            bool sameMatch = string.Equals(preparation.MatchId, _matchId, StringComparison.Ordinal);

            if (!sameRoom || !sameMatch)
            {
                return;
            }

            lock (_queue)
            {
                if (_isClosed)
                {
                    return;
                }

                if (_currentPreparation != null && preparation.Version <= _currentPreparation.Version)
                {
                    return;
                }

                _currentPreparation = preparation;
            }

            Action preparationUpdatedHandler = MatchPreparationUpdated;

            if (preparationUpdatedHandler != null)
            {
                preparationUpdatedHandler.Invoke();
            }
        }
    }
}
