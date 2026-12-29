using System;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class MatchServiceTests : LobbyTestBase
    {
        [TestMethod]
        public void StartMatch_HostWithGuest_AssignsRoomParticipants()
        {
            TestRoom.JoinGuest();
            var service = new MatchService();
            var expected = (TestRoom.Host.Session.PlayerId, TestRoom.Guest.Session.PlayerId);

            MatchSession match = service.StartMatch(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            Assert.AreEqual(expected, (match.HostPlayerId, match.GuestPlayerId));
        }

        [TestMethod]
        public void StartMatch_HostWithoutGuest_ReturnsMatchUnavailable()
        {
            var service = new MatchService();
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string errorCode = GetFaultCode(
                () => service.StartMatch(sessionId, roomId));

            Assert.AreEqual(ErrorCodes.MatchUnavailable, errorCode);
        }

        [TestMethod]
        public void StartMatch_RequestFromGuest_ReturnsAccessDenied()
        {
            TestRoom.JoinGuest();
            var service = new MatchService();
            string guestSessionId = TestRoom.Guest.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string errorCode = GetFaultCode(
                () => service.StartMatch(guestSessionId, roomId));

            Assert.AreEqual(ErrorCodes.AccessDenied, errorCode);
        }

        [TestMethod]
        public void JoinMatch_GuestWithValidIdentifiers_ReturnsActiveMatch()
        {
            MatchSession started = CreateMatchWithGuest();
            var service = new MatchService();
            string guestSessionId = TestRoom.Guest.Session.SessionId;

            MatchSession joined = service.JoinMatch(guestSessionId, started.RoomId, started.MatchId);

            Assert.AreEqual(started.MatchId, joined.MatchId);
        }

        [TestMethod]
        public void JoinMatch_PlayerOutsideMatch_ReturnsAccessDenied()
        {
            MatchSession started = CreateMatchWithGuest();
            var service = new MatchService();
            string outsiderSessionId = TestRoom.CreatePlayer().Session.SessionId;
            string roomId = started.RoomId;
            string matchId = started.MatchId;

            string errorCode = GetFaultCode(
                () => service.JoinMatch(outsiderSessionId, roomId, matchId));

            Assert.AreEqual(ErrorCodes.AccessDenied, errorCode);
        }

        [TestMethod]
        public void JoinMatch_WrongMatchId_ReturnsMatchUnavailable()
        {
            MatchSession started = CreateMatchWithGuest();
            var service = new MatchService();
            string guestSessionId = TestRoom.Guest.Session.SessionId;
            string roomId = started.RoomId;
            string wrongMatchId = Guid.NewGuid().ToString();

            string errorCode = GetFaultCode(
                () => service.JoinMatch(guestSessionId, roomId, wrongMatchId));

            Assert.AreEqual(ErrorCodes.MatchUnavailable, errorCode);
        }

        [TestMethod]
        public void JoinMatch_PreparationExpired_ReturnsPreparationTimedOut()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            LobbyManager.CloseRoomIfPreparationExpired(match);
            var service = new MatchService();
            string guestSessionId = TestRoom.Guest.Session.SessionId;
            string roomId = match.Session.RoomId;
            string matchId = match.Session.MatchId;

            string errorCode = GetFaultCode(
                () => service.JoinMatch(guestSessionId, roomId, matchId));

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, errorCode);
        }

        [TestMethod]
        public void StartMatch_MissingRoomCode_ReturnsInvalidRequest()
        {
            var service = new MatchService();

            string code = GetFaultCode(() => service.StartMatch(TestRoom.Host.Session.SessionId, " "));

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        [TestMethod]
        public void FindActiveMatch_GuestHasMatch_DoesNotOfferResume()
        {
            var service = new MatchService();
            CreateMatchWithGuest();

            MatchSession found = service.FindActiveMatch(TestRoom.Guest.Session.SessionId);

            Assert.IsNull(found);
        }

        [TestMethod]
        public void FindActiveMatch_NoValidSession_ReturnsSessionExpired()
        {
            var service = new MatchService();

            string code = GetFaultCode(() => service.FindActiveMatch(null));

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        private static string GetFaultCode(Action operation)
        {
            try
            {
                operation();
            }
            catch (FaultException<MatchFault> fault) when (fault.GetType() == typeof(FaultException<MatchFault>))
            {
                return fault.Detail?.ErrorCode;
            }

            return null;
        }

        private MatchSession CreateMatchWithGuest()
        {
            TestRoom.JoinGuest();
            return MatchManager.CreateMatch(TestRoom.Host.Session.PlayerId, TestRoom.RoomId);
        }
    }
}
