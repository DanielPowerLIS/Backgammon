using System;
using System.ServiceModel;

namespace Backgammon.Server.Tests.Services
{
    internal static class ServiceFaultCode
    {
        public static string Read<TDetail>(Action operation, Func<TDetail, string> selectCode)
            where TDetail : class
        {
            try
            {
                operation();
            }
            catch (FaultException<TDetail> fault) when (fault.GetType() == typeof(FaultException<TDetail>))
            {
                return fault.Detail == null ? null : selectCode(fault.Detail);
            }

            return null;
        }
    }
}
