using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.ChatReference;
using Backgammon.Client.Controllers.Chat;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class ChatFlowTests
    {
        private const string Draft = "Ready to play?";
        private Chat _window;
        private ChatMessage[] _history = Array.Empty<ChatMessage>();
        private bool _canJoin = true;
        private bool _visible = true;
        private int _leaveCount;
        private (string Title, string Message, AlertType Type)? _alert;

        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void LoadResources()
        {
            WpfTestApplication.LoadResources();
        }

        [TestCleanup]
        public void CloseChat()
        {
            if (_leaveCount == 0)
            {
                _window?.Close();
            }
        }

        [TestMethod]
        public void SendClick_WithDraft_ForwardsTextToChatService()
        {
            string sentText = null;
            Task<ChatSendResult> Send(string text)
            {
                sentText = text;
                return Task.FromResult(ChatSendResult.Sent);
            }
            CreateChat(Send);

            WpfViewInput.Click(_window.buttonSendMessage);

            Assert.AreEqual(Draft, sentText);
        }

        [TestMethod]
        public void Send_WhenServiceConfirms_ClearsDraft()
        {
            CreateChat();

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.AreEqual(string.Empty, _window.textBoxMessage.Text);
        }

        [TestMethod]
        [DataRow((int)ChatSendResult.NotSent)]
        [DataRow((int)ChatSendResult.ConnectionError)]
        public void Send_WhenNotDelivered_PreservesDraft(int result)
        {
            CreateChat(_ => Task.FromResult((ChatSendResult)result));

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.AreEqual(Draft, _window.textBoxMessage.Text);
        }

        [TestMethod]
        public void Send_ConnectionErrorInVisibleChat_ShowsLocalizedAlert()
        {
            CreateChat(_ => Task.FromResult(ChatSendResult.ConnectionError));

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_SendMessageErrorTitle,
                Resources.TextBlock_SendMessageErrorMessage, AlertType.Error), _alert);
        }

        [TestMethod]
        public void Send_ConnectionErrorAfterChatHidden_DoesNotShowAlert()
        {
            _visible = false;
            CreateChat(_ => Task.FromResult(ChatSendResult.ConnectionError));

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.IsNull(_alert);
        }

        [TestMethod]
        public void Send_ProgrammaticallyAssignedOverlengthDraft_StopsBeforeServiceCall()
        {
            int attempts = 0;
            Task<ChatSendResult> Send(string text)
            {
                attempts++;
                return Task.FromResult(ChatSendResult.Sent);
            }
            CreateChat(Send);
            _window.textBoxMessage.Text = new string('a', _window.textBoxMessage.MaxLength + 1);

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.AreEqual((0, Resources.Message_ChatMessageTooLong), (attempts, _alert?.Message));
        }

        [TestMethod]
        public void Send_WhileFirstSendIsPending_IgnoresAdditionalClick()
        {
            var pending = new TaskCompletionSource<ChatSendResult>();
            int attempts = 0;
            Task<ChatSendResult> Send(string text)
            {
                attempts++;
                return pending.Task;
            }
            CreateChat(Send);
            Task firstSend = DispatcherWait.StartTask(_window.SendCurrentMessageAsync);

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();
            pending.SetResult(ChatSendResult.Sent);
            DispatcherWait.Until(() => firstSend.IsCompleted);
            firstSend.GetAwaiter().GetResult();

            Assert.AreEqual(1, attempts);
        }

        [TestMethod]
        [DataRow((int)ChatSendResult.Sent)]
        [DataRow((int)ChatSendResult.NotSent)]
        [DataRow((int)ChatSendResult.ConnectionError)]
        public void Send_AfterPreviousAttemptCompletes_AllowsNextMessage(int result)
        {
            int attempts = 0;
            Task<ChatSendResult> Send(string text)
            {
                attempts++;
                return Task.FromResult((ChatSendResult)result);
            }
            CreateChat(Send);
            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();
            _window.textBoxMessage.Text = "See you in the lobby.";

            _window.SendCurrentMessageAsync().GetAwaiter().GetResult();

            Assert.AreEqual(2, attempts);
        }

        [TestMethod]
        public void Loaded_AfterJoining_DisplaysHistoryInServiceOrder()
        {
            _history = new[]
            {
                new ChatMessage { SenderUsername = "Rosa", Message = "Ready?" },
                new ChatMessage { SenderUsername = "Alex", Message = "Yes." }
            };
            CreateChat();

            LoadChat();

            Assert.AreSequenceEqual(new[] { "Rosa: Ready?", "Alex: Yes." },
                _window.listBoxMessages.Items.Cast<string>().ToArray());
        }

        [TestMethod]
        public void Loaded_WithEmptyHistory_LeavesChatOpenWithoutAlert()
        {
            CreateChat();

            LoadChat();

            Assert.AreEqual((0, false, 0), (_window.listBoxMessages.Items.Count, _alert.HasValue, _leaveCount));
        }

        [TestMethod]
        public void Loaded_WhenJoinFails_ShowsAlertAndClosesVisibleChat()
        {
            _canJoin = false;
            CreateChat();

            LoadChat();

            Assert.AreEqual((Resources.Message_ChatOpenError, 1), (_alert?.Message, _leaveCount));
        }

        [TestMethod]
        public void BackClick_ClosesChatAndLeavesService()
        {
            CreateChat();

            WpfViewInput.Click(_window.buttonBackToLobby);

            Assert.AreEqual(1, _leaveCount);
        }

        [TestMethod]
        public void MessageReceived_FromWorkerThread_DisplaysOnWindowDispatcher()
        {
            CreateChat();
            var message = new ChatMessage { SenderUsername = "Alex", Message = "Hello." };

            Task.Run(() => _window.OnMessageReceived(message), TestContext.CancellationToken).GetAwaiter().GetResult();
            DispatcherWait.Until(() => _window.listBoxMessages.Items.Count != 0);

            Assert.AreEqual("Alex: Hello.", _window.listBoxMessages.Items[0]);
        }

        [TestMethod]
        public void LobbyChatClosed_FromWorkerThread_ClosesOnWindowDispatcher()
        {
            CreateChat();

            Task.Run(_window.OnLobbyChatClosed, TestContext.CancellationToken).GetAwaiter().GetResult();
            DispatcherWait.Until(() => _leaveCount != 0);

            Assert.AreEqual(1, _leaveCount);
        }

        private void CreateChat(Func<string, Task<ChatSendResult>> send = null)
        {
            _window = new Chat(Join, send ?? SendSuccessfully, Leave, RecordAlert, () => _visible);
            _window.textBoxMessage.Text = Draft;
        }

        private bool Join(out ChatMessage[] messages)
        {
            messages = _history;
            return _canJoin;
        }

        private void Leave()
        {
            _leaveCount++;
        }

        private void LoadChat()
        {
            _window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        }

        private static Task<ChatSendResult> SendSuccessfully(string message)
        {
            return Task.FromResult(ChatSendResult.Sent);
        }

        private void RecordAlert(string title, string message, AlertType type)
        {
            _alert = (title, message, type);
        }
    }
}
