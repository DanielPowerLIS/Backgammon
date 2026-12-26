using System;

namespace Backgammon.Server.SupportServices.Exceptions
{
    public class AccountCodeUnavailableException : Exception
    {
        public AccountCodeUnavailableException(string message) : base(message)
        {
        }
    }
}
