using System;

using Backgammon.Client.AuthenticationReference;

namespace Backgammon.Client.Controllers.Session
{
    internal static class PlayerSessionContext
    {
        private static PlayerSession _currentSession;

        internal static event Action<PlayerSession> SessionSaved;
        internal static event Action SessionCleared;

        public static void SaveSession(PlayerSession playerSession)
        {
            if (playerSession == null)
            {
                throw new ArgumentNullException(nameof(playerSession));
            }

            _currentSession = playerSession;

            Action<PlayerSession> handler = SessionSaved;

            if (handler != null)
            {
                handler.Invoke(playerSession);
            }
        }

        public static PlayerSession GetSession()
        {
            if (!TryGetSession(out PlayerSession session))
            {
                throw new NullReferenceException("No player session has been stored.");
            }

            return session;
        }

        public static bool TryGetSession(out PlayerSession session)
        {
            session = _currentSession;
            bool hasSession = session != null;
            return hasSession;
        }

        public static void ClearSession()
        {
            _currentSession = null;

            Action handler = SessionCleared;

            if (handler != null)
            {
                handler.Invoke();
            }
        }
    }
}
