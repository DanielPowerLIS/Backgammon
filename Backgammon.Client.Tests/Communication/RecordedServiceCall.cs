using System;
using System.Threading.Tasks;

namespace Backgammon.Client.Tests.Communication
{
    internal abstract class RecordedServiceCall
    {
        public object Response { get; set; }
        public Exception OperationError { get; set; }
        public object[] Call { get; private set; }

        protected Task<T> Respond<T>(params object[] call)
        {
            Call = call;
            return OperationError == null ? Task.FromResult((T)Response) : Task.FromException<T>(OperationError);
        }

        protected Task Respond(params object[] call)
        {
            Call = call;
            return OperationError == null ? Task.CompletedTask : Task.FromException(OperationError);
        }

        protected T RespondSynchronously<T>(params object[] call)
        {
            RespondSynchronously(call);
            return (T)Response;
        }

        protected void RespondSynchronously(params object[] call)
        {
            Call = call;
            if (OperationError != null)
            {
                throw OperationError;
            }
        }
    }
}
