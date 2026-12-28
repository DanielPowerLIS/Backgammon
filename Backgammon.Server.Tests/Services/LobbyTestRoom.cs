using System;
using System.Collections.Generic;
using System.Reflection;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class LobbyTestRoom : IDisposable
    {
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly List<LobbyPlayer> _players = new List<LobbyPlayer>();

        public LobbyPlayer Host { get; }
        public LobbyPlayer Guest { get; }
        public string RoomId { get; }
        public LobbyCloseRecorder HostNotifications { get; } = new LobbyCloseRecorder();
        public LobbyCloseRecorder GuestNotifications { get; } = new LobbyCloseRecorder();

        public LobbyTestRoom()
        {
            Host = CreatePlayer();
            Guest = CreatePlayer();
            RoomId = LobbyManager.CreateRoom(Host, HostNotifications).RoomId;
        }

        public LobbyPlayer CreatePlayer()
        {
            var player = new LobbyPlayer
            {
                Session = _sessions.CreateGuestSession(),
                AvatarBytes = Array.Empty<byte>()
            };

            _players.Add(player);
            return player;
        }

        public void JoinGuest()
        {
            LobbyManager.JoinRoom(Guest, RoomId, GuestNotifications);
        }

        public ActiveMatch CreatePreparation(DateTime deadlineUtc)
        {
            JoinGuest();
            MatchManager.CreateMatch(Host.Session.PlayerId, RoomId);

            // Obtain the match that the production manager registered.
            MethodInfo findMatch = typeof(MatchManager)
                .GetMethod("FindSavedActiveMatch", BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new MissingMethodException(typeof(MatchManager).FullName, "FindSavedActiveMatch");
            var match = (ActiveMatch)findMatch.Invoke(null, new object[] { RoomId });
            match.StopPreparationTimer();
            match.PreparationDeadlineUtc = deadlineUtc;
            return match;
        }

        public void Dispose()
        {
            try
            {
                LobbyManager.LeaveRoomAsHost(Host.Session, RoomId);
            }
            catch (KeyNotFoundException)
            {
                // The test already closed the room.
            }
            finally
            {
                foreach (LobbyPlayer player in _players)
                {
                    _sessions.RemoveSession(player.Session.SessionId);
                }
            }
        }
    }
}
