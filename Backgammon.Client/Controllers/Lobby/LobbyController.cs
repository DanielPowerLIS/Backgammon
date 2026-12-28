using System;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.PreinitiationReference;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Controllers.Lobby
{
    internal class LobbyController
    {

        public event Action LobbyUpdated;

        public event Action<LobbyCloseReason> LobbyClosed;

        private readonly LobbyClient _lobbyClient;

        public LobbyController()
        {
            _lobbyClient = new LobbyClient();
        }

        public async Task LeaveLobbyAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;

            PreinitiationLobby lobby = LobbyContext.GetLobby();
            string roomId = lobby.RoomId;

            await _lobbyClient.LeaveLobbyAsync(sessionId, roomId);

            LobbyContext.ClearLobby();
        }

        public async Task LeaveRecoveredLobbyAsync(string roomId)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;

            await _lobbyClient.LeaveLobbyAsync(sessionId, roomId);
        }

        public async Task KickGuestAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;

            PreinitiationLobby lobby = LobbyContext.GetLobby();
            string roomId = lobby.RoomId;

            await _lobbyClient.KickGuestAsync(sessionId, roomId);
        }

        public void StartListening()
        {
            LobbyContext.LobbyUpdated -= OnLobbyUpdated;
            LobbyContext.LobbyUpdated += OnLobbyUpdated;

            LobbyContext.LobbyClosed -= OnLobbyClosed;
            LobbyContext.LobbyClosed += OnLobbyClosed;
        }

        public void StopListening()
        {
            LobbyContext.LobbyUpdated -= OnLobbyUpdated;
            LobbyContext.LobbyClosed -= OnLobbyClosed;
        }

        public string GetHostUsername()
        {
            PreinitiationLobby lobby = LobbyContext.GetLobby();
            string hostUsername = lobby.HostUsername;

            return hostUsername;
        }

        public string GetGuestUsername()
        {
            PreinitiationLobby lobby = LobbyContext.GetLobby();
            string guestUsername = lobby.GuestUsername;

            return guestUsername;
        }

        public string GetRoomCode()
        {
            PreinitiationLobby lobby = LobbyContext.GetLobby();
            string roomCode = lobby.RoomId;

            return roomCode;
        }

        public void ClearLobby()
        {
            LobbyContext.ClearLobby();
        }

        private void OnLobbyUpdated()
        {
            Action lobbyUpdatedHandler = LobbyUpdated;

            if (lobbyUpdatedHandler != null)
            {
                lobbyUpdatedHandler.Invoke();
            }
        }

        private void OnLobbyClosed(LobbyCloseReason reason)
        {
            Action<LobbyCloseReason> lobbyClosedHandler = LobbyClosed;

            if (lobbyClosedHandler != null)
            {
                lobbyClosedHandler.Invoke(reason);
            }
        }

        public byte[] GetHostAvatarBytes()
        {
            PreinitiationLobby lobby = LobbyContext.GetLobby();
            byte[] avatarBytes = lobby.HostAvatarBytes;

            if (avatarBytes == null)
            {
                avatarBytes = new byte[0];
            }

            return avatarBytes;
        }

        public byte[] GetGuestAvatarBytes()
        {
            PreinitiationLobby lobby = LobbyContext.GetLobby();
            byte[] avatarBytes = lobby.GuestAvatarBytes;

            if (avatarBytes == null)
            {
                avatarBytes = new byte[0];
            }

            return avatarBytes;
        }
    }
}
