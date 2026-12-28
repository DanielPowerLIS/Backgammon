using System;
using System.Collections.Generic;
using System.ServiceModel;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class LobbyService : ILobbyService
    {
        private readonly PlayerSessionManager _playerSessionManager =
            new PlayerSessionManager();

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(LobbyService));

        public void LeaveLobby(string sessionId, string roomId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);

            if (string.IsNullOrWhiteSpace(roomId))
            {
                ApplicationLogger.LogWarning(
                    "Lobby departure was rejected because the room code is missing.");

                throw CreateLobbyFault(ErrorCodes.LobbyLeaveFailed);
            }

            LeaveRoom(playerSession, roomId);

            ApplicationLogger.LogInformation("Player {0} left the lobby.", playerSession.PlayerId);
        }

        public void KickGuest(string sessionId, string roomId)
        {
            PlayerSession host = GetPlayerSession(sessionId);

            if (string.IsNullOrWhiteSpace(roomId))
            {
                ApplicationLogger.LogWarning(
                    "Guest removal was rejected because the room code is missing.");

                throw CreateLobbyFault(ErrorCodes.InvalidRequest);
            }

            try
            {
                LobbySession lobbyUpdate = LobbyManager.KickGuest(host, roomId);

                CloseGuestLobby(lobbyUpdate, LobbyCloseReason.PlayerKicked);
                UpdateHost(lobbyUpdate);

                ApplicationLogger.LogInformation(
                    "Player {0} removed the guest from the lobby.", host.PlayerId);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Guest removal was denied for player {0}. Code: {1}", host.PlayerId,
                    ErrorCodes.AccessDenied);

                throw CreateLobbyFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Guest removal failed because the lobby is unavailable. Code: {0}",
                    ErrorCodes.LobbyUnavailable);

                throw CreateLobbyFault(ErrorCodes.LobbyUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The guest removal request was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateLobbyFault(ErrorCodes.InvalidRequest);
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
                    "The lobby operation was rejected because the session is invalid or expired. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreateLobbyFault(ErrorCodes.SessionExpired);
            }
        }

        private void LeaveRoom(PlayerSession playerSession, string roomId)
        {
            try
            {
                bool isGuest = LobbyManager.IsGuestInRoom(playerSession.PlayerId, roomId);

                if (isGuest)
                {
                    LobbySession lobbySession = LobbyManager.LeaveRoomAsGuest(playerSession, roomId);

                    UpdateHost(lobbySession);
                }
                else
                {
                    LobbySession closedLobbySession = LobbyManager.LeaveRoomAsHost(playerSession, roomId);

                    CloseGuestLobby(closedLobbySession, LobbyCloseReason.HostLeft);
                }
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Lobby departure was denied for player {0}. Code: {1}", playerSession.PlayerId,
                    ErrorCodes.AccessDenied);

                throw CreateLobbyFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Lobby departure could not be completed because the lobby is unavailable. Code: {0}",
                    ErrorCodes.LobbyLeaveFailed);

                throw CreateLobbyFault(ErrorCodes.LobbyLeaveFailed);
            }
        }

        private void UpdateHost(LobbySession lobbySession)
        {
            Lobby lobby = lobbySession.RoomData;

            try
            {
                lobbySession.HostCallback.OnLobbyUpdated(lobby);
            }
            catch (CommunicationException)
            {
                ApplicationLogger.LogWarning(
                    "A communication failure prevented the host from receiving the departure update.");
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning("The departure callback to the host exceeded the time limit.");
            }
            catch (ObjectDisposedException)
            {
                ApplicationLogger.LogWarning(
                    "The host channel was disposed before the departure update could be sent.");
            }
        }

        private void CloseGuestLobby(LobbySession lobbySession, LobbyCloseReason reason)
        {
            if (lobbySession.GuestCallback == null)
            {
                return;
            }

            try
            {
                lobbySession.GuestCallback.OnCloseLobby(reason == LobbyCloseReason.PlayerKicked, reason);
            }
            catch (CommunicationException)
            {
                ApplicationLogger.LogWarning(
                    "A communication failure prevented the guest from receiving the lobby closure.");
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning("The closure callback to the guest exceeded the time limit.");
            }
            catch (ObjectDisposedException)
            {
                ApplicationLogger.LogWarning(
                    "The guest channel was disposed before the lobby closure could be sent.");
            }
        }

        private FaultException<LobbyFault> CreateLobbyFault(string errorCode)
        {
            var lobbyFault = new LobbyFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<LobbyFault>(lobbyFault,new FaultReason(
                    "The lobby operation could not be completed."));

            return faultException;
        }
    }
}
