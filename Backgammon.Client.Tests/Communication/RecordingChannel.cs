using System;
using System.ServiceModel;
using System.Threading.Tasks;

namespace Backgammon.Client.Tests.Communication
{
    internal sealed class RecordingChannel : ICommunicationObject
    {
        public CommunicationState State { get; set; } = CommunicationState.Opened;
        public Exception CloseError { get; set; }
        public Exception OpenError { get; set; }
        public int OpenCalls { get; private set; }
        public int CloseAttempts { get; private set; }
        public int AbortCalls { get; private set; }

        public void Abort()
        {
            AbortCalls++;
            State = CommunicationState.Closed;
        }

        public IAsyncResult BeginClose(AsyncCallback callback, object state)
        {
            return BeginClose(TimeSpan.Zero, callback, state);
        }

        public IAsyncResult BeginClose(TimeSpan timeout, AsyncCallback callback, object state)
        {
            CloseAttempts++;
            State = CommunicationState.Closing;
            var completion = new TaskCompletionSource<bool>(state);
            completion.SetResult(true);
            callback?.Invoke(completion.Task);
            return completion.Task;
        }

        public void EndClose(IAsyncResult result)
        {
            if (CloseError != null)
            {
                throw CloseError;
            }
            State = CommunicationState.Closed;
        }

        public void Close()
        {
            CloseAttempts++;
            State = CommunicationState.Closing;
            EndClose(null);
        }

        public void Close(TimeSpan timeout) => Close();

        public void Open()
        {
            OpenCalls++;
            if (OpenError != null)
            {
                throw OpenError;
            }
            State = CommunicationState.Opened;
        }

        public void Open(TimeSpan timeout) => Open();
        public IAsyncResult BeginOpen(AsyncCallback callback, object state) => throw new NotSupportedException();
        public IAsyncResult BeginOpen(TimeSpan timeout, AsyncCallback callback, object state) => throw new NotSupportedException();
        public void EndOpen(IAsyncResult result) => throw new NotSupportedException();

        public event EventHandler Closed { add { } remove { } }
        public event EventHandler Closing { add { } remove { } }
        public event EventHandler Faulted { add { } remove { } }
        public event EventHandler Opened { add { } remove { } }
        public event EventHandler Opening { add { } remove { } }
    }
}
