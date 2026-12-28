using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Profile;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

using PlayerProfileData = Backgammon.Client.ProfileReference.PlayerProfile;
using ProfileFault = Backgammon.Client.ProfileReference.PlayerProfileFault;

namespace Backgammon.Client.Views.Pages
{
    public partial class PlayerProfile : Page
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(PlayerProfile));

        private readonly ProfileController _profileController = new ProfileController();
        private readonly bool _isOwnProfile;
        private readonly int _friendAccountId;
        private readonly string _friendUsername = string.Empty;
        private string _description = string.Empty;

        public PlayerProfile()
        {
            InitializeComponent();
            _isOwnProfile = true;
            Loaded += OnPageLoaded;
        }

        public PlayerProfile(int friendAccountId, string friendUsername)
        {
            InitializeComponent();

            _isOwnProfile = false;
            _friendAccountId = friendAccountId;

            if (!string.IsNullOrWhiteSpace(friendUsername))
            {
                _friendUsername = friendUsername;
            }

            Loaded += OnPageLoaded;
            SetReadOnlyMode();
        }

        private async void OnPageLoaded(object sender, RoutedEventArgs eventArgs)
        {
            try
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                if (_isOwnProfile)
                {
                    DisplaySessionData(currentSession);
                }
                else
                {
                    textBlockUsername.Text = _friendUsername;
                }

                PlayerProfileData profileData = await GetProfileAsync(currentSession.SessionId);

                PopulateProfile(profileData);
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogError(
                    sessionException,
                    "Invalid session state while attempting to load the player profile.");

                ShowProfileLoadError(ErrorCodes.SessionExpired);
            }
            catch (FaultException<ProfileFault> profileException)
            {
                ShowProfileLoadError(profileException.Detail?.ErrorCode);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "The player profile request failed.");

                ShowProfileLoadError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The player profile request exceeded the time limit.");

                ShowProfileLoadError();
            }
        }

        private async Task<PlayerProfileData> GetProfileAsync(string sessionId)
        {
            PlayerProfileData profile;

            if (_isOwnProfile)
            {
                profile = await _profileController.GetPlayerProfileAsync(sessionId);
            }
            else
            {
                profile = await _profileController.GetFriendProfileAsync(sessionId, _friendAccountId);
            }

            return profile;
        }

        private void OnBackClick(object sender, RoutedEventArgs routedEventArgs)
        {
            if (NavigationService != null && NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }
        }

        private void OnEditDescriptionClick(object sender, RoutedEventArgs routedEventArgs)
        {
            textBoxDescription.Text = _description;
            SetDescriptionEditMode(true);
            textBoxDescription.Focus();
        }

        private async void OnSaveDescriptionClick(object sender, RoutedEventArgs routedEventArgs)
        {
            string description = textBoxDescription.Text.Trim();
            buttonSaveDescription.IsEnabled = false;

            try
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                bool updateCompleted = await _profileController.UpdateDescriptionAsync(
                    currentSession.SessionId,
                    description);

                if (updateCompleted)
                {
                    AssignProfileDescription(description);
                    SetDescriptionEditMode(false);
                }
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogError(
                    sessionException,
                    "The profile description could not be updated because the session is unavailable.");

                ShowProfileUpdateError();
            }
            catch (FaultException<ProfileFault>)
            {
                ShowProfileUpdateError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "The profile description could not be updated.");

                ShowProfileUpdateError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The profile description update exceeded the time limit.");

                ShowProfileUpdateError();
            }
            finally
            {
                buttonSaveDescription.IsEnabled = true;
            }
        }

        private void OnCancelDescriptionClick(object sender, RoutedEventArgs routedEventArgs)
        {
            textBoxDescription.Text = _description;
            SetDescriptionEditMode(false);
        }

        private void OnAvatarClick(object sender, System.Windows.Input.MouseButtonEventArgs eventArgs)
        {
            if (_isOwnProfile && NavigationService != null)
            {
                NavigationService.Navigate(new Avatars());
            }
        }

        private void SetDescriptionEditMode(bool isEditing)
        {
            if (isEditing)
            {
                textBlockDescription.Visibility = Visibility.Collapsed;
                textBoxDescription.Visibility = Visibility.Visible;
                buttonEditDescription.Visibility = Visibility.Collapsed;
                buttonSaveDescription.Visibility = Visibility.Visible;
                buttonCancelDescription.Visibility = Visibility.Visible;
            }
            else
            {
                textBlockDescription.Visibility = Visibility.Visible;
                textBoxDescription.Visibility = Visibility.Collapsed;
                buttonEditDescription.Visibility = Visibility.Visible;
                buttonSaveDescription.Visibility = Visibility.Collapsed;
                buttonCancelDescription.Visibility = Visibility.Collapsed;
            }
        }

        private void SetReadOnlyMode()
        {
            buttonEditDescription.Visibility = Visibility.Collapsed;
            buttonSaveDescription.Visibility = Visibility.Collapsed;
            buttonCancelDescription.Visibility = Visibility.Collapsed;



            ellipseAvatar.IsHitTestVisible = false;
            ellipseAvatar.Cursor = System.Windows.Input.Cursors.Arrow;
        }

        private void ShowProfileUpdateError()
        {
            var dialog = new AlertDialog(
                Properties.Resources.Title_ConnectionError,
                Properties.Resources.Message_ProfileUpdateError,
                AlertType.Error);

            dialog.Owner = Window.GetWindow(this);
            dialog.ShowDialog();
        }


        private void ShowProfileLoadError(string errorCode = null)
        {
            Window owner = Window.GetWindow(this);
            if (!IsLoaded || owner == null)
            {
                return;
            }

            var dialog = new AlertDialog(
                Properties.Resources.TextBlock_Button_Profile,
                GetProfileLoadErrorMessage(errorCode, _isOwnProfile),
                AlertType.Error);

            dialog.Owner = owner;
            dialog.ShowDialog();
        }

        internal static string GetProfileLoadErrorMessage(string errorCode, bool isOwnProfile)
        {
            string message;
            switch (errorCode)
            {
                case ErrorCodes.SessionExpired:
                    message = Properties.Resources.Message_ProfileLoadSessionExpired;
                    break;
                case ErrorCodes.AccessDenied:
                    message = Properties.Resources.Message_ProfileAccessDenied;
                    break;
                case ErrorCodes.ProfileNotFound:
                    message = isOwnProfile
                        ? Properties.Resources.Message_OwnProfileNotFound
                        : Properties.Resources.Message_ProfileNotFound;
                    break;
                case ErrorCodes.ServiceUnavailable:
                    message = Properties.Resources.Message_ProfileServiceUnavailable;
                    break;
                default:
                    message = Properties.Resources.Message_ProfileLoadError;
                    break;
            }
            return message;
        }

        private void DisplaySessionData(PlayerSession currentSession)
        {
            textBlockUsername.Text = currentSession.Username;
        }

        internal void PopulateProfile(PlayerProfileData profileData)
        {
            if (profileData == null)
            {
                ShowProfileLoadError();
            }
            else
            {
                buttonEditDescription.IsEnabled = _isOwnProfile;
                textBlockId.Text = profileData.AccountCode;
                textBlockPoints.Text = profileData.Points.ToString();
                textBlockWins.Text = profileData.Wins.ToString();
                textBlockRegistrationDate.Text = profileData.RegistrationDate.ToShortDateString();

                AssignProfileDescription(profileData.Description);
                AssignProfileAvatar(profileData.Avatar);

            }
        }

        private void AssignProfileAvatar(Avatar avatar)
        {
            if (avatar == null || avatar.ImageBytes == null || avatar.ImageBytes.Length == 0)
            {
                SetDefaultAvatarAppearance();
            }
            else
            {
                MemoryStream memoryStream = new MemoryStream(avatar.ImageBytes);

                try
                {
                    BitmapImage imageSource = new BitmapImage();

                    imageSource.BeginInit();
                    imageSource.CacheOption = BitmapCacheOption.OnLoad;
                    imageSource.StreamSource = memoryStream;
                    imageSource.EndInit();

                    imageSource.Freeze();
                    ellipseAvatar.Fill = new ImageBrush(imageSource);
                }
                catch (NotSupportedException decodingException)
                {
                    ApplicationLogger.LogWarning(
                        decodingException,
                        "The profile avatar could not be decoded on the client; the default avatar will be used.");

                    SetDefaultAvatarAppearance();
                }
                finally
                {
                    memoryStream.Dispose();
                }
            }
        }

        private void SetDefaultAvatarAppearance()
        {
            ellipseAvatar.Fill = (Brush)FindResource("CyanAccentBrush");
        }

        private void AssignProfileDescription(string description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                _description = string.Empty;
                textBlockDescription.Text = Properties.Resources.TextBlock_NoDescription;
            }
            else
            {
                _description = description;
                textBlockDescription.Text = description;
            }
        }

    }
}
