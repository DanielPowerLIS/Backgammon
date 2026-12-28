using System;

using Backgammon.Client.PreinitiationReference;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Controllers.Lobby
{
    internal static class LobbyContext
    {
        private static string _pendingRoomId = string.Empty;
        private static string _pendingMatchId = string.Empty;

        private static PreinitiationLobby _currentLobby;

        public static Entrance Queue { get; } = new Entrance();

        public static event Action LobbyUpdated;

        public static event Action<LobbyCloseReason> LobbyClosed;

        public static void SaveLobby(PreinitiationLobby lobby)
        {
            if (lobby == null)
            {
                throw new ArgumentNullException(nameof(lobby));
            }

            _currentLobby = lobby;

            LobbyChanged();
        }

        public static PreinitiationLobby GetLobby()
        {
            if (_currentLobby == null)
            {
                throw new NullReferenceException("No Lobby has been stored.");
            }

            return _currentLobby;
        }

        public static void CloseLobby(LobbyCloseReason reason)
        {
            Action<LobbyCloseReason> lobbyClosedHandler = LobbyClosed;

            if (lobbyClosedHandler != null)
            {
                lobbyClosedHandler.Invoke(reason);
            }
        }

        public static void RegisterMatchStarted(string roomId, string matchId)
        {
            lock (Queue)
            {
                _pendingRoomId = roomId;
                _pendingMatchId = matchId;
            }

            LobbyChanged();
        }

        public static string ConsumePendingMatchId(string roomId)
        {
            lock (Queue)
            {
                bool sameRoom = string.Equals(_pendingRoomId, roomId, StringComparison.Ordinal);

                bool hasPendingMatch = !string.IsNullOrWhiteSpace(_pendingMatchId);

                if (!sameRoom || !hasPendingMatch)
                {
                    return string.Empty;
                }

                string matchId = _pendingMatchId;

                _pendingRoomId = string.Empty;
                _pendingMatchId = string.Empty;

                return matchId;
            }
        }

        public static void ClearLobby()
        {
            lock (Queue)
            {
                _pendingRoomId = string.Empty;
                _pendingMatchId = string.Empty;
                _currentLobby = null;
            }
        }

        private static void LobbyChanged()
        {
            Action lobbyUpdatedHandler = LobbyUpdated;

            if (lobbyUpdatedHandler != null)
            {
                lobbyUpdatedHandler.Invoke();
            }
        }
    }
}
