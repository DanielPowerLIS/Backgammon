using System;
using System.Collections.Generic;
using System.ServiceModel;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class MatchService : IMatchService
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(MatchService));

        private readonly PlayerSessionManager _playerSessionManager = new PlayerSessionManager();

        public MatchSession StartMatch(string sessionId, string roomId)
        {
            ValidateMatchRequest(sessionId, roomId);

            PlayerSession playerSession = GetPlayerSession(sessionId);

            MatchSession matchSession = CreateMatch(playerSession.PlayerId, roomId);

            IPreinitiationCallback guestCallback = GetGuestCallback(matchSession);

            UpdateGuest(guestCallback, matchSession);

            return matchSession;
        }

        public MatchSession JoinMatch(string sessionId, string roomId, string matchId)
        {
            PlayerSession playerSession = null;
            try
            {
                playerSession = _playerSessionManager.GetSession(sessionId, true);
                MatchSession matchSession = MatchManager.JoinMatch(playerSession.PlayerId, roomId, matchId);

                return matchSession;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The player was denied access to the requested match. Code: {0}",
                    ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                string errorCode = playerSession == null
                    ? ErrorCodes.MatchUnavailable
                    : MatchManager.GetUnavailableMatchErrorCode(playerSession.PlayerId, roomId, matchId);
                ApplicationLogger.LogWarning("The requested match is unavailable. Code: {0}", errorCode);
                throw CreateMatchFault(errorCode);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The match join request was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateMatchFault(ErrorCodes.InvalidRequest);
            }
        }

        public MatchSession FindActiveMatch(string sessionId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);
            MatchSession activeMatch = null;

            if (!playerSession.IsGuest)
            {
                activeMatch = MatchManager.FindActiveMatch(playerSession.PlayerId);
            }

            return activeMatch;
        }

        private void ValidateMatchRequest(string sessionId, string roomId)
        {
            if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(roomId))
            {
                ApplicationLogger.LogWarning(
                    "Match initialization was rejected because a required identifier is missing.");

                throw CreateMatchFault(ErrorCodes.InvalidRequest);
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
                    "Match initialization was rejected because the session is invalid. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreateMatchFault(ErrorCodes.SessionExpired);
            }
        }

        private IPreinitiationCallback GetGuestCallback(MatchSession matchSession)
        {
            try
            {
                IPreinitiationCallback guestCallback = MatchManager.GetGuestCallback(matchSession);

                return guestCallback;
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The guest callback could not be retrieved because the lobby or guest is unavailable. Code: {0}",
                    ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
        }

        private MatchSession CreateMatch(int playerId, string roomId)
        {
            try
            {
                MatchSession matchSession = MatchManager.CreateMatch(playerId, roomId);

                return matchSession;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Match initialization was rejected because the player is not the lobby host. Code: {0}",
                    ErrorCodes.AccessDenied);

                throw CreateMatchFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Match initialization was rejected because the lobby or guest is unavailable. Code: {0}",
                    ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Match initialization was rejected because a match is already active. Code: {0}",
                    ErrorCodes.MatchUnavailable);

                throw CreateMatchFault(ErrorCodes.MatchUnavailable);
            }
        }

        private void UpdateGuest(IPreinitiationCallback guestCallback, MatchSession matchSession)
        {
            if (guestCallback == null)
            {
                return;
            }

            try
            {
                guestCallback.OnMatchStarted(matchSession.RoomId, matchSession.MatchId);
            }
            catch (CommunicationException exception)
            {
                ApplicationLogger.LogError(
                    exception,
                    "A communication failure prevented delivery of the match start notification to the guest.");
            }
            catch (TimeoutException exception)
            {
                ApplicationLogger.LogError(
                    exception, "Delivery of the match start notification to the guest timed out.");
            }
            catch (ObjectDisposedException)
            {
                ApplicationLogger.LogWarning(
                    "The match start notification could not be delivered because the guest callback was already disposed.");
            }
        }

        private FaultException<MatchFault> CreateMatchFault(string errorCode)
        {
            var matchFault = new MatchFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<MatchFault>(
                matchFault,
                "The match operation could not be completed.");

            return faultException;
        }
    }
}
