using System;
using System.Collections.Generic;
using System.ServiceModel;

namespace Backgammon.Server.Tests.Services.Hosting
{
    internal sealed class RecordingHost : ICommunicationObject
    {
        private readonly Type _service;
        private readonly List<(string Operation, Type Service)> _events;

        public RecordingHost(Type service, List<(string Operation, Type Service)> events)
        {
            _service = service;
            _events = events;
        }

        public CommunicationState State { get; private set; } = CommunicationState.Created;
        public Exception OpenError { get; set; }
        public Exception CloseError { get; set; }

        public void Open()
        {
            _events.Add(("Open", _service));
            if (OpenError != null)
            {
                State = CommunicationState.Faulted;
                throw OpenError;
            }

            State = CommunicationState.Opened;
        }

        public void Close()
        {
            _events.Add(("Close", _service));
            State = CommunicationState.Closing;
            if (CloseError != null)
            {
                throw CloseError;
            }

            State = CommunicationState.Closed;
        }

        public void Abort()
        {
            _events.Add(("Abort", _service));
            State = CommunicationState.Closed;
        }

        public void Open(TimeSpan timeout) => Open();
        public void Close(TimeSpan timeout) => Close();

        public IAsyncResult BeginOpen(AsyncCallback callback, object state) => throw new NotSupportedException();
        public IAsyncResult BeginOpen(TimeSpan timeout, AsyncCallback callback, object state) => throw new NotSupportedException();
        public void EndOpen(IAsyncResult result) => throw new NotSupportedException();
        public IAsyncResult BeginClose(AsyncCallback callback, object state) => throw new NotSupportedException();
        public IAsyncResult BeginClose(TimeSpan timeout, AsyncCallback callback, object state) => throw new NotSupportedException();
        public void EndClose(IAsyncResult result) => throw new NotSupportedException();

        public event EventHandler Closed { add { } remove { } }
        public event EventHandler Closing { add { } remove { } }
        public event EventHandler Faulted { add { } remove { } }
        public event EventHandler Opened { add { } remove { } }
        public event EventHandler Opening { add { } remove { } }
    }
}
