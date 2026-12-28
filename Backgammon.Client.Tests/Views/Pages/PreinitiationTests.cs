using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [TestClass]
    public sealed class PreinitiationTests
    {
        [TestMethod]
        [DataRow(ErrorCodes.InvalidRoomCode, nameof(Resources.Message_JoinLobbyInvalidCode))]
        [DataRow(ErrorCodes.LobbyFull, nameof(Resources.Message_JoinLobbyFull))]
        [DataRow(ErrorCodes.PlayerKicked, nameof(Resources.TextBlock_JoinLobbyKickedMessage))]
        public void GetJoinErrorMessage_LobbyRejectsJoin_UsesSpecificReason(string errorCode, string expectedKey)
        {
            string expected = Resources.ResourceManager.GetString(expectedKey, Resources.Culture);

            string message = Preinitiation.GetJoinErrorMessage(errorCode);

            Assert.AreEqual(expected, message);
        }
    }
}
