using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.ChatReference;
using Backgammon.Client.Controllers.Chat;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Chat
{
    [TestClass]
    [DoNotParallelize]
    public sealed class ChatControllerTests
    {
        [TestCleanup]
        public void ClearLobbyAndSession()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        // CP-148.
        [TestMethod]
        public void TryJoinChat_NoPlayerSession_ReturnsFalseWithEmptyHistory()
        {
            var controller = new ChatController();
            PlayerSessionContext.ClearSession();
            LobbyContext.SaveLobby(new PreinitiationLobby { RoomId = "ABC123" });

            bool joined = controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((false, 0), (joined, history.Length));
        }

        // CP-149.
        [TestMethod]
        public void TryJoinChat_BlankRoomCode_ReturnsFalseWithEmptyHistory()
        {
            var controller = new ChatController();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "session-1" });
            LobbyContext.SaveLobby(new PreinitiationLobby { RoomId = " " });

            bool joined = controller.TryJoinChat(out ChatMessage[] history);

            Assert.AreEqual((false, 0), (joined, history.Length));
        }

        // CP-150.
        [TestMethod]
        public async Task SendMessageAsync_ChatNotJoined_ReturnsNotSent()
        {
            var controller = new ChatController();

            ChatSendResult result = await controller.SendMessageAsync("Ready to play?");

            Assert.AreEqual(ChatSendResult.NotSent, result);
        }
    }
}
