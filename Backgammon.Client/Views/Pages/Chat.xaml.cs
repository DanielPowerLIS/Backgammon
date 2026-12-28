using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

using Backgammon.Client.ChatReference;
using Backgammon.Client.Controllers.Chat;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class Chat : Window
    {
        internal delegate bool JoinChat(out ChatMessage[] previousMessages);

        private readonly ChatController _chatController;
        private readonly JoinChat _joinChat;
        private readonly Func<string, Task<ChatSendResult>> _sendMessage;
        private readonly Action _leaveChat;
        private readonly Action<string, string, AlertType> _showAlert;
        private readonly Func<bool> _isChatVisible;
        private bool _isSendingMessage;

        public Chat()
            : this(new ChatController())
        {
        }

        private Chat(ChatController controller)
            : this(controller.TryJoinChat, controller.SendMessageAsync, controller.LeaveChat)
        {
            _chatController = controller;
            _chatController.MessageReceived += OnMessageReceived;
            _chatController.LobbyChatClosed += OnLobbyChatClosed;
        }

        internal Chat(JoinChat joinChat, Func<string, Task<ChatSendResult>> sendMessage, Action leaveChat,
            Action<string, string, AlertType> showAlert = null, Func<bool> isChatVisible = null)
        {
            InitializeComponent();

            _joinChat = joinChat;
            _sendMessage = sendMessage;
            _leaveChat = leaveChat;
            _showAlert = showAlert ?? ShowChatAlert;
            _isChatVisible = isChatVisible ?? (() => IsVisible);

            Loaded += OnChatLoaded;
            Closed += OnChatClosed;
        }

        private void OnChatLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            if (!_joinChat(out ChatMessage[] previousMessages))
            {
                _showAlert(Properties.Resources.Button_OpenChat,
                    Properties.Resources.Message_ChatOpenError, AlertType.Error);
                if (_isChatVisible())
                {
                    Close();
                }
                return;
            }

            foreach (ChatMessage message in previousMessages)
            {
                AddMessage(message);
            }
        }

        private async void OnSendMessage(object sender, RoutedEventArgs routedEventArgs)
        {
            await SendCurrentMessageAsync();
        }

        private void OnMessageTextInput(object sender, TextCompositionEventArgs eventArgs)
        {
            if (WouldExceedMessageLimit(eventArgs.Text))
            {
                eventArgs.Handled = true;
                ShowMessageLengthAlert();
            }
        }

        private void OnMessagePasting(object sender, DataObjectPastingEventArgs eventArgs)
        {
            string pastedText = eventArgs.DataObject.GetData(DataFormats.UnicodeText) as string;
            if (pastedText != null && WouldExceedMessageLimit(pastedText))
            {
                eventArgs.CancelCommand();
                ShowMessageLengthAlert();
            }
        }

        internal bool WouldExceedMessageLimit(string insertedText)
        {
            int retainedLength = textBoxMessage.Text.Length - textBoxMessage.SelectionLength;
            bool exceedsLimit = insertedText.Length > textBoxMessage.MaxLength - retainedLength;
            return exceedsLimit;
        }

        private void ShowMessageLengthAlert()
        {
            _showAlert(Properties.Resources.Title_ChatMessageLength,
                Properties.Resources.Message_ChatMessageTooLong, AlertType.Normal);
        }

        private void ShowChatAlert(string title, string message, AlertType alertType)
        {
            var dialog = new AlertDialog(title, message, alertType)
            {
                Owner = this
            };
            dialog.ShowDialog();
        }

        private async void OnMessageKeyDown(object sender, KeyEventArgs keyEventArgs)
        {
            if (keyEventArgs.Key != Key.Enter)
            {
                return;
            }

            keyEventArgs.Handled = true;
            await SendCurrentMessageAsync();
        }

        internal async Task SendCurrentMessageAsync()
        {
            if (_isSendingMessage)
            {
                return;
            }

            string message = textBoxMessage.Text;

            if (message.Length > textBoxMessage.MaxLength)
            {
                ShowMessageLengthAlert();
                return;
            }

            _isSendingMessage = true;

            try
            {
                ChatSendResult sendResult = await _sendMessage(message);

                if (sendResult == ChatSendResult.Sent)
                {
                    textBoxMessage.Clear();
                    textBoxMessage.Focus();
                }
                else if (sendResult == ChatSendResult.ConnectionError && _isChatVisible())
                {
                    _showAlert(Properties.Resources.TextBlock_SendMessageErrorTitle,
                        Properties.Resources.TextBlock_SendMessageErrorMessage, AlertType.Error);
                }
            }
            finally
            {
                _isSendingMessage = false;
            }
        }

        internal void OnMessageReceived(ChatMessage message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Action<ChatMessage> displayMessageAction = AddMessage;
                Dispatcher.BeginInvoke(displayMessageAction, message);
                return;
            }

            AddMessage(message);
        }

        internal void AddMessage(ChatMessage message)
        {
            if (message == null)
            {
                return;
            }

            string displayedMessage = message.SenderUsername + ": " + message.Message;

            listBoxMessages.Items.Add(displayedMessage);
            listBoxMessages.ScrollIntoView(displayedMessage);
        }

        internal void OnLobbyChatClosed()
        {
            if (!Dispatcher.CheckAccess())
            {
                Action closeChatAction = Close;
                Dispatcher.BeginInvoke(closeChatAction);
                return;
            }

            Close();
        }

        private void OnChatClosed(object sender, EventArgs eventArgs)
        {
            if (_chatController != null)
            {
                _chatController.MessageReceived -= OnMessageReceived;
                _chatController.LobbyChatClosed -= OnLobbyChatClosed;
            }
            _leaveChat();
        }

        private void OnBackToLobby(object sender, RoutedEventArgs routedEventArgs)
        {
            Close();
        }
    }
}
