using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Views.Pages
{
    public partial class InvitationPage : Page
    {
        private readonly Invitation _invitation;
        private readonly DispatcherTimer _timer;

        public event Action<string> Accepted;
        public event Action<string> Rejected;
        public event Action<string> Expired;

        public string InvitationId
        {
            get
            {
                return _invitation.InvitationId;
            }
        }

        public InvitationPage(Invitation invitation)
        {
            if (invitation == null)
            {
                throw new ArgumentNullException(nameof(invitation));
            }

            InitializeComponent();

            _invitation = invitation;
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += OnTimerTick;

            Loaded += OnPageLoaded;
            Unloaded += OnPageUnloaded;
        }

        private void OnPageLoaded(object sender, RoutedEventArgs eventArgs)
        {
            textBlockHost.Text = string.Format(
                Properties.Resources.Message_LobbyInvitationHost,
                _invitation.HostUsername);

            _timer.Start();
            UpdateTime();
        }

        private void OnPageUnloaded(object sender, RoutedEventArgs eventArgs)
        {
            _timer.Stop();
        }

        private void OnTimerTick(object sender, EventArgs eventArgs)
        {
            UpdateTime();
        }

        private void UpdateTime()
        {
            TimeSpan remaining = _invitation.ExpiresAtUtc - DateTime.UtcNow;

            if (remaining <= TimeSpan.Zero)
            {
                _timer.Stop();

                Action<string> handler = Expired;

                if (handler != null)
                {
                    handler.Invoke(_invitation.InvitationId);
                }

                return;
            }

            int seconds = (int)Math.Ceiling(remaining.TotalSeconds);

            textBlockTime.Text = string.Format(
                Properties.Resources.Message_LobbyInvitationTime,
                seconds);
        }

        private void OnAcceptClick(object sender, RoutedEventArgs eventArgs)
        {
            Action<string> handler = Accepted;

            if (handler != null)
            {
                handler.Invoke(_invitation.InvitationId);
            }
        }

        private void OnRejectClick(object sender, RoutedEventArgs eventArgs)
        {
            Action<string> handler = Rejected;

            if (handler != null)
            {
                handler.Invoke(_invitation.InvitationId);
            }
        }

        private void OnHeaderMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs eventArgs)
        {
            Window window = Window.GetWindow(this);

            if (window != null &&
                eventArgs.LeftButton == MouseButtonState.Pressed)
            {
                window.DragMove();
            }
        }
    }
}
