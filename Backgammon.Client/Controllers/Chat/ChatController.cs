using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.ChatReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Settings.Logging;

using AuthenticationPlayerSession = Backgammon.Client.AuthenticationReference.PlayerSession;
using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Controllers.Chat
{
    internal class ChatController
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(ChatController));

        private readonly ChatCallback _chatCallback;
        private readonly Func<InstanceContext, IChatClient> _createClient;

        private IChatClient _chatClient;

        private string _sessionId;

        private string _roomId;

        private bool _isJoined;

        public event Action<ChatMessage> MessageReceived;

        public event Action LobbyChatClosed;

        public ChatController()
            : this(new ChatCallback(), CreateChatClient)
        {
        }

        internal ChatController(ChatCallback callback, Func<InstanceContext, IChatClient> createClient)
        {
            _chatCallback = callback;
            _createClient = createClient;
            _chatCallback.MessageReceived += OnMessageReceived;
            _chatCallback.LobbyChatClosed += OnLobbyChatClosed;
        }

        public bool TryJoinChat(out ChatMessage[] previousMessages)
        {
            previousMessages = Array.Empty<ChatMessage>();

            if (_chatClient != null)
            {
                ApplicationLogger.LogWarning("A chat connection already exists for this controller.");

                return IsJoined();
            }

            bool hasLobbyConnectionData = SaveChatConnection();

            if (!hasLobbyConnectionData)
            {
                return false;
            }

            try
            {
                var callbackContext = new InstanceContext(_chatCallback);
                _chatClient = _createClient(callbackContext);
                _chatClient.Open();

                previousMessages = _chatClient.JoinLobbyChat(_sessionId, _roomId);

                _isJoined = true;

                return true;
            }
            catch (FaultException<ChatFault>)
            {
                // The service reports the reason for rejecting the request.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The request to join the lobby chat failed.");

            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The request to join the lobby chat exceeded the time limit.");

            }

            AbortServiceClient();
            return false;
        }

        public async Task<ChatSendResult> SendMessageAsync(string message)
        {
            if (String.IsNullOrWhiteSpace(message))
            {
                return ChatSendResult.NotSent;
            }

            if (!_isJoined || _chatClient == null)
            {
                return ChatSendResult.NotSent;
            }

            try
            {
                await _chatClient.SendMessageAsync(_sessionId, _roomId, message);

                return ChatSendResult.Sent;
            }
            catch (FaultException)
            {
                AbortServiceClient();

                return ChatSendResult.NotSent;
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The chat message could not be sent.");

                AbortServiceClient();
                return ChatSendResult.ConnectionError;
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "Sending the chat message exceeded the time limit.");

                AbortServiceClient();
                return ChatSendResult.ConnectionError;
            }
        }

        public void LeaveChat()
        {
            if (_chatClient == null)
            {
                return;
            }

            try
            {
                if (_isJoined && _chatClient.IsOpen)
                {
                    _chatClient.LeaveLobbyChat(_sessionId, _roomId);
                }
            }
            catch (FaultException<ChatFault>)
            {
                // The service records this rejection; local cleanup continues.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The request to leave the lobby chat failed.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "Leaving the lobby chat exceeded the time limit.");
            }
            finally
            {
                CloseServiceClient();
                _isJoined = false;
            }
        }

        private bool SaveChatConnection()
        {
            AuthenticationPlayerSession playerSession;
            PreinitiationLobby lobby;

            try
            {
                playerSession = PlayerSessionContext.GetSession();
                lobby = LobbyContext.GetLobby();
            }
            catch (NullReferenceException nullReferenceException)
            {
                ApplicationLogger.LogError(nullReferenceException, "The player session or lobby is unavailable for chat.");

                return false;
            }

            if (String.IsNullOrWhiteSpace(playerSession.SessionId))
            {
                ApplicationLogger.LogWarning("The player session does not contain a session ID.");

                return false;
            }

            if (String.IsNullOrWhiteSpace(lobby.RoomId))
            {
                ApplicationLogger.LogWarning("The current lobby does not contain a room ID.");

                return false;
            }

            _sessionId = playerSession.SessionId;
            _roomId = lobby.RoomId;

            return true;
        }

        private bool IsJoined()
        {
            bool isJoined = _isJoined && _chatClient != null && _chatClient.IsOpen;

            return isJoined;
        }

        private void OnMessageReceived(ChatMessage message)
        {
            Action<ChatMessage> messageReceivedHandler = MessageReceived;

            if (messageReceivedHandler != null)
            {
                messageReceivedHandler.Invoke(message);
            }
        }

        private void OnLobbyChatClosed()
        {
            Action lobbyChatClosedHandler = LobbyChatClosed;

            if (lobbyChatClosedHandler != null)
            {
                lobbyChatClosedHandler.Invoke();
            }
        }

        private void CloseServiceClient()
        {
            IChatClient chatClient = _chatClient;
            _chatClient = null;

            if (chatClient == null)
            {
                return;
            }

            try
            {
                chatClient.Close();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    communicationException, "The chat channel could not close normally.");

                chatClient.Abort();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException, "Closing the chat channel exceeded the time limit.");

                chatClient.Abort();
            }
        }

        private void AbortServiceClient()
        {
            if (_chatClient == null)
            {
                return;
            }

            _chatClient.Abort();
            _chatClient = null;
            _isJoined = false;
        }

        private static IChatClient CreateChatClient(InstanceContext callbackContext)
        {
            return new ChatClient(callbackContext);
        }
    }
}
