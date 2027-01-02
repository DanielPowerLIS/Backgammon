using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.ServiceModel;
using System.Threading;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Manager
{
    internal class PlayerSessionManager
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(PlayerSessionManager));

        private static readonly TimeSpan SessionInactivityTimeout = TimeSpan.FromMinutes(30);

        private static readonly ConcurrentDictionary<string, PlayerSession> ActiveSessions =
            new ConcurrentDictionary<string, PlayerSession>();

        private static readonly object RegisteredSessionQueue = new object();

        private static readonly int SessionTokenLength = 32;

        private static int _lastGuestPlayerId = 0;

        public PlayerSession CreateSession(int playerId, string playerUsername)
        {
            PlayerSession playerSession = CreatePlayerSession(playerId, playerUsername, false);

            return playerSession;
        }

        public PlayerSession CreateGuestSession()
        {
            var usernameGenerator = new GuestUsernameGenerator();

            string guestUsername = usernameGenerator.Generate();

            int guestPlayerId = Interlocked.Decrement(ref _lastGuestPlayerId);

            PlayerSession guestSession = CreatePlayerSession(guestPlayerId, guestUsername, true);

            return guestSession;
        }

        public void RemoveSession(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return;
            }

            PlayerSession storedSession;

            try
            {
                storedSession = FindSavedSession(sessionId);
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Session removal was skipped because the session is no longer available.");

                return;
            }

            lock (storedSession.Queue)
            {
                RemoveSavedSession(sessionId);
            }
        }

        public PlayerSession GetSession(string sessionId, bool registerActivity)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                throw new UnauthorizedAccessException();
            }

            PlayerSession storedSession = FindSavedSession(sessionId);

            lock (storedSession.Queue)
            {
                FindSavedSession(sessionId);

                DateTime currentTimeUtc = DateTime.UtcNow;

                ValidateExpiration(storedSession, currentTimeUtc);

                if (registerActivity)
                {
                    storedSession.ExpiresAtUtc = currentTimeUtc.Add(SessionInactivityTimeout);
                }

                PlayerSession sessionCopy = CopySession(storedSession);

                return sessionCopy;
            }
        }

        public int GetProfileId(string sessionId)
        {
            try
            {
                PlayerSession activeSession = GetSession(sessionId, true);

                int profileId = activeSession.PlayerId;

                return profileId;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Profile access was rejected because the session is unavailable or expired. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreatePlayerSessionFault(ErrorCodes.SessionExpired);
            }
        }

        private PlayerSession FindSavedSession(string sessionId)
        {
            try
            {
                PlayerSession storedSession = ActiveSessions[sessionId];

                if (storedSession == null)
                {
                    throw new UnauthorizedAccessException();
                }

                return storedSession;
            }
            catch (KeyNotFoundException sessionException)
            {
                throw new UnauthorizedAccessException("The session is unavailable.", sessionException);
            }
        }

        private void SaveSession(PlayerSession playerSession)
        {
            PlayerSession storedSession = CopySession(playerSession);

            bool sessionStored = ActiveSessions.TryAdd(storedSession.SessionId, storedSession);

            while (!sessionStored)
            {
                storedSession.SessionId = CreateSessionId();

                sessionStored = ActiveSessions.TryAdd(storedSession.SessionId, storedSession);
            }

            playerSession.SessionId = storedSession.SessionId;
        }

        private PlayerSession CreatePlayerSession(int playerId, string playerUsername, bool isGuest)
        {
            RemoveExpiredSessions();

            var playerSession = new PlayerSession
            {
                SessionId = CreateSessionId(),
                PlayerId = playerId,
                Username = playerUsername,
                IsGuest = isGuest,
                ExpiresAtUtc = DateTime.UtcNow.Add(SessionInactivityTimeout),
                IsPlaying = false
            };

            if (isGuest)
            {
                SaveSession(playerSession);
            }
            else
            {
                SaveRegisteredSession(playerSession);
            }

            return playerSession;
        }

        private void SaveRegisteredSession(PlayerSession playerSession)
        {
            lock (RegisteredSessionQueue)
            {
                foreach (PlayerSession previousSession in ActiveSessions.Values)
                {
                    if (previousSession.IsGuest ||
                        previousSession.PlayerId != playerSession.PlayerId)
                    {
                        continue;
                    }

                    lock (previousSession.Queue)
                    {
                        bool removed = RemoveSavedSession(previousSession.SessionId);

                        if (removed)
                        {
                            ApplicationLogger.LogInformation(
                                "The previous session for player {0} was replaced.",
                                playerSession.PlayerId);
                        }
                    }
                }

                SaveSession(playerSession);
            }
        }

        private bool RemoveSavedSession(string sessionId)
        {
            IDictionary<string, PlayerSession> sessions = ActiveSessions;

            bool sessionRemoved = sessions.Remove(sessionId);

            return sessionRemoved;
        }

        private void RemoveExpiredSessions()
        {
            foreach (PlayerSession storedSession in ActiveSessions.Values)
            {
                lock (storedSession.Queue)
                {
                    DateTime currentTimeUtc = DateTime.UtcNow;

                    if (storedSession.ExpiresAtUtc <= currentTimeUtc)
                    {
                        RemoveSavedSession(storedSession.SessionId);
                    }
                }
            }
        }

        private void ValidateExpiration(PlayerSession storedSession, DateTime currentTimeUtc)
        {
            if (storedSession.ExpiresAtUtc <= currentTimeUtc)
            {
                RemoveSavedSession(storedSession.SessionId);

                throw new UnauthorizedAccessException();
            }
        }

        private PlayerSession CopySession(PlayerSession sourceSession)
        {
            var sessionCopy = new PlayerSession
            {
                SessionId = sourceSession.SessionId,
                PlayerId = sourceSession.PlayerId,
                Username = sourceSession.Username,
                IsGuest = sourceSession.IsGuest,
                ExpiresAtUtc = sourceSession.ExpiresAtUtc,
                IsPlaying = sourceSession.IsPlaying
            };

            return sessionCopy;
        }

        private string CreateSessionId()
        {
            byte[] sessionToken = new byte[SessionTokenLength];

            using (RandomNumberGenerator tokenGenerator = RandomNumberGenerator.Create())
            {
                tokenGenerator.GetBytes(sessionToken);
            }

            string sessionId = Convert.ToBase64String(sessionToken);

            return sessionId;
        }

        public bool IsPlayerOnline(int playerId)
        {
            bool isOnline = false;
            DateTime currentTimeUtc = DateTime.UtcNow;

            foreach(PlayerSession session in ActiveSessions.Values)
            {
                lock(session.Queue)
                {
                    if (session.PlayerId == playerId && session.ExpiresAtUtc > currentTimeUtc)
                    {
                        isOnline = true;
                    }

                    if (isOnline)
                    {
                        break;
                    }
                }
            }

            return isOnline;
        }

        private FaultException<PlayerProfileFault> CreatePlayerSessionFault(
            string errorCode)
        {
            var profileFault = new PlayerProfileFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<PlayerProfileFault>(profileFault);

            return faultException;
        }
    }
}
