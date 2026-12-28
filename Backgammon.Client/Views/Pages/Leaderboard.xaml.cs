using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

using Backgammon.Client.Controllers.Leaderboard;
using Backgammon.Client.Controllers.Profile;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.LeaderboardReference;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class Leaderboard : Page
    {
        private readonly Dictionary<int, ImageSource> _avatarImages =
            new Dictionary<int, ImageSource>();
        private readonly Func<Task<PlayerStanding[]>> _getLeaderboard;
        private readonly Func<string, Task<Avatar[]>> _getAvatars;
        private readonly Action _showLeaderboardError;
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Leaderboard));

        public Leaderboard()
            : this(new LeaderboardController().GetLeaderboardAsync, new ProfileController().GetAvailableAvatarsAsync)
        {
        }

        internal Leaderboard(
            Func<Task<PlayerStanding[]>> getLeaderboard, Func<string, Task<Avatar[]>> getAvatars,
            Action showLeaderboardError = null)
        {
            _getLeaderboard = getLeaderboard ?? throw new ArgumentNullException(nameof(getLeaderboard));
            _getAvatars = getAvatars ?? throw new ArgumentNullException(nameof(getAvatars));
            _showLeaderboardError = showLeaderboardError ?? ShowLeaderboardError;
            InitializeComponent();

            Loaded += OnLeaderboardLoaded;
        }

        private async void OnLeaderboardLoaded(object eventSender, RoutedEventArgs eventArgs)
        {
            await LoadLeaderboardAsync();
        }

        private void OnAvatarLoaded(object sender, RoutedEventArgs eventArgs)
        {
            var avatarEllipse = (Ellipse)sender;
            PlayerStanding standing = avatarEllipse.DataContext as PlayerStanding;

            if (standing != null && _avatarImages.ContainsKey(standing.AvatarId))
            {
                avatarEllipse.Fill = new ImageBrush(_avatarImages[standing.AvatarId]);
            }
        }

        private void OnPositionLoaded(object sender, RoutedEventArgs eventArgs)
        {
            var positionText = (TextBlock)sender;
            PlayerStanding standing = positionText.DataContext as PlayerStanding;

            if (standing != null)
            {
                int index = listBoxLeaderboard.Items.IndexOf(standing);

                if (index >= 0)
                {
                    positionText.Text = (index + 1).ToString();
                }
            }
        }

        internal async Task LoadLeaderboardAsync()
        {
            try
            {
                PlayerStanding[] leaderboardEntries = await _getLeaderboard();

                await LoadAvatarImagesAsync();

                listBoxLeaderboard.ItemsSource = leaderboardEntries;
            }
            catch (FaultException<LeaderboardFault>)
            {
                _showLeaderboardError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the leaderboard from loading.");

                _showLeaderboardError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The leaderboard request exceeded the time limit.");

                _showLeaderboardError();
            }
        }

        private async Task LoadAvatarImagesAsync()
        {
            _avatarImages.Clear();

            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;
                Avatar[] avatars = await _getAvatars(sessionId);

                foreach (Avatar avatar in avatars)
                {
                    if (avatar != null && avatar.AvatarId > 0 &&
                        avatar.ImageBytes != null && avatar.ImageBytes.Length > 0)
                    {
                        AddAvatarImage(avatar);
                    }
                }
            }
            catch (FaultException<PlayerProfileFault>)
            {
                // The service records this rejection; local cleanup continues.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented leaderboard avatars from loading.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The leaderboard avatar request exceeded the time limit.");
            }
        }

        private void AddAvatarImage(Avatar avatar)
        {
            try
            {
                var option = new AvatarOption(avatar.AvatarId, avatar.ImageBytes);
                _avatarImages[option.Id] = option.Image;
            }
            catch (NotSupportedException decodingException)
            {
                ApplicationLogger.LogWarning(decodingException, "A leaderboard avatar could not be decoded.");
            }
        }

        private void ShowLeaderboardError()
        {
            var alertDialog = new AlertDialog(
                Properties.Resources.TextBlock_LeaderboardLoadErrorTitle,
                Properties.Resources.TextBlock_LeaderboardLoadErrorMessage,
                AlertType.Error);

            alertDialog.Owner = Window.GetWindow(this);
            alertDialog.ShowDialog();
        }

        private void OnBackClick(
            object eventSender,
            RoutedEventArgs eventArgs)
        {
            if (NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }
        }
    }
}
