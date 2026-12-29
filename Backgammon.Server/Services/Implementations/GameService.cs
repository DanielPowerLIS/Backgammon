using System;
using System.Collections.Generic;
using System.Data.Entity.Validation;
using System.Security.Cryptography;
using System.ServiceModel;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class GameService : IGameService
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(GameService));

        private readonly PlayerSessionManager _playerSessionManager;
        private readonly Func<IGameCallback> _getCallback;
        private readonly Func<int> _rollOpeningDie;

        public GameService()
            : this(GetCallbackChannel)
        {
        }

        internal GameService(Func<IGameCallback> getCallback, Func<int> rollOpeningDie = null)
        {
            _playerSessionManager = new PlayerSessionManager();
            _getCallback = getCallback;
            _rollOpeningDie = rollOpeningDie ?? Die.Roll;
        }

        public MatchState GetMatchState(string sessionId, string roomId, string matchId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchState matchState = MatchManager.GetMatchState(playerSession.PlayerId, roomId, matchId);

                return matchState;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The player was denied access to the match state. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                string errorCode = MatchManager.GetUnavailableMatchErrorCode(playerSession.PlayerId,
                    roomId, matchId);
                ApplicationLogger.LogWarning("The requested match state is unavailable. Code: {0}", errorCode);
                throw CreateMatchFault(errorCode);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The match state request was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateMatchFault(ErrorCodes.InvalidRequest);
            }
        }

        public MatchPreparation GetMatchPreparation( string sessionId, string roomId, string matchId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                var player = new MatchPlayer(playerSession.PlayerId, roomId, matchId);

                MatchPreparation preparation = MatchManager.GetMatchPreparation(player);

                return preparation;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Access to the match preparation was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                string errorCode = MatchManager.GetUnavailableMatchErrorCode(playerSession.PlayerId,
                    roomId, matchId);
                ApplicationLogger.LogWarning("The match preparation is unavailable. Code: {0}", errorCode);
                throw CreateMatchFault(errorCode);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The match preparation query was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateMatchFault(ErrorCodes.InvalidRequest);
            }
        }

        public MatchPreparation RegisterPlayerReady(string sessionId, string roomId, string matchId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchPreparation preparation = RegisterReadyPlayer(playerSession, roomId, matchId);

                return preparation;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The player readiness registration was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                string errorCode = MatchManager.GetUnavailableMatchErrorCode(playerSession.PlayerId,
                    roomId, matchId);
                ApplicationLogger.LogWarning("The match is unavailable for player registration. Code: {0}", errorCode);
                throw CreateMatchFault(errorCode);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The player readiness registration was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateMatchFault(ErrorCodes.InvalidRequest);
            }
        }

        public MatchPreparation RollOpeningDie(string sessionId, PlayerOpeningRoll playerRoll)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchPreparation preparation = RollPlayerOpeningDie(playerSession, playerRoll);

                return preparation;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The opening roll was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                string errorCode = MatchManager.GetUnavailableMatchErrorCode(playerSession.PlayerId,
                    playerRoll?.RoomId, playerRoll?.MatchId);
                ApplicationLogger.LogWarning("The opening roll match is unavailable. Code: {0}", errorCode);
                throw CreateMatchFault(errorCode);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The opening roll was invalid. Code: {0}", ErrorCodes.InvalidInput);

                throw CreateMatchFault(ErrorCodes.InvalidInput);
            }
            catch (CryptographicException generationException)
            {
                ApplicationLogger.LogError(generationException, "The opening die could not be generated.");

                throw CreateMatchFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public MatchState RollDice(string sessionId, PlayerTurn playerRoll)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchState matchState = RollPlayerDice(playerSession, playerRoll);

                return matchState;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning("The turn roll was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The turn roll match is unavailable. Code: {0}", ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning("The turn roll was invalid. Code: {0}", ErrorCodes.InvalidInput);

                throw CreateMatchFault(ErrorCodes.InvalidInput);
            }
            catch (CryptographicException generationException)
            {
                ApplicationLogger.LogError(generationException, "The turn dice could not be generated.");

                throw CreateMatchFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public MatchState MoveChecker(string sessionId, PlayerCheckerMove playerMove)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchState matchState = MovePlayerChecker(playerSession, playerMove);

                return matchState;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The checker movement was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The checker movement match is unavailable. Code: {0}", ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The checker movement was invalid. Code: {0}", ErrorCodes.InvalidInput);

                throw CreateMatchFault(ErrorCodes.InvalidInput);
            }
        }

        public MatchState UndoCheckerMove(string sessionId, PlayerTurn playerTurn)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchState matchState = UndoPlayerCheckerMove(playerSession, playerTurn);

                return matchState;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The checker movement undo was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The match is unavailable for movement undo. Code: {0}", ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The checker movement undo was invalid. Code: {0}", ErrorCodes.InvalidInput);

                throw CreateMatchFault(ErrorCodes.InvalidInput);
            }
        }

        public MatchState ConfirmTurn(string sessionId, PlayerTurn playerTurn)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            try
            {
                MatchState matchState = ConfirmPlayerTurn(playerSession, playerTurn);

                return matchState;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The turn confirmation was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The match is unavailable for turn confirmation. Code: {0}", ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The turn confirmation was invalid. Code: {0}", ErrorCodes.InvalidInput);

                throw CreateMatchFault(ErrorCodes.InvalidInput);
            }
        }

        private PlayerSession GetPlayerSession(string sessionId)
        {
            try
            {
                PlayerSession playerSession = _playerSessionManager.GetSession(sessionId, true);

                return playerSession;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The game operation was rejected because the session is invalid or expired. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreateMatchFault(ErrorCodes.SessionExpired);
            }
        }

        private void UpdatePlayers(MatchPlayer matchPlayer, MatchState matchState)
        {
            IGameCallback[] callbacks = MatchManager.GetGameCallbacks(matchPlayer);

            foreach (IGameCallback playerCallback in callbacks)
            {
                UpdatePlayer(playerCallback, matchState);
            }
        }

        private void UpdatePlayers( MatchPlayer player, MatchPreparation preparation)
        {
            IGameCallback[] callbacks = MatchManager.GetGameCallbacks(player);

            foreach (IGameCallback playerCallback in callbacks)
            {
                UpdatePlayer(playerCallback, preparation);
            }
        }

        private void UpdatePlayer(IGameCallback playerCallback, MatchState matchState)
        {
            try
            {
                playerCallback.OnMatchStateUpdated(matchState);
            }
            catch (CommunicationException)
            {
                ApplicationLogger.LogWarning(
                    "A communication failure occurred. The match state could not be sent to a player.");
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning("Sending the match state exceeded the time limit.");
            }
            catch (ObjectDisposedException)
            {
                ApplicationLogger.LogWarning("The player's game callback is already disposed.");
            }
        }

        private void UpdatePlayer(IGameCallback playerCallback, MatchPreparation preparation)
        {
            try
            {
                playerCallback.OnMatchPreparationUpdated(preparation);
            }
            catch (CommunicationException)
            {
                ApplicationLogger.LogWarning(
                    "A communication failure occurred. The match preparation could not be sent to a player.");
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning("Sending the match preparation exceeded the time limit.");
            }
            catch (ObjectDisposedException)
            {
                ApplicationLogger.LogWarning("The player's preparation callback is already disposed.");
            }
        }

        private MatchPreparation RegisterReadyPlayer(PlayerSession playerSession, string roomId, string matchId)
        {
            IGameCallback playerCallback = _getCallback();

            var player = new MatchPlayer(playerSession.PlayerId, roomId, matchId);

            MatchPreparation preparation = MatchManager.RegisterPlayerReady(player, playerCallback);

            if (preparation.Phase == MatchPhase.StartingCountdown)
            {
                MatchManager.StartCountdown(player, OnCountdownElapsed);
            }

            UpdatePlayers(player, preparation);

            return preparation;
        }

        private static IGameCallback GetCallbackChannel()
        {
            return OperationContext.Current.GetCallbackChannel<IGameCallback>();
        }

        private void OnCountdownElapsed(object timerState)
        {
            HandleCountdownElapsed((ActiveMatch)timerState);
        }

        internal void HandleCountdownElapsed(ActiveMatch activeMatch)
        {
            try
            {
                MatchPreparation preparation = MatchManager.CompleteCountdown(activeMatch);

                var player = new MatchPlayer(
                    activeMatch.Session.HostPlayerId,
                    activeMatch.Session.RoomId,
                    activeMatch.Session.MatchId);

                UpdatePlayers(player, preparation);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogInformation(
                    "Match countdown processing was skipped because the match is no longer available.");
            }
            catch (ArgumentException argumentException)
            {
                ApplicationLogger.LogError(
                    argumentException,
                    "Countdown processing failed because the match context is incomplete or invalid.");
            }
            catch (UnauthorizedAccessException accessException)
            {
                ApplicationLogger.LogError(
                    accessException,
                    "Countdown notifications failed because the player does not belong to the active match.");
            }
            finally
            {
                activeMatch.StopCountdown();
            }
        }

        private void OnTurnTimeElapsed(object timerState)
        {
            HandleTurnTimeElapsed((ActiveMatch)timerState);
        }

        internal void HandleTurnTimeElapsed(ActiveMatch activeMatch)
        {
            try
            {
                ProcessTurnTimeout(activeMatch);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogInformation(
                    "Turn timeout processing was skipped because the match is no longer available.");
            }
            catch (ArgumentException argumentException)
            {
                ApplicationLogger.LogError(argumentException,
                    "Turn timeout processing failed because the match context or timer delay is invalid.");
            }
            catch (UnauthorizedAccessException accessException)
            {
                ApplicationLogger.LogError(accessException,
                    "Turn timeout processing failed because a player is not part of the active match.");
            }
            catch (ObjectDisposedException disposedException)
            {
                ApplicationLogger.LogError(disposedException,
                    "Turn timeout processing failed because a required resource was already disposed.");
            }
            catch (InvalidOperationException operationException)
            {
                ApplicationLogger.LogError(operationException,
                    "Turn timeout processing failed because the match or persistence state is invalid.");
            }
            catch (OverflowException overflowException)
            {
                ApplicationLogger.LogError(overflowException,
                    "A numeric overflow prevented turn timeout processing.");
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException,
                    "Entity validation prevented the expired match result from being saved.");
            }
            catch (NotSupportedException supportException)
            {
                ApplicationLogger.LogError(supportException,
                    "An unsupported persistence operation prevented the match result from being saved.");
            }
        }

        private void ProcessTurnTimeout(ActiveMatch activeMatch)
        {
            MatchState matchState = MatchManager.CompleteTimeout(activeMatch);

            var player = new MatchPlayer(
                activeMatch.Session.HostPlayerId,
                activeMatch.Session.RoomId,
                activeMatch.Session.MatchId);

            if (matchState.Phase == MatchPhase.Finished)
            {
                activeMatch.StopTurnTimer();
            }
            else
            {
                MatchManager.StartTurnTimer(player, OnTurnTimeElapsed);
            }

            UpdatePlayers(player, matchState);
        }

        private MatchPreparation RollPlayerOpeningDie(PlayerSession playerSession, PlayerOpeningRoll playerRoll)
        {
            if (playerRoll == null)
            {
                throw new ArgumentNullException(nameof(playerRoll));
            }

            var player = new MatchPlayer(playerSession.PlayerId, playerRoll.RoomId, playerRoll.MatchId);

            MatchPreparation preparation = MatchManager.RollOpeningDie(player, playerRoll.RoundNumber, _rollOpeningDie);

            MatchManager.StartTurnTimer(player, OnTurnTimeElapsed);

            UpdatePlayers(player, preparation);

            if (preparation.Phase == MatchPhase.WaitingForRoll)
            {
                MatchState matchState = MatchManager.GetMatchState(
                    playerSession.PlayerId,
                    player.RoomId,
                    player.MatchId);

                UpdatePlayers(player, matchState);
            }

            return preparation;
        }

        private MatchState RollPlayerDice(PlayerSession playerSession, PlayerTurn playerRoll)
        {
            if (playerRoll == null)
            {
                throw new ArgumentNullException(nameof(playerRoll));
            }

            var player = new MatchPlayer(
                playerSession.PlayerId,
                playerRoll.RoomId,
                playerRoll.MatchId);

            MatchState matchState = MatchManager.RollDice(player, playerRoll.ExpectedVersion);

            UpdatePlayers(player, matchState);

            return matchState;
        }

        private MatchState MovePlayerChecker(PlayerSession playerSession, PlayerCheckerMove playerMove)
        {
            if (playerMove == null)
            {
                throw new ArgumentNullException(nameof(playerMove));
            }

            var player = new MatchPlayer(playerSession.PlayerId, playerMove.RoomId, playerMove.MatchId);

            MatchState matchState = MatchManager.MoveChecker(player, playerMove.Move, playerMove.ExpectedVersion);

            UpdatePlayers(player, matchState);

            return matchState;
        }

        private MatchState UndoPlayerCheckerMove(PlayerSession playerSession, PlayerTurn playerTurn)
        {
            if (playerTurn == null)
            {
                throw new ArgumentNullException(nameof(playerTurn));
            }

            var player = new MatchPlayer(
                playerSession.PlayerId,
                playerTurn.RoomId,
                playerTurn.MatchId);

            MatchState matchState = MatchManager.UndoCheckerMove(player, playerTurn.ExpectedVersion);

            UpdatePlayers(player, matchState);

            return matchState;
        }

        private MatchState ConfirmPlayerTurn(PlayerSession playerSession, PlayerTurn playerTurn)
        {
            if (playerTurn == null)
            {
                throw new ArgumentNullException(nameof(playerTurn));
            }

            var player = new MatchPlayer(
                playerSession.PlayerId,
                playerTurn.RoomId,
                playerTurn.MatchId);

            MatchState matchState = MatchManager.ConfirmTurn(player, playerTurn.ExpectedVersion);

            MatchManager.StartTurnTimer(player, OnTurnTimeElapsed);

            UpdatePlayers(player, matchState);

            return matchState;
        }

        private FaultException<MatchFault> CreateMatchFault(string errorCode)
        {
            var matchFault = new MatchFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<MatchFault>(matchFault,
                "The game operation could not be completed.");

            return faultException;
        }
    }
}
