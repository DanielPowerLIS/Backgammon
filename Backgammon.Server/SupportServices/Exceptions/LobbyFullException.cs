using System;

namespace Backgammon.Server.SupportServices.Exceptions
{
    internal class LobbyFullException : ArgumentException
    {
        public LobbyFullException(string message) : base(message)
        {
        }
    }
}
