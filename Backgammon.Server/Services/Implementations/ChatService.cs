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
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerSession)]
    public class ChatService : IChatService
    {
        private const string ChatOperationErrorMessage = "The chat operation could not be completed.";

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(ChatService));

        private readonly PlayerSessionManager _playerSessionManager = new PlayerSessionManager();
        private readonly Func<IChatCallback> _getCallback;

        public ChatService()
            : this(GetCallbackChannel)
        {
        }

        internal ChatService(Func<IChatCallback> getCallback)
        {
            _getCallback = getCallback;
        }

        public List<ChatMessage> JoinLobbyChat(string sessionId, string roomId)
        {
            try
            {
                PlayerSession playerSession = GetChatPlayerSession(sessionId);
                IChatCallback chatCallback = _getCallback();
                List<ChatMessage> chatMessages = LobbyManager.JoinChat(playerSession, roomId, chatCallback);

                return chatMessages;
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The request to join the lobby chat was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateChatFault(ErrorCodes.InvalidRequest);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Access to the lobby chat was denied. Code: {0}", ErrorCodes.AccessDenied);

                throw CreateChatFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The lobby was not found when joining the chat. Code: {0}", ErrorCodes.LobbyUnavailable);

                throw CreateChatFault(ErrorCodes.LobbyUnavailable);
            }
        }

        public void SendMessage(string sessionId, string roomId, string message)
        {
            try
            {
                PlayerSession playerSession = GetChatPlayerSession(sessionId);
                LobbyManager.SendMessage(playerSession, roomId, message);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The request to send a chat message was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateChatFault(ErrorCodes.InvalidRequest);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The player was denied permission to send a chat message. Code: {0}",
                    ErrorCodes.AccessDenied);

                throw CreateChatFault(ErrorCodes.AccessDenied);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The lobby was not found when sending a chat message. Code: {0}",
                    ErrorCodes.LobbyUnavailable);

                throw CreateChatFault(ErrorCodes.LobbyUnavailable);
            }
        }

        public void LeaveLobbyChat(string sessionId, string roomId)
        {
            try
            {
                PlayerSession playerSession = GetChatPlayerSession(sessionId);
                LobbyManager.LeaveChat(playerSession, roomId);
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "The request to leave the lobby chat was invalid. Code: {0}", ErrorCodes.InvalidRequest);

                throw CreateChatFault(ErrorCodes.InvalidRequest);
            }
        }

        private static IChatCallback GetCallbackChannel()
        {
            return OperationContext.Current.GetCallbackChannel<IChatCallback>();
        }

        private PlayerSession GetChatPlayerSession(string sessionId)
        {
            try
            {
                PlayerSession playerSession = _playerSessionManager.GetSession(sessionId, true);

                return playerSession;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "The chat request was rejected because the session is invalid. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreateChatFault(ErrorCodes.SessionExpired);
            }
        }

        private FaultException<ChatFault> CreateChatFault(string errorCode)
        {
            var chatFault = new ChatFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<ChatFault>(chatFault, ChatOperationErrorMessage);

            return faultException;
        }
    }
}
