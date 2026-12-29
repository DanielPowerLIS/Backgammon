using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Implementations;

namespace Backgammon.Server.Tests.Services.Hosting
{
    [TestClass]
    public sealed class ServerHostLifecycleTests
    {
        private static readonly Type[] StartupOrder =
        {
            typeof(GuestAccessService), typeof(LeaderboardService), typeof(AuthenticationService),
            typeof(LogOutService), typeof(ProfileService), typeof(PreinitiationService), typeof(ChatService),
            typeof(LobbyService), typeof(MatchService), typeof(GameService), typeof(FriendService),
            typeof(InvitationService), typeof(RegistrationService)
        };

        private static readonly Type[] ShutdownOrder =
        {
            typeof(RegistrationService), typeof(InvitationService), typeof(GameService), typeof(LobbyService),
            typeof(ChatService), typeof(PreinitiationService), typeof(ProfileService), typeof(LogOutService),
            typeof(AuthenticationService), typeof(LeaderboardService), typeof(MatchService), typeof(FriendService),
            typeof(GuestAccessService)
        };

        [TestMethod]
        [TestCategory("Normal")]
        public void RunServer_AllHostsOpen_WaitsThenClosesRegisteredServicesInOrder()
        {
            var runtime = new ServerRunRecorder();

            Program.RunServer(runtime.CreateHost, runtime.Wait);

            var expected = StartupOrder.Select(type => ("Open", type))
                .Append(("Wait", (Type)null))
                .Concat(ShutdownOrder.Select(type => ("Close", type)));
            Assert.AreSequenceEqual(expected, runtime.Events);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(typeof(GuestAccessService))]
        [DataRow(typeof(LeaderboardService))]
        [DataRow(typeof(AuthenticationService))]
        [DataRow(typeof(LogOutService))]
        [DataRow(typeof(ProfileService))]
        [DataRow(typeof(PreinitiationService))]
        [DataRow(typeof(ChatService))]
        [DataRow(typeof(LobbyService))]
        [DataRow(typeof(MatchService))]
        [DataRow(typeof(GameService))]
        [DataRow(typeof(FriendService))]
        [DataRow(typeof(InvitationService))]
        [DataRow(typeof(RegistrationService))]
        public void RunServer_HostFailsToOpen_ReportsErrorAndReleasesCreatedHosts(Type failedService)
        {
            var failure = new CommunicationException("The service could not open.");
            var runtime = new ServerRunRecorder { OpenFailure = (failedService, failure) };

            Exception reportedError = runtime.RunAndReadFailure<CommunicationException>();

            var expectedOpens = StartupOrder.Take(Array.IndexOf(StartupOrder, failedService) + 1);
            Assert.AreEqual((failure, false, true, 1, true),
                (reportedError, runtime.Waited, runtime.AllHostsClosed, runtime.AbortCount(failedService),
                    expectedOpens.SequenceEqual(runtime.OpenedServices)));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(typeof(GuestAccessService))]
        [DataRow(typeof(LeaderboardService))]
        [DataRow(typeof(AuthenticationService))]
        [DataRow(typeof(LogOutService))]
        [DataRow(typeof(ProfileService))]
        [DataRow(typeof(PreinitiationService))]
        [DataRow(typeof(ChatService))]
        [DataRow(typeof(LobbyService))]
        [DataRow(typeof(MatchService))]
        [DataRow(typeof(GameService))]
        [DataRow(typeof(FriendService))]
        [DataRow(typeof(InvitationService))]
        [DataRow(typeof(RegistrationService))]
        public void RunServer_HostCloseTimesOut_AbortsItAndContinuesShutdown(Type failedService)
        {
            var failure = new TimeoutException("The service could not close gracefully.");
            var runtime = new ServerRunRecorder { CloseFailure = (failedService, failure) };

            Exception reportedError = runtime.RunAndReadFailure<TimeoutException>();

            Assert.AreEqual((failure, true, true, 1, true),
                (reportedError, runtime.Waited, runtime.AllHostsClosed, runtime.AbortCount(failedService),
                    ShutdownOrder.SequenceEqual(runtime.CloseAttempts)));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RunServer_CoreHostFactoryFails_StillClosesGuestEndpoint()
        {
            var failure = new InvalidOperationException("The host configuration could not be loaded.");
            var runtime = new ServerRunRecorder { FactoryFailure = (typeof(ChatService), failure) };

            Exception reportedError = runtime.RunAndReadFailure<InvalidOperationException>();

            Assert.AreEqual((failure, false, typeof(GuestAccessService), typeof(GuestAccessService)),
                (reportedError, runtime.Waited, runtime.OpenedServices.Single(), runtime.CloseAttempts.Single()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RunServer_ShutdownSignalFails_ClosesEveryService()
        {
            var failure = new InvalidOperationException("The shutdown signal could not be read.");
            var runtime = new ServerRunRecorder { WaitFailure = failure };

            Exception reportedError = runtime.RunAndReadFailure<InvalidOperationException>();

            Assert.AreEqual((failure, true, true), (reportedError, runtime.Waited, runtime.AllHostsClosed));
        }

        private sealed class ServerRunRecorder
        {
            private readonly Dictionary<Type, RecordingHost> _hosts = new Dictionary<Type, RecordingHost>();

            public List<(string Operation, Type Service)> Events { get; } = new List<(string, Type)>();
            public (Type Service, Exception Error) FactoryFailure { get; set; }
            public (Type Service, Exception Error) OpenFailure { get; set; }
            public (Type Service, Exception Error) CloseFailure { get; set; }
            public Exception WaitFailure { get; set; }
            public bool Waited { get; private set; }
            public bool AllHostsClosed => _hosts.Values.All(host => host.State == CommunicationState.Closed);

            public IEnumerable<Type> OpenedServices =>
                Events.Where(entry => entry.Operation == "Open").Select(entry => entry.Service);

            public IEnumerable<Type> CloseAttempts =>
                Events.Where(entry => entry.Operation == "Close").Select(entry => entry.Service);

            public int AbortCount(Type service) =>
                Events.Count(entry => entry.Operation == "Abort" && entry.Service == service);

            public ICommunicationObject CreateHost(Type service)
            {
                if (service == FactoryFailure.Service)
                {
                    throw FactoryFailure.Error;
                }

                var host = new RecordingHost(service, Events)
                {
                    OpenError = service == OpenFailure.Service ? OpenFailure.Error : null,
                    CloseError = service == CloseFailure.Service ? CloseFailure.Error : null
                };
                _hosts.Add(service, host);
                return host;
            }

            public void Wait()
            {
                Waited = true;
                Events.Add(("Wait", null));
                if (WaitFailure != null)
                {
                    throw WaitFailure;
                }
            }

            public TError RunAndReadFailure<TError>() where TError : Exception
            {
                try
                {
                    Program.RunServer(CreateHost, Wait);
                    return null;
                }
                catch (TError exception)
                {
                    return exception;
                }
            }
        }
    }
}
