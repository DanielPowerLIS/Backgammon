using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security;
using System.ServiceModel;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Manager
{
    internal static class LobbyManager
    {
        private static readonly int RoomCodeLength = 6;

        private static readonly string CodeLobbyDoesNotExistMessage = "The lobby code does not exist.";
        private static readonly string LobbyFullMessage = "The lobby is already full.";
        private static readonly string HostCannotJoinMessage = "The host cannot join their own lobby.";
        private static readonly string HostCannotLeaveMessage = "Host departure is not available yet.";
        private static readonly string PlayerKickedMessage = "The player was removed from this lobby.";
        private static readonly string GuestRequiredMessage = "The lobby does not have a guest to remove.";
        private static readonly string GuestCannotInviteMessage = "Guest accounts cannot send invitations.";
        private static readonly string GuestSlotUnavailableMessage = "The lobby already has a guest.";

        private static readonly string PlayerNotGuestMessage = 
            "The player does not occupy the guest position in this lobby.";

        private static readonly string PlayerNotMemberMessage = "The player does not belong to this lobby.";

        private static readonly string PlayerNotHostMessage =
            "The player does not occupy the host position in this lobby.";

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(LobbyManager));

        private static readonly ConcurrentDictionary<string, LobbySession> ActiveRooms =
            new ConcurrentDictionary<string, LobbySession>();

        public static Lobby CreateRoom(LobbyPlayer host, IPreinitiationCallback hostCallback)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            ValidateCreateRoomArguments(host.Session, hostCallback);

            Lobby lobbyData = CreateLobbyData(host.Session);
            lobbyData.HostAvatarBytes = host.AvatarBytes;
            lobbyData.GuestAvatarBytes = new byte[0];

            var lobbySession = new LobbySession
            {
                RoomData = lobbyData,
                HostCallback = hostCallback
            };

            AddRoom(lobbySession);

            Lobby createdLobby = lobbyData;

            return createdLobby;
        }

        public static LobbySession JoinRoom(LobbyPlayer guest, string roomId, IPreinitiationCallback guestCallback)
        {
            if (guest == null)
            {
                throw new ArgumentNullException(nameof(guest));
            }

            ValidateJoinRoomArguments(guest.Session, roomId, guestCallback);

            LobbySession lobbySession = FindSavedLobbySession(roomId);
            LobbySession joinedLobbySession;

            lock (lobbySession.Queue)
            {
                ValidateLobbyIsActive(lobbySession);
                ValidateGuestCanJoin(lobbySession, guest.Session);

                AddGuestToLobby(lobbySession, guest.Session, guestCallback);
                lobbySession.RoomData.GuestAvatarBytes = guest.AvatarBytes;

                joinedLobbySession = CreateLobbySessionCopy(lobbySession);
            }

            return joinedLobbySession;
        }

        public static void CancelJoin(LobbySession lobbySession, int guestPlayerId)
        {
            if (lobbySession == null)
            {
                throw new ArgumentNullException(nameof(lobbySession));
            }

            LobbySession storedLobbySession = FindSavedLobbySession(lobbySession.RoomData.RoomId);

            lock (storedLobbySession.Queue)
            {
                ClearGuestIfMatches(storedLobbySession, guestPlayerId);
            }
        }

        public static LobbySession LeaveRoomAsGuest(PlayerSession playerSession, string roomId)
        {
            if (playerSession == null)
            {
                throw new ArgumentNullException(nameof(playerSession));
            }

            LobbySession lobbySession = FindSavedLobbySession(roomId);

            lock (lobbySession.Queue)
            {
                ValidateLobbyForDeparture(lobbySession);
                ValidateGuestCanLeave(lobbySession, playerSession);

                ClearGuestIfMatches(lobbySession, playerSession.PlayerId);
                MatchManager.RemoveMatch(roomId);

                LobbySession lobbyUpdate = CreateLobbySessionCopy(lobbySession);

                return lobbyUpdate;
            }
        }

        public static LobbySession KickGuest(PlayerSession host, string roomId)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            LobbySession lobbySession = FindSavedLobbySession(roomId);
            LobbySession lobbyUpdate;

            lock (lobbySession.Queue)
            {
                ValidateLobbyIsActive(lobbySession);

                if (lobbySession.RoomData.HostPlayerId != host.PlayerId)
                {
                    throw new UnauthorizedAccessException(PlayerNotHostMessage);
                }

                int guestId = lobbySession.RoomData.GuestPlayerId;

                if (guestId == 0)
                {
                    throw new ArgumentException(GuestRequiredMessage, nameof(roomId));
                }

                IPreinitiationCallback guestCallback = lobbySession.GuestCallback;

                lobbySession.KickedPlayerIds.Add(guestId);
                ClearGuestIfMatches(lobbySession, guestId);
                MatchManager.RemoveMatch(roomId);

                lobbyUpdate = CreateLobbySessionCopy(lobbySession);
                lobbyUpdate.GuestCallback = guestCallback;
            }

            return lobbyUpdate;
        }

        public static LobbySession LeaveRoomAsHost(PlayerSession playerSession, string roomId)
        {
            if (playerSession == null)
            {
                throw new ArgumentNullException(nameof(playerSession));
            }

            LobbySession lobbySession = FindSavedLobbySession(roomId);
            LobbySession closedLobbySession;

            lock (lobbySession.Queue)
            {
                ValidateLobbyForDeparture(lobbySession);

                if (lobbySession.RoomData.HostPlayerId != playerSession.PlayerId)
                {
                    throw new UnauthorizedAccessException(PlayerNotHostMessage);
                }

                closedLobbySession = CreateLobbySessionCopy(lobbySession);

                MatchManager.RemoveMatch(roomId);
                bool roomRemoved = RemoveSavedRoom(roomId);

                if (!roomRemoved)
                {
                    throw new KeyNotFoundException(CodeLobbyDoesNotExistMessage);
                }
            }

            return closedLobbySession;
        }

        public static bool IsGuestInRoom(int playerId, string roomId)
        {
            LobbySession lobbySession = FindSavedLobbySession(roomId);
            bool isGuest;

            lock (lobbySession.Queue)
            {
                if (playerId == 0)
                {
                    throw new UnauthorizedAccessException(PlayerNotMemberMessage);
                }

                if (lobbySession.RoomData.HostPlayerId == playerId)
                {
                    isGuest = false;
                }
                else if (lobbySession.RoomData.GuestPlayerId == playerId)
                {
                    isGuest = true;
                }
                else
                {
                    throw new UnauthorizedAccessException(PlayerNotMemberMessage);
                }
            }

            return isGuest;
        }

        public static List<ChatMessage> JoinChat(PlayerSession playerSession, string roomId, IChatCallback chatCallback)
        {
            LobbySession lobbySession = FindSavedLobbySession(roomId);
            List<ChatMessage> chatMessages = ChatManager.JoinChat(lobbySession, playerSession, chatCallback);

            return chatMessages;
        }

        public static ChatMessage SendMessage(PlayerSession sender, string roomId, string message)
        {
            LobbySession lobbySession = FindSavedLobbySession(roomId);
            ChatMessage sentMessage = ChatManager.SendMessage(
                lobbySession,
                sender,
                message);

            return sentMessage;
        }

        public static void LeaveChat(PlayerSession playerSession, string roomId)
        {
            LobbySession lobbySession;

            try
            {
                lobbySession = FindSavedLobbySession(roomId);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Chat departure was skipped because the lobby no longer exists.");

                return;
            }

            ChatManager.LeaveChat(lobbySession, playerSession);
        }

        public static LobbySession FindSavedLobbySession(string roomId)
        {
            if (roomId == null)
            {
                throw new ArgumentNullException(nameof(roomId));
            }

            LobbySession storedLobbySession = ActiveRooms[roomId];

            if (storedLobbySession == null)
            {
                throw new KeyNotFoundException(CodeLobbyDoesNotExistMessage);
            }

            return storedLobbySession;
        }

        internal static void ValidateHostMatch(int playerId, LobbySession lobbySession)
        {
            ValidateLobbyForMatch(lobbySession);

            if (lobbySession.RoomData.HostPlayerId != playerId)
            {
                throw new UnauthorizedAccessException(PlayerNotHostMessage);
            }
        }

        internal static void ValidateInvitationHost(PlayerSession host, string roomId)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (host.IsGuest)
            {
                throw new UnauthorizedAccessException(GuestCannotInviteMessage);
            }

            LobbySession lobbySession = FindSavedLobbySession(roomId);

            lock (lobbySession.Queue)
            {
                ValidateLobbyIsActive(lobbySession);

                if (lobbySession.RoomData.HostPlayerId != host.PlayerId)
                {
                    throw new UnauthorizedAccessException(PlayerNotHostMessage);
                }

                if (lobbySession.RoomData.GuestPlayerId != 0)
                {
                    throw new ArgumentException(GuestSlotUnavailableMessage, nameof(roomId));
                }
            }
        }

        internal static void ValidateInvitationRoom(InvitationEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            LobbySession lobbySession = FindSavedLobbySession(entry.RoomId);

            lock (lobbySession.Queue)
            {
                ValidateLobbyIsActive(lobbySession);

                bool sameHost = lobbySession.RoomData.HostPlayerId == entry.HostPlayerId;
                bool guestSlotAvailable = lobbySession.RoomData.GuestPlayerId == 0;

                if (!sameHost || !guestSlotAvailable)
                {
                    throw new ArgumentException(
                        "The invitation lobby is no longer available.", nameof(entry));
                }
            }
        }

        private static void ValidateCreateRoomArguments(PlayerSession hostPlayer, IPreinitiationCallback hostCallback)
        {
            if (hostPlayer == null)
            {
                throw new ArgumentNullException(nameof(hostPlayer));
            }

            if (hostCallback == null)
            {
                throw new ArgumentNullException(nameof(hostCallback));
            }
        }

        private static Lobby CreateLobbyData(PlayerSession hostPlayer)
        {
            var lobbyData = new Lobby
            {
                HostPlayerId = hostPlayer.PlayerId,
                HostUsername = hostPlayer.Username,
                GuestUsername = string.Empty
            };

            Lobby createdLobbyData = lobbyData;

            return createdLobbyData;
        }

        private static void AddRoom(LobbySession lobbySession)
        {
            var codeGenerator = new CodeGenerator();
            bool roomWasAdded = false;

            while (!roomWasAdded)
            {
                string roomId = codeGenerator.Generate(RoomCodeLength);
                lobbySession.RoomData.RoomId = roomId;
                roomWasAdded = ActiveRooms.TryAdd(roomId, lobbySession);
            }
        }

        private static void ValidateJoinRoomArguments(PlayerSession guestPlayer, string roomId,
            IPreinitiationCallback guestCallback)
        {
            if (guestPlayer == null)
            {
                throw new ArgumentNullException(nameof(guestPlayer));
            }

            if (roomId == null)
            {
                throw new ArgumentNullException(nameof(roomId));
            }

            if (guestCallback == null)
            {
                throw new ArgumentNullException(nameof(guestCallback));
            }
        }

        private static void ValidateGuestCanJoin(LobbySession lobbySession, PlayerSession guestPlayer)
        {
            if (lobbySession.KickedPlayerIds.Contains(guestPlayer.PlayerId))
            {
                throw new SecurityException(PlayerKickedMessage);
            }
            if (lobbySession.RoomData.HostPlayerId == guestPlayer.PlayerId)
            {
                throw new UnauthorizedAccessException(HostCannotJoinMessage);
            }

            if (lobbySession.RoomData.IsFull)
            {
                throw new LobbyFullException(LobbyFullMessage);
            }
        }

        private static void AddGuestToLobby(LobbySession lobbySession, PlayerSession guestPlayer,
            IPreinitiationCallback guestCallback)
        {
            lobbySession.RoomData.GuestPlayerId = guestPlayer.PlayerId;
            lobbySession.RoomData.GuestUsername = guestPlayer.Username;
            lobbySession.GuestCallback = guestCallback;
        }

        private static void ClearGuestIfMatches(LobbySession lobbySession, int guestPlayerId)
        {
            if (lobbySession.RoomData.GuestPlayerId != guestPlayerId)
            {
                return;
            }

            lobbySession.RoomData.GuestPlayerId = 0;
            lobbySession.RoomData.GuestUsername = string.Empty;
            lobbySession.RoomData.GuestAvatarBytes = new byte[0];
            lobbySession.GuestCallback = null;
            lobbySession.GuestChatCallback = null;
            lobbySession.ChatMessages.Clear();
        }

        private static void ValidateGuestCanLeave(LobbySession lobbySession, PlayerSession playerSession)
        {
            int playerId = playerSession.PlayerId;

            if (lobbySession.RoomData.HostPlayerId == playerId)
            {
                throw new UnauthorizedAccessException(HostCannotLeaveMessage);
            }

            bool occupiesGuestPosition = playerId != 0 && lobbySession.RoomData.GuestPlayerId == playerId;

            if (!occupiesGuestPosition)
            {
                throw new UnauthorizedAccessException(PlayerNotGuestMessage);
            }
        }

        private static LobbySession CreateLobbySessionCopy(LobbySession lobbySession)
        {
            var lobbyCopy = new Lobby
            {
                RoomId = lobbySession.RoomData.RoomId,
                HostPlayerId = lobbySession.RoomData.HostPlayerId,
                HostUsername = lobbySession.RoomData.HostUsername,
                HostAvatarBytes = lobbySession.RoomData.HostAvatarBytes,
                GuestAvatarBytes = lobbySession.RoomData.GuestAvatarBytes,
                GuestPlayerId = lobbySession.RoomData.GuestPlayerId,
                GuestUsername = lobbySession.RoomData.GuestUsername
            };

            LobbySession lobbySessionCopy = new LobbySession
            {
                RoomData = lobbyCopy,
                HostCallback = lobbySession.HostCallback,
                GuestCallback = lobbySession.GuestCallback,
                GuestChatCallback = lobbySession.GuestChatCallback
            };

            return lobbySessionCopy;
        }

        private static bool RemoveSavedRoom(string roomId)
        {
            IDictionary<string, LobbySession> rooms = ActiveRooms;

            bool roomRemoved = rooms.Remove(roomId);

            return roomRemoved;
        }

        internal static void CloseRoomIfPreparationExpired(ActiveMatch activeMatch)
        {
            string roomId = activeMatch.Session.RoomId;
            LobbySession lobbySession;

            try
            {
                lobbySession = FindSavedLobbySession(roomId);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogDebug(
                    "Preparation timeout skipped because the lobby was already closed.");
                return;
            }

            IPreinitiationCallback hostCallback;
            IPreinitiationCallback guestCallback;

            lock (lobbySession.Queue)
            {
                if (!IsLobbyActive(lobbySession))
                {
                    ApplicationLogger.LogDebug(
                        "Preparation timeout skipped because the lobby instance changed.");
                    return;
                }

                bool matchCancelled = MatchManager.CancelPreparationIfExpired(activeMatch);

                if (!matchCancelled)
                {
                    return;
                }

                hostCallback = lobbySession.HostCallback;
                guestCallback = lobbySession.GuestCallback;

                bool roomRemoved = RemoveSavedRoom(roomId);

                if (!roomRemoved)
                {
                    ApplicationLogger.LogWarning(
                        "The match expired, but its lobby was already removed.");
                    return;
                }
            }

            SendPreparationClosed(hostCallback, activeMatch.Session.MatchId);
            SendPreparationClosed(guestCallback, activeMatch.Session.MatchId);
        }

        private static void SendPreparationClosed(IPreinitiationCallback callback, string matchId)
        {
            if (callback == null)
            {
                return;
            }

            try
            {
                callback.OnCloseLobby(false, LobbyCloseReason.PreparationTimedOut);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    "Lobby closure notification failed for match {0}: {1}.",
                    matchId,
                    communicationException.GetType().Name);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    "Lobby closure notification timed out for match {0}: {1}.",
                    matchId,
                    timeoutException.GetType().Name);
            }
            catch (ObjectDisposedException disposedException)
            {
                ApplicationLogger.LogWarning(
                    "Lobby closure callback was disposed for match {0}: {1}.",
                    matchId,
                    disposedException.GetType().Name);
            }
        }

        private static bool IsLobbyActive(LobbySession lobbySession)
        {
            string roomId = lobbySession.RoomData.RoomId;

            try
            {
                LobbySession storedLobbySession = FindSavedLobbySession(roomId);

                bool sameSession = ReferenceEquals(storedLobbySession, lobbySession);

                return sameSession;
            }
            catch (KeyNotFoundException)
            {
                return false;
            }
        }

        private static void ValidateLobbyForDeparture(LobbySession lobbySession)
        {
            if (!IsLobbyActive(lobbySession))
            {
                throw new KeyNotFoundException(CodeLobbyDoesNotExistMessage);
            }
        }
        internal static void ValidateLobbyForMatch(LobbySession lobbySession)
        {
            if (!IsLobbyActive(lobbySession))
            {
                throw new KeyNotFoundException(CodeLobbyDoesNotExistMessage);
            }
        }

        internal static void ValidateLobbyIsActive(LobbySession lobbySession)
        {
            string roomId = lobbySession.RoomData.RoomId;
            LobbySession storedLobbySession = FindSavedLobbySession(roomId);

            bool sameLobbySession = ReferenceEquals(storedLobbySession, lobbySession);

            if (!sameLobbySession)
            {
                throw new KeyNotFoundException(CodeLobbyDoesNotExistMessage);
            }
        }

        internal static bool IsPlayerInRoom(int playerId)
        {
            bool isInRoom = false;

            foreach (LobbySession room in ActiveRooms.Values) 
            { 
                lock(room.Queue)
                {
                    Lobby lobby = room.RoomData;

                    if (lobby.HostPlayerId == playerId || lobby.GuestPlayerId == playerId)
                    {
                        isInRoom = true;
                    }
                }
                if (isInRoom)
                {
                    break;
                }

            }

            return isInRoom;
        }
    }
}
