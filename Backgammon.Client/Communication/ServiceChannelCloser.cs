using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Settings.Logging;

namespace Backgammon.Client.Communication
{
    internal static class ServiceChannelCloser
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(ServiceChannelCloser));

        public static async Task<TResult> InvokeAsync<TService, TResult>(
            Func<(TService Service, ICommunicationObject Channel)> connect, Func<TService, Task<TResult>> operation)
        {
            var (service, channel) = connect();
            try
            {
                TResult result = await operation(service);
                await CloseChannelAsync(channel);
                return result;
            }
            finally
            {
                AbortIfNeeded(channel);
            }
        }

        public static async Task InvokeAsync<TService>(
            Func<(TService Service, ICommunicationObject Channel)> connect, Func<TService, Task> operation)
        {
            var (service, channel) = connect();
            try
            {
                await operation(service);
                await CloseChannelAsync(channel);
            }
            finally
            {
                AbortIfNeeded(channel);
            }
        }

        public static async Task CloseChannelAsync(
            ICommunicationObject communicationChannel)
        {
            try
            {
                await Task.Factory.FromAsync(
                    communicationChannel.BeginClose,
                    communicationChannel.EndClose,
                    null);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    communicationException,
                    "Service response received, but a communication failure prevented the channel from closing.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException,
                    "Service response received, but channel closure exceeded the time limit.");
            }
        }

        public static async Task<TResult> InvokeDuplexAsync<TResult>(
            ICommunicationObject channel, Func<Task<TResult>> operation)
        {
            try
            {
                return await operation();
            }
            finally
            {
                AbortFaultedChannel(channel);
            }
        }

        public static void CloseDuplexChannel(ICommunicationObject channel)
        {
            try
            {
                if (channel.State != CommunicationState.Faulted)
                {
                    channel.Close();
                }
            }
            finally
            {
                AbortIfNeeded(channel);
            }
        }

        public static void AbortFaultedChannel(ICommunicationObject channel)
        {
            if (channel.State == CommunicationState.Faulted)
            {
                channel.Abort();
            }
        }

        public static void AbortIfNeeded(ICommunicationObject channel)
        {
            if (channel.State != CommunicationState.Closed)
            {
                channel.Abort();
            }
        }
    }
}
