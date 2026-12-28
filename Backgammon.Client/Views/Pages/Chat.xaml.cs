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
        private readonly ChatController _chatController;
        private bool _isSendingMessage;

        public Chat()
        {
            InitializeComponent();

            _chatController = new ChatController();
            _chatController.MessageReceived += OnMessageReceived;
            _chatController.LobbyChatClosed += OnLobbyChatClosed;

            Loaded += OnChatLoaded;
            Closed += OnChatClosed;
        }

        private void OnChatLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            if (!_chatController.TryJoinChat(out ChatMessage[] previousMessages))
            {
                ShowChatAlert(Properties.Resources.Button_OpenChat,
                    Properties.Resources.Message_ChatOpenError, AlertType.Error);
                if (IsVisible)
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
            ShowChatAlert(Properties.Resources.Title_ChatMessageLength,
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

        private async Task SendCurrentMessageAsync()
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
                ChatSendResult sendResult = await _chatController.SendMessageAsync(message);

                if (sendResult == ChatSendResult.Sent)
                {
                    textBoxMessage.Clear();
                    textBoxMessage.Focus();
                }
                else if (sendResult == ChatSendResult.ConnectionError && IsVisible)
                {
                    ShowChatAlert(Properties.Resources.TextBlock_SendMessageErrorTitle,
                        Properties.Resources.TextBlock_SendMessageErrorMessage, AlertType.Error);
                }
            }
            finally
            {
                _isSendingMessage = false;
            }
        }

        private void OnMessageReceived(ChatMessage message)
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

        private void OnLobbyChatClosed()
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
            _chatController.MessageReceived -= OnMessageReceived;
            _chatController.LobbyChatClosed -= OnLobbyChatClosed;
            _chatController.LeaveChat();
        }

        private void OnBackToLobby(object sender, RoutedEventArgs routedEventArgs)
        {
            Close();
        }
    }
}
