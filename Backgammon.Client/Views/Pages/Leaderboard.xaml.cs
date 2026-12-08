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
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Views.Pages
{
    public partial class Leaderboard : Page
    {
        private readonly Dictionary<int, ImageSource> _avatarImages =
            new Dictionary<int, ImageSource>();
        private readonly LeaderboardController _leaderboardController;
        private readonly ProfileController _profileController;
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Leaderboard));

        public Leaderboard()
        {
            InitializeComponent();

            _leaderboardController = new LeaderboardController();
            _profileController = new ProfileController();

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

            if (standing != null && _avatarImages.ContainsKey(standing.IdAvatar))
            {
                avatarEllipse.Fill = new ImageBrush(_avatarImages[standing.IdAvatar]);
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

        private async Task LoadLeaderboardAsync()
        {
            try
            {
                PlayerStanding[] leaderboardEntries = await _leaderboardController.GetLeaderboardAsync();

                await LoadAvatarImagesAsync();

                listBoxLeaderboard.ItemsSource = leaderboardEntries;
            }
            catch (FaultException<LeaderboardFault> leaderboardException)
            {
                ApplicationLogger.LogError(leaderboardException,
                    "The server could not load the leaderboard. Code: {0}",
                    leaderboardException.Detail.ErrorCode);

                ShowLeaderboardError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the leaderboard from loading.");

                ShowLeaderboardError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The leaderboard request exceeded the time limit.");

                ShowLeaderboardError();
            }
        }

        private async Task LoadAvatarImagesAsync()
        {
            _avatarImages.Clear();

            try
            {
                string sessionId = PlayerSessionContext.GetSession().SessionId;
                Avatar[] avatars = await _profileController.GetAvailableAvatarsAsync(sessionId);

                foreach (Avatar avatar in avatars)
                {
                    if (avatar != null && avatar.IdAvatar > 0 &&
                        avatar.ImageBytes != null && avatar.ImageBytes.Length > 0)
                    {
                        AddAvatarImage(avatar);
                    }
                }
            }
            catch (FaultException<PlayerProfileFault> profileException)
            {
                ApplicationLogger.LogWarning(
                    "Leaderboard avatars could not be loaded. Code: {0}",
                    profileException.Detail.ErrorCode);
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
                var option = new AvatarOption(avatar.IdAvatar, avatar.ImageBytes);
                _avatarImages[option.Id] = option.Image;
            }
            catch (NotSupportedException decodingException)
            {
                ApplicationLogger.LogError(
                    decodingException,
                    "A leaderboard avatar could not be decoded.");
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
