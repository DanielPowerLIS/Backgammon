using System;
using System.IO;
using System.ServiceModel;

using log4net.Config;

using Backgammon.Server.Services.Hosting;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server
{
    internal class Program
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Program));

        private static void Main()
        {
            ConfigureLogging();
            ApplicationLogger.LogInformation("Server logging initialized.");

            try
            {
                RunServer(CreateServiceHost, WaitForExit);
            }
            catch (Exception serverException)
            {
                ApplicationLogger.LogFatal(
                    serverException,
                    "An unrecoverable failure prevented the server from continuing.");

                throw;
            }
        }

        internal static void RunServer(Func<Type, ICommunicationObject> createHost, Action waitForExit)
        {
            var guestAccessServiceHost = new GuestAccessServiceHost(createHost);

            try
            {
                guestAccessServiceHost.Open();

                RunCoreServices(createHost, waitForExit);
            }
            finally
            {
                guestAccessServiceHost.Close();
            }
        }

        private static void RunCoreServices(Func<Type, ICommunicationObject> createHost, Action waitForExit)
        {
            var leaderboardServiceHost = new LeaderboardServiceHost(createHost);
            var authenticationServiceHost = new AuthenticationServiceHost(createHost);
            var logOutServiceHost = new LogOutServiceHost(createHost);
            var profileServiceHost = new ProfileServiceHost(createHost);
            var preinitiationServiceHost = new PreinitiationServiceHost(createHost);
            var chatServiceHost = new ChatServiceHost(createHost);
            var lobbyServiceHost = new LobbyServiceHost(createHost);
            var matchServiceHost = new MatchServiceHost(createHost);
            var gameServiceHost = new GameServiceHost(createHost);
            var friendServiceHost = new FriendServiceHost(createHost);
            var invitationServiceHost = new InvitationServiceHost(createHost);

            try
            {
                leaderboardServiceHost.Open();
                authenticationServiceHost.Open();
                logOutServiceHost.Open();
                profileServiceHost.Open();
                preinitiationServiceHost.Open();
                chatServiceHost.Open();
                lobbyServiceHost.Open();
                matchServiceHost.Open();
                gameServiceHost.Open();
                friendServiceHost.Open();
                invitationServiceHost.Open();

                RunRegistrationService(createHost, waitForExit);
            }
            finally
            {
                CloseServiceHosts(new Action[]
                {
                    invitationServiceHost.Close,
                    gameServiceHost.Close,
                    lobbyServiceHost.Close,
                    chatServiceHost.Close,
                    preinitiationServiceHost.Close,
                    profileServiceHost.Close,
                    logOutServiceHost.Close,
                    authenticationServiceHost.Close,
                    leaderboardServiceHost.Close,
                    matchServiceHost.Close,
                    friendServiceHost.Close
                });
            }
        }

        private static void CloseServiceHosts(
            Action[] closeOperations, int operationIndex = 0)
        {
            if (operationIndex >= closeOperations.Length)
            {
                return;
            }

            try
            {
                closeOperations[operationIndex]();
            }
            finally
            {
                CloseServiceHosts(closeOperations, operationIndex + 1);
            }
        }

        private static void ConfigureLogging()
        {
            string configurationPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "log4net.config");

            var configurationFile = new FileInfo(configurationPath);

            XmlConfigurator.Configure(configurationFile);
        }

        private static void RunRegistrationService(Func<Type, ICommunicationObject> createHost, Action waitForExit)
        {
            var registrationServiceHost = new RegistrationServiceHost(createHost);

            try
            {
                registrationServiceHost.Open();

                waitForExit();
            }
            finally
            {
                registrationServiceHost.Close();
            }
        }

        private static ICommunicationObject CreateServiceHost(Type serviceType)
        {
            return new ServiceHost(serviceType);
        }

        private static void WaitForExit()
        {
            Console.WriteLine("Press ENTER to stop the server.");
            Console.ReadLine();
        }
    }
}
