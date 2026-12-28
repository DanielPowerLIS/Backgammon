using System.Linq;
using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.ChatReference;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class ChatTests
    {
        private Chat _window;

        [TestInitialize]
        public void CreateChat()
        {
            WpfTestApplication.LoadResources();
            _window = new Chat();
        }

        [TestCleanup]
        public void CloseChat()
        {
            _window?.Close();
        }

        [TestMethod]
        [DataRow(0, 0, 200, false)]
        [DataRow(0, 0, 201, true)]
        [DataRow(199, 0, 1, false)]
        [DataRow(200, 0, 1, true)]
        [DataRow(200, 4, 4, false)]
        [DataRow(200, 4, 5, true)]
        public void WouldExceedMessageLimit_InsertingText_AccountsForReplacedSelection(
            int existingLength, int selectionLength, int insertedLength, bool expected)
        {
            _window.textBoxMessage.Text = new string('a', existingLength);
            _window.textBoxMessage.Select(0, selectionLength);
            string insert = new string('b', insertedLength);

            bool exceedsLimit = _window.WouldExceedMessageLimit(insert);

            Assert.AreEqual(expected, exceedsLimit);
        }

        [TestMethod]
        public void TextInput_ExactlyFillsRemainingSpace_LeavesInputUnhandled()
        {
            _window.textBoxMessage.Text = new string('a', 199);

            bool handled = WpfViewInput.Type(_window.textBoxMessage, "b");

            Assert.IsFalse(handled);
        }

        [TestMethod]
        public void Paste_ReplacesSelectionAtLengthLimit_AllowsDefaultPaste()
        {
            _window.textBoxMessage.Text = new string('a', 200);
            _window.textBoxMessage.Select(10, 4);
            var data = new DataObject(DataFormats.UnicodeText, "1234");

            bool canceled = WpfViewInput.Paste(_window.textBoxMessage, data, DataFormats.UnicodeText);

            Assert.IsFalse(canceled);
        }

        [TestMethod]
        public void AddMessage_TwoMessages_ListsSenderAndMessageInArrivalOrder()
        {
            var first = new ChatMessage { SenderUsername = "Rosa", Message = "Ready?" };
            var second = new ChatMessage { SenderUsername = "Alex", Message = "Yes." };

            _window.AddMessage(first);
            _window.AddMessage(second);

            CollectionAssert.AreEqual(new[] { "Rosa: Ready?", "Alex: Yes." },
                _window.listBoxMessages.Items.Cast<string>().ToArray());
        }

        [TestMethod]
        public void AddMessage_NullMessage_KeepsExistingHistory()
        {
            _window.AddMessage(new ChatMessage { SenderUsername = "Rosa", Message = "Ready?" });

            _window.AddMessage(null);

            CollectionAssert.AreEqual(new[] { "Rosa: Ready?" }, _window.listBoxMessages.Items.Cast<string>().ToArray());
        }
    }
}
