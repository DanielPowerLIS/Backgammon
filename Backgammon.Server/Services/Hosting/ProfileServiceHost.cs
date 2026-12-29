using System;
using System.ServiceModel;

using Backgammon.Server.Services.Implementations;

namespace Backgammon.Server.Services.Hosting
{
    internal class ProfileServiceHost
    {
        private readonly ICommunicationObject _serviceHost;

        public ProfileServiceHost(Func<Type, ICommunicationObject> createHost)
        {
            _serviceHost = createHost(typeof(ProfileService));
        }

        public void Open()
        {
            _serviceHost.Open();
        }

        public void Close() 
        {
            try
            {
                if (_serviceHost.State == CommunicationState.Faulted)
                {
                    _serviceHost.Abort();
                }
                else
                {
                    _serviceHost.Close();
                }
            }
            finally 
            {
                if(_serviceHost.State != CommunicationState.Closed)
                {
                    _serviceHost.Abort();
                }

            }
        }
    }
}
