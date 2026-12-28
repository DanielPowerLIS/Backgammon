using System;
using System.Collections.ObjectModel;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Profile;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class Avatars : Page
    {
        private static readonly IApplicationLogger ApplicationLogger = new Log4NetApplicationLogger(typeof(Avatars));

        private readonly Func<string, Task<Avatar[]>> _getAvatars;
        private readonly Func<string, int, Task<bool>> _changeAvatar;
        private string _sessionId = string.Empty;

        public ObservableCollection<AvatarOption> AvailableAvatars { get; } = new ObservableCollection<AvatarOption>();
        public Avatars()
            : this(new ProfileController())
        {
        }

        private Avatars(ProfileController profileController)
            : this(profileController.GetAvailableAvatarsAsync, profileController.ChangeAvatarAsync)
        {
        }

        internal Avatars(Func<string, Task<Avatar[]>> getAvatars, Func<string, int, Task<bool>> changeAvatar)
        {
            _getAvatars = getAvatars ?? throw new ArgumentNullException(nameof(getAvatars));
            _changeAvatar = changeAvatar ?? throw new ArgumentNullException(nameof(changeAvatar));
            InitializeComponent();

            Loaded += OnAvatarsLoaded;
        }

        public void AddAvatar(int avatarId, byte[] imageData)
        {
            try
            {
                AvatarOption avatar = new AvatarOption(avatarId, imageData);
                AvailableAvatars.Add(avatar);
            }
            catch (NotSupportedException decodingException)
            {
                ApplicationLogger.LogWarning(
                    decodingException, "Avatar {0} could not be decoded on the client.", avatarId);
            }
        }

        private async void OnAvatarsLoaded(object sender, RoutedEventArgs eventArgs)
        {
            await LoadAvatarsAsync();
        }

        internal async Task LoadAvatarsAsync()
        {
            try
            {
                PlayerSession session = PlayerSessionContext.GetSession();
                _sessionId = session.SessionId;
                Avatar[] avatars = await _getAvatars(_sessionId);

                AvailableAvatars.Clear();

                foreach (Avatar avatar in avatars)
                {
                    if (avatar != null && avatar.AvatarId > 0 &&
                        avatar.ImageBytes != null && avatar.ImageBytes.Length > 0)
                    {
                        AddAvatar(avatar.AvatarId, avatar.ImageBytes);
                    }
                }
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogError(sessionException,
                    "The player session was unavailable while loading avatars.");

                ShowAvatarLoadError(ErrorCodes.SessionExpired);
            }
            catch (FaultException<PlayerProfileFault> profileException)
            {
                ShowAvatarLoadError(profileException.Detail?.ErrorCode);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented avatars from loading.");

                ShowAvatarLoadError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The avatar request exceeded the time limit.");

                ShowAvatarLoadError();
            }
        }

        private async void OnAvatarSelected(object sender, SelectionChangedEventArgs eventArgs)
        {
            AvatarOption avatar = listBoxAvatars.SelectedItem as AvatarOption;

            if (avatar != null)
            {
                listBoxAvatars.SelectedItem = null;

                Window owner = Window.GetWindow(this);

                if (owner != null)
                {
                    var dialog = new ChangeAvatarDialog(avatar);
                    bool confirmed = dialog.ShowFor(owner);

                    if (confirmed)
                    {
                        await SaveAvatarAsync(avatar.Id);
                    }
                }
            }
        }

        internal async Task SaveAvatarAsync(int avatarId)
        {
            listBoxAvatars.IsEnabled = false;

            try
            {
                bool changed = await _changeAvatar(_sessionId, avatarId);

                if (changed && NavigationService != null && NavigationService.CanGoBack)
                {
                    NavigationService.GoBack();
                }
            }
            catch (FaultException<PlayerProfileFault>)
            {
                ShowAvatarUpdateError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the avatar change.");

                ShowAvatarUpdateError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The avatar change exceeded the time limit.");

                ShowAvatarUpdateError();
            }
            finally
            {
                listBoxAvatars.IsEnabled = true;
            }
        }

        private void ShowAvatarUpdateError()
        {
            var dialog = new AlertDialog(
                Properties.Resources.Title_AvatarUpdateError,
                Properties.Resources.Message_AvatarUpdateError,
                AlertType.Error);

            dialog.Owner = Window.GetWindow(this);
            dialog.ShowDialog();
        }

        private void ShowAvatarLoadError(string errorCode = null)
        {
            Window owner = Window.GetWindow(this);
            if (!IsLoaded || owner == null)
            {
                return;
            }

            string message = errorCode == ErrorCodes.SessionExpired
                ? Properties.Resources.Message_AvatarLoadSessionExpired
                : Properties.Resources.Message_AvatarLoadError;
            var dialog = new AlertDialog(
                Properties.Resources.TextBlock_SelectAvatarTitle,
                message,
                AlertType.Error);

            dialog.Owner = owner;
            dialog.ShowDialog();
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            if (NavigationService != null && NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }
        }
    }
}
