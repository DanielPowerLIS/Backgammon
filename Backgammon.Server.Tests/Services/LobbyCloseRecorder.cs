using System;
using System.Collections.Generic;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Lobby;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class LobbyCloseRecorder : IPreinitiationCallback
    {
        public List<LobbyCloseReason> CloseReasons { get; } = new List<LobbyCloseReason>();

        public List<int> UpdatedGuestPlayerIds { get; } = new List<int>();
        public List<(string RoomId, string MatchId)> StartedMatches { get; } = new List<(string, string)>();
        public Exception CloseError { get; set; }
        public Exception UpdateError { get; set; }
        public Exception MatchStartError { get; set; }
        public int MatchStartAttempts { get; private set; }

        public void OnCloseLobby(bool wasKicked, LobbyCloseReason reason)
        {
            if (CloseError != null)
            {
                throw CloseError;
            }
            CloseReasons.Add(reason);
        }

        public void OnLobbyUpdated(Lobby lobby)
        {
            if (UpdateError != null)
            {
                throw UpdateError;
            }
            UpdatedGuestPlayerIds.Add(lobby.GuestPlayerId);
        }

        public void OnMatchStarted(string roomId, string matchId)
        {
            MatchStartAttempts++;
            if (MatchStartError != null)
            {
                throw MatchStartError;
            }
            StartedMatches.Add((roomId, matchId));
        }
    }
}
