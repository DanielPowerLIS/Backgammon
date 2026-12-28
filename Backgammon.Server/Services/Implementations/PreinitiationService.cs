using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.SqlClient;
using System.Security;
using System.ServiceModel;
using System.Text.RegularExpressions;

using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerSession)]
    public class PreinitiationService : IPreinitiationService
    {
        private readonly PlayerSessionManager _playerSessionManager = new PlayerSessionManager();

        private readonly Func<int, byte[]> _getAvatarBytes;
        private readonly Func<IPreinitiationCallback> _getCallback;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(PreinitiationService));

        private static readonly string RoomCodePattern = @"\A[A-Z0-9]{6}\z";

        private static readonly TimeSpan RoomCodeValidationTimeout = TimeSpan.FromSeconds(1);

        private static readonly Regex RoomCodeExpression = new Regex(RoomCodePattern, RegexOptions.None,
            RoomCodeValidationTimeout);

        public PreinitiationService()
            : this(new ProfileRepository().GetAvatarBytes, GetCallbackChannel)
        {
        }

        internal PreinitiationService(Func<int, byte[]> getAvatarBytes, Func<IPreinitiationCallback> getCallback)
        {
            _getAvatarBytes = getAvatarBytes;
            _getCallback = getCallback;
        }

        public Lobby CreateLobby(string sessionId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);
            LobbyPlayer player = GetLobbyPlayer(playerSession);

            IPreinitiationCallback callback = _getCallback();

            Lobby lobby = LobbyManager.CreateRoom(player, callback);

            return lobby;
        }

        public Lobby JoinLobby(string sessionId, string roomId)
        {
            PlayerSession playerSession = GetPlayerSession(sessionId);
            ValidateRoomCode(roomId);

            LobbyPlayer player = GetLobbyPlayer(playerSession);

            IPreinitiationCallback guestCallback = _getCallback();

            Lobby lobby = JoinRoom(player, roomId, guestCallback);

            return lobby;
        }

        private Lobby JoinRoom(LobbyPlayer player, string roomId, IPreinitiationCallback guestCallback)
        {
            try
            {
                LobbySession lobbySession = LobbyManager.JoinRoom(player, roomId, guestCallback);
                Lobby lobby = lobbySession.RoomData;
                UpdateHost(lobbySession, lobby);
                return lobby;
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The player could not join the lobby because it no longer exists. Code: {0}",
                    ErrorCodes.LobbyNotFound);

                throw CreatePreinitiationFault(ErrorCodes.LobbyNotFound);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The host cannot join their own lobby as a guest. Code: {0}", ErrorCodes.HostCannotJoinAsGuest);

                throw CreatePreinitiationFault(ErrorCodes.HostCannotJoinAsGuest);
            }
            catch (LobbyFullException)
            {
                ApplicationLogger.LogWarning("The lobby is already full. Code: {0}", ErrorCodes.LobbyFull);
                throw CreatePreinitiationFault(ErrorCodes.LobbyFull);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The lobby could not accept the player. Code: {0}", ErrorCodes.LobbyJoinFailed);

                throw CreatePreinitiationFault(ErrorCodes.LobbyJoinFailed);
            }
            catch (SecurityException)
            {
                ApplicationLogger.LogWarning(
                    "The player could not rejoin the lobby after being removed. Code: {0}",
                    ErrorCodes.PlayerKicked);

                throw CreatePreinitiationFault(ErrorCodes.PlayerKicked);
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

                throw CreatePreinitiationFault(ErrorCodes.SessionExpired);
            }
        }

        private LobbyPlayer GetLobbyPlayer(PlayerSession session)
        {
            byte[] avatarBytes = new byte[0];

            if (!session.IsGuest)
            {
                try
                {
                    avatarBytes = _getAvatarBytes(session.PlayerId);
                }
                catch (EntityException entityException)
                {
                    ApplicationLogger.LogError(
                        entityException,
                        "An Entity Framework failure prevented the lobby avatar from loading.");

                    throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
                }
                catch (SqlException databaseException)
                {
                    ApplicationLogger.LogError(
                        databaseException,
                        "A SQL Server failure prevented the lobby avatar from loading.");

                    throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
                }
            }

            var player = new LobbyPlayer
            {
                Session = session,
                AvatarBytes = avatarBytes
            };

            return player;
        }

        private static IPreinitiationCallback GetCallbackChannel()
        {
            return OperationContext.Current.GetCallbackChannel<IPreinitiationCallback>();
        }

        private void ValidateRoomCode(string roomId)
        {
            try
            {
                bool validateRoomCode = roomId != null && RoomCodeExpression.IsMatch(roomId);

                if (!validateRoomCode)
                {
                    ApplicationLogger.LogWarning(
                        "Lobby access was rejected because the room code format is invalid. Code: {0}",
                        ErrorCodes.InvalidRoomCode);

                    throw CreatePreinitiationFault(ErrorCodes.InvalidRoomCode);
                }
            }
            catch (RegexMatchTimeoutException validationException)
            {
                ApplicationLogger.LogError(validationException,
                    "Room code validation exceeded the execution time limit.");

                throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private void UpdateHost(LobbySession lobbySession, Lobby lobby)
        {
            int guestPlayerId = lobby.GuestPlayerId;

            try
            {
                lobbySession.HostCallback.OnLobbyUpdated(lobby);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "The lobby join could not be completed because a communication failure prevented host notification.");

                LobbyManager.CancelJoin(lobbySession, guestPlayerId);

                throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The lobby join could not be completed because host notification timed out.");

                LobbyManager.CancelJoin(lobbySession, guestPlayerId);

                throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (ObjectDisposedException disposedException)
            {
                ApplicationLogger.LogError(
                    disposedException,
                    "The lobby join could not be completed because the host callback was already disposed.");

                LobbyManager.CancelJoin(lobbySession, guestPlayerId);

                throw CreatePreinitiationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private FaultException<PreinitiationFault> CreatePreinitiationFault(
            string errorCode)
        {
            var fault = new PreinitiationFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<PreinitiationFault>(
                fault,
                new FaultReason("The lobby operation could not be completed."));

            return faultException;
        }
    }
}
