using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class LobbyServiceTests : LobbyTestBase
    {
        // CP-006.
        [TestMethod]
        public void LeaveLobby_HostLeaves_NotifiesGuestWithHostLeft()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();
            var expected = new[] { LobbyCloseReason.HostLeft };

            service.LeaveLobby(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            CollectionAssert.AreEqual(expected, TestRoom.GuestNotifications.CloseReasons);
        }
    }
}
