using System;

namespace Backgammon.Server.SupportServices.Exceptions
{
    internal sealed class FriendRequestRejectedException : Exception
    {
        public string ErrorCode { get; }

        public FriendRequestRejectedException(string errorCode) : base(errorCode)
        {
            ErrorCode = errorCode;
        }
    }
}
