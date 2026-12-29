using System;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.MatchReference;

namespace Backgammon.Client.Controllers.Match
{
    internal class MatchController
    {
        private readonly Func<string, Task<MatchSession>> _findActiveMatch;
        private readonly Func<string, string, Task<MatchSession>> _startMatch;
        private readonly Func<string, string, string, Task<MatchSession>> _joinMatch;

        public MatchController()
            : this(new MatchClient())
        {
        }

        private MatchController(MatchClient client)
            : this(client.FindActiveMatchAsync, client.StartMatchAsync, client.JoinMatchAsync)
        {
        }

        internal MatchController(Func<string, Task<MatchSession>> findActiveMatch,
            Func<string, string, Task<MatchSession>> startMatch, Func<string, string, string, Task<MatchSession>> joinMatch)
        {
            _findActiveMatch = findActiveMatch;
            _startMatch = startMatch;
            _joinMatch = joinMatch;
        }

        public async Task<MatchSession> FindActiveMatchAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            MatchSession matchSession = await _findActiveMatch(sessionId);

            return matchSession;
        }
        public async Task<MatchSession> StartMatchAsync()
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            string roomId = LobbyContext.GetLobby().RoomId;


            MatchSession matchSession = await _startMatch(sessionId, roomId);

            return matchSession;
        }

        public bool CanStartMatch()
        {
            int playerId = PlayerSessionContext.GetSession().PlayerId;
            var lobby = LobbyContext.GetLobby();

            bool isHost = lobby.HostPlayerId == playerId;
            bool hasGuest = lobby.GuestPlayerId != 0;
            bool canStartMatch = isHost && hasGuest;

            return canStartMatch;
        }

        public bool IsLobbyHost()
        {
            int playerId = PlayerSessionContext.GetSession().PlayerId;
            int hostPlayerId = LobbyContext.GetLobby().HostPlayerId;
            bool isLobbyHost = playerId == hostPlayerId;

            return isLobbyHost;
        }

        public async Task<MatchSession> JoinMatchAsync(string roomId, string matchId)
        {
            string sessionId = PlayerSessionContext.GetSession().SessionId;
            MatchSession matchSession = await _joinMatch(sessionId, roomId, matchId);

            return matchSession;
        }
    }
}
