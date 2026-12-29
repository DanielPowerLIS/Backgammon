using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.PreinitiationReference;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Callbacks
{
    [TestClass]
    [DoNotParallelize]
    public sealed class PreinitiationCallbackTests
    {
        private const string RoomId = "ABC123";
        private const string OtherRoomId = "DEF456";
        private const string MatchId = "match-1";

        private readonly PreinitiationCallback _callback = new PreinitiationCallback();
        private readonly List<LobbyCloseReason> _closeReasons = new List<LobbyCloseReason>();
        private int _lobbyUpdates;

        [TestInitialize]
        public void SubscribeToLobbyEvents()
        {
            LobbyContext.ClearLobby();
            LobbyContext.LobbyClosed += RecordCloseReason;
            LobbyContext.LobbyUpdated += RecordLobbyUpdate;
        }

        [TestCleanup]
        public void UnsubscribeFromLobbyEvents()
        {
            LobbyContext.LobbyClosed -= RecordCloseReason;
            LobbyContext.LobbyUpdated -= RecordLobbyUpdate;
            LobbyContext.ClearLobby();
        }

        [TestMethod]
        public void OnLobbyUpdated_NewRoomData_StoresLobbyAndNotifiesOnce()
        {
            var lobby = new PreinitiationLobby { RoomId = RoomId };

            _callback.OnLobbyUpdated(lobby);

            Assert.AreEqual((lobby, 1), (LobbyContext.GetLobby(), _lobbyUpdates));
        }

        [TestMethod]
        public void OnCloseLobby_ExplicitTimeout_ReportsPreparationTimedOut()
        {
            _callback.OnCloseLobby(wasKicked: false, reason: LobbyCloseReason.PreparationTimedOut);

            CollectionAssert.AreEqual(new[] { LobbyCloseReason.PreparationTimedOut }, _closeReasons);
        }

        [TestMethod]
        public void OnCloseLobby_UnspecifiedReasonWithKick_ReportsPlayerKicked()
        {
            _callback.OnCloseLobby(wasKicked: true, reason: LobbyCloseReason.Unspecified);

            CollectionAssert.AreEqual(new[] { LobbyCloseReason.PlayerKicked }, _closeReasons);
        }

        [TestMethod]
        public void OnCloseLobby_UnspecifiedReasonWithoutKick_ReportsHostLeft()
        {
            _callback.OnCloseLobby(wasKicked: false, reason: LobbyCloseReason.Unspecified);

            CollectionAssert.AreEqual(new[] { LobbyCloseReason.HostLeft }, _closeReasons);
        }

        [TestMethod]
        public void OnMatchStarted_CurrentRoom_AllowsMatchIdToBeConsumedOnce()
        {
            _callback.OnMatchStarted(RoomId, MatchId);

            string firstRead = LobbyContext.ConsumePendingMatchId(RoomId);
            string secondRead = LobbyContext.ConsumePendingMatchId(RoomId);

            Assert.AreEqual((MatchId, string.Empty), (firstRead, secondRead));
        }

        [TestMethod]
        public void OnMatchStarted_OtherRoomReadsNotification_KeepsPendingMatchForOriginalRoom()
        {
            _callback.OnMatchStarted(RoomId, MatchId);

            string wrongRoomMatch = LobbyContext.ConsumePendingMatchId(OtherRoomId);
            string originalRoomMatch = LobbyContext.ConsumePendingMatchId(RoomId);

            Assert.AreEqual((string.Empty, MatchId), (wrongRoomMatch, originalRoomMatch));
        }

        [TestMethod]
        public void OnMatchStarted_LobbyCleared_DiscardsPendingMatch()
        {
            _callback.OnMatchStarted(RoomId, MatchId);

            LobbyContext.ClearLobby();

            Assert.AreEqual(string.Empty, LobbyContext.ConsumePendingMatchId(RoomId));
        }

        [TestMethod]
        [DataRow(true, LobbyCloseReason.HostLeft)]
        [DataRow(false, LobbyCloseReason.PlayerKicked)]
        public void OnCloseLobby_ExplicitReason_TakesPrecedenceOverLegacyFlag(bool kicked, LobbyCloseReason reason)
        {
            _callback.OnCloseLobby(kicked, reason);

            CollectionAssert.AreEqual(new[] { reason }, _closeReasons);
        }

        [TestMethod]
        public void OnMatchStarted_NewNotificationForSameRoom_ReplacesPendingMatch()
        {
            const string latestMatch = "match-2";
            _callback.OnMatchStarted(RoomId, MatchId);

            _callback.OnMatchStarted(RoomId, latestMatch);

            Assert.AreEqual(latestMatch, LobbyContext.ConsumePendingMatchId(RoomId));
        }

        private void RecordCloseReason(LobbyCloseReason reason)
        {
            _closeReasons.Add(reason);
        }

        private void RecordLobbyUpdate()
        {
            _lobbyUpdates++;
        }
    }
}
