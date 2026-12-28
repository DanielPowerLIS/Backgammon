using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Services
{
    [TestClass]
    public abstract class LobbyTestBase
    {
        private protected LobbyTestRoom TestRoom { get; private set; }

        [TestInitialize]
        public void CreateTestRoom()
        {
            TestRoom = new LobbyTestRoom();
        }

        [TestCleanup]
        public void DisposeTestRoom()
        {
            TestRoom?.Dispose();
        }
    }
}
