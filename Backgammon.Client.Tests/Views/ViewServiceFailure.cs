using System;
using System.ServiceModel;

namespace Backgammon.Client.Tests.Views
{
    public enum ViewServiceFailure
    {
        ServiceFault,
        ConnectionLost,
        Timeout
    }

    internal static class ViewServiceFailureExtensions
    {
        public static Exception CreateException<TFault>(this ViewServiceFailure failure) where TFault : new()
        {
            switch (failure)
            {
                case ViewServiceFailure.ServiceFault:
                    return new FaultException<TFault>(new TFault());
                case ViewServiceFailure.ConnectionLost:
                    return new CommunicationException("Simulated connection error.");
                case ViewServiceFailure.Timeout:
                    return new TimeoutException("Simulated service timeout.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }
    }
}
