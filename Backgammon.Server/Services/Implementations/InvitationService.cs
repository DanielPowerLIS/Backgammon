using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.SqlClient;
using System.ServiceModel;

using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class InvitationService : IInvitationService
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(InvitationService));

        private readonly PlayerSessionManager _sessionManager = new PlayerSessionManager();
        private readonly IFriendRepository _friendRepository = new FriendRepository();

        public void Register(string sessionId)
        {
            PlayerSession player = GetRegisteredSession(sessionId);
            IInvitationCallback callback =
                OperationContext.Current.GetCallbackChannel<IInvitationCallback>();

            InvitationManager.Register(sessionId, player.PlayerId, callback);
        }

        public void Unregister(string sessionId)
        {
            InvitationManager.Unregister(sessionId);
        }

        public void SendInvitation(string sessionId, string roomId, int friendAccountId)
        {
            PlayerSession host = GetRegisteredSession(sessionId);
            ValidateHost(host, roomId);

            int recipientId = GetFriendProfileId(host.PlayerId, friendAccountId);
            ValidateRecipient(recipientId);

            var entry = new InvitationEntry
            {
                RoomId = roomId,
                HostPlayerId = host.PlayerId,
                RecipientPlayerId = recipientId,
                HostUsername = host.Username
            };

            try
            {
                InvitationManager.Enqueue(entry);
            }
            catch (KeyNotFoundException callbackException)
            {
                ApplicationLogger.LogWarning(
                    "The friend cannot receive invitations. Code: {0}. Reason: {1}",
                    ErrorCodes.InvalidRequest, callbackException.Message);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
        }

        public string AcceptInvitation(string sessionId, string invitationId)
        {
            PlayerSession recipient = GetRegisteredSession(sessionId);
            InvitationEntry entry = GetAcceptedInvitation(recipient.PlayerId, invitationId);
            ValidateAcceptedInvitation(entry, recipient.PlayerId);

            string roomId = entry.RoomId;

            return roomId;
        }

        public void RejectInvitation(string sessionId, string invitationId)
        {
            PlayerSession recipient = GetRegisteredSession(sessionId);

            try
            {
                InvitationManager.Reject(recipient.PlayerId, invitationId);
            }
            catch (KeyNotFoundException invitationException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation rejection was rejected. Code: {0}. Reason: {1}",
                    ErrorCodes.RequestNotFound, invitationException.Message);

                throw CreateInvitationFault(ErrorCodes.RequestNotFound);
            }
        }

        private PlayerSession GetRegisteredSession(string sessionId)
        {
            PlayerSession player;

            try
            {
                player = _sessionManager.GetSession(sessionId, true);
            }
            catch (UnauthorizedAccessException sessionException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation operation was rejected. Code: {0}. Reason: {1}",
                    ErrorCodes.SessionExpired, sessionException.Message);

                throw CreateInvitationFault(ErrorCodes.SessionExpired);
            }

            if (player.IsGuest)
            {
                ApplicationLogger.LogWarning(
                    "Guest invitation operation was rejected. Code: {0}",
                    ErrorCodes.AccessDenied);

                throw CreateInvitationFault(ErrorCodes.AccessDenied);
            }

            return player;
        }

        private void ValidateHost(PlayerSession host, string roomId)
        {
            try
            {
                LobbyManager.ValidateInvitationHost(host, roomId);
            }
            catch (KeyNotFoundException lobbyException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation lobby was not found. Code: {0}. Reason: {1}",
                    ErrorCodes.LobbyUnavailable, lobbyException.Message);

                throw CreateInvitationFault(ErrorCodes.LobbyUnavailable);
            }
            catch (UnauthorizedAccessException accessException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation host validation failed. Code: {0}. Reason: {1}",
                    ErrorCodes.AccessDenied, accessException.Message);

                throw CreateInvitationFault(ErrorCodes.AccessDenied);
            }
            catch (ArgumentException lobbyException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation lobby is unavailable. Code: {0}. Reason: {1}",
                    ErrorCodes.InvalidRequest, lobbyException.Message);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
        }

        private int GetFriendProfileId(int hostPlayerId, int friendAccountId)
        {
            int friendProfileId;

            try
            {
                friendProfileId = _friendRepository
                    .GetFriendProfileIdAsync(hostPlayerId, friendAccountId)
                    .GetAwaiter().GetResult();
            }
            catch (ArgumentException identifierException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation recipient is invalid. Code: {0}. Reason: {1}",
                    ErrorCodes.InvalidRequest, identifierException.Message);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
            catch (KeyNotFoundException friendshipException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation friendship was not found. Code: {0}. Reason: {1}",
                    ErrorCodes.FriendshipNotFound, friendshipException.Message);

                throw CreateInvitationFault(ErrorCodes.FriendshipNotFound);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(
                    entityException, "The invitation friendship could not be checked.");

                throw CreateInvitationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException, "A SQL failure prevented the invitation friendship check.");

                throw CreateInvitationFault(ErrorCodes.ServiceUnavailable);
            }

            return friendProfileId;
        }

        private void ValidateRecipient(int recipientId)
        {
            bool online = _sessionManager.IsPlayerOnline(recipientId);
            bool inRoom = LobbyManager.IsPlayerInRoom(recipientId);

            if (!online || inRoom)
            {
                ApplicationLogger.LogWarning(
                    "Invitation recipient is unavailable. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
        }

        private InvitationEntry GetAcceptedInvitation(int recipientId, string invitationId)
        {
            InvitationEntry entry;

            try
            {
                entry = InvitationManager.Accept(recipientId, invitationId);
            }
            catch (KeyNotFoundException invitationException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation acceptance was rejected. Code: {0}. Reason: {1}",
                    ErrorCodes.RequestNotFound, invitationException.Message);

                throw CreateInvitationFault(ErrorCodes.RequestNotFound);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation acceptance expired. Code: {0}. Reason: {1}",
                    ErrorCodes.RequestExpired, timeoutException.Message);

                throw CreateInvitationFault(ErrorCodes.RequestExpired);
            }

            return entry;
        }

        private void ValidateAcceptedInvitation(InvitationEntry entry, int recipientId)
        {
            try
            {
                LobbyManager.ValidateInvitationRoom(entry);
            }
            catch (KeyNotFoundException lobbyException)
            {
                ApplicationLogger.LogWarning(
                    "The invitation lobby no longer exists. Code: {0}. Reason: {1}",
                    ErrorCodes.LobbyUnavailable, lobbyException.Message);

                throw CreateInvitationFault(ErrorCodes.LobbyUnavailable);
            }
            catch (ArgumentException lobbyException)
            {
                ApplicationLogger.LogWarning(
                    "The invitation lobby is unavailable. Code: {0}. Reason: {1}",
                    ErrorCodes.LobbyUnavailable, lobbyException.Message);

                throw CreateInvitationFault(ErrorCodes.LobbyUnavailable);
            }

            if (LobbyManager.IsPlayerInRoom(recipientId))
            {
                ApplicationLogger.LogWarning(
                    "The invited player is already in a room. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
        }

        private FaultException<InvitationFault> CreateInvitationFault(string errorCode)
        {
            var detail = new InvitationFault
            {
                ErrorCode = errorCode
            };

            var fault = new FaultException<InvitationFault>(detail);

            return fault;
        }
    }
}
