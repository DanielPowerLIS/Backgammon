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
        private readonly IFriendRepository _friendRepository;
        private readonly Func<IInvitationCallback> _getCallback;

        public InvitationService()
            : this(new FriendRepository(), GetCallbackChannel)
        {
        }

        internal InvitationService(IFriendRepository friendRepository, Func<IInvitationCallback> getCallback)
        {
            _friendRepository = friendRepository;
            _getCallback = getCallback;
        }

        public void Register(string sessionId)
        {
            PlayerSession player = GetRegisteredSession(sessionId);
            IInvitationCallback callback = _getCallback();

            InvitationManager.Register(sessionId, player.PlayerId, callback);
        }

        public void Unregister(string sessionId)
        {
            InvitationManager.Unregister(sessionId);
        }

        private static IInvitationCallback GetCallbackChannel()
        {
            return OperationContext.Current.GetCallbackChannel<IInvitationCallback>();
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
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The friend cannot receive invitations. Code: {0}.", ErrorCodes.InvalidRequest);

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
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation rejection failed because the invitation is no longer available. Code: {0}",
                    ErrorCodes.RequestNotFound);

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
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The invitation operation was rejected because the session is invalid or expired. Code: {0}",
                    ErrorCodes.SessionExpired);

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
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation lobby was not found. Code: {0}.", ErrorCodes.LobbyUnavailable);

                throw CreateInvitationFault(ErrorCodes.LobbyUnavailable);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation host validation failed. Code: {0}.", ErrorCodes.AccessDenied);

                throw CreateInvitationFault(ErrorCodes.AccessDenied);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation lobby is unavailable. Code: {0}.", ErrorCodes.InvalidRequest);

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
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation recipient is invalid. Code: {0}.", ErrorCodes.InvalidRequest);

                throw CreateInvitationFault(ErrorCodes.InvalidRequest);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation recipient validation failed because the account, friendship, or profile was not found. Code: {0}",
                    ErrorCodes.FriendshipNotFound);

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
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation acceptance was rejected. Code: {0}.", ErrorCodes.RequestNotFound);

                throw CreateInvitationFault(ErrorCodes.RequestNotFound);
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation acceptance expired. Code: {0}.", ErrorCodes.RequestExpired);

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
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The invitation lobby no longer exists. Code: {0}.", ErrorCodes.LobbyUnavailable);

                throw CreateInvitationFault(ErrorCodes.LobbyUnavailable);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The invitation lobby is unavailable. Code: {0}.", ErrorCodes.LobbyUnavailable);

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
