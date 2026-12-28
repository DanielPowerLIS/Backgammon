using System;
using System.ComponentModel;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Match;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class MainMenu : Page
    {
        private readonly LogOutController _logOutController;
        private readonly Func<Task<MatchSession>> _findActiveMatch;
        private readonly Func<bool> _isMenuLoaded;
        private readonly Action _showActiveMatchLookupError;
        private readonly Action<Page> _navigate;
        private MatchSession _activeMatch;
        private int _menuLoadVersion;
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(MainMenu));

        public MainMenu()
            : this(new MatchController().FindActiveMatchAsync)
        {
        }

        internal MainMenu(
            Func<Task<MatchSession>> findActiveMatch,
            Func<bool> isMenuLoaded = null,
            Action showActiveMatchLookupError = null,
            Action<Page> navigate = null)
        {
            _findActiveMatch = findActiveMatch ?? throw new ArgumentNullException(nameof(findActiveMatch));
            _isMenuLoaded = isMenuLoaded ?? (() => IsLoaded);
            _showActiveMatchLookupError = showActiveMatchLookupError ?? ShowActiveMatchLookupError;
            _navigate = navigate ?? Navigate;
            InitializeComponent();

            _logOutController = new LogOutController();

            Loaded += OnPageLoaded;
        }

        private void OnPlayClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new Preinitiation());
        }

        private void OnContinueMatchClick(object sender, RoutedEventArgs eventArgs)
        {
            MatchSession activeMatch = _activeMatch;

            if (activeMatch != null)
            {
                _navigate(new GamePage(activeMatch));
            }
        }

        private void OnLeaderboardClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new Leaderboard());
        }

        private void OnProfileClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new PlayerProfile());
        }

        private void OnFriendsClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new Friends());
        }

        private void OnSettingsClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new Settings());
        }

        private async void OnSignOutClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;

            try
            {
                await _logOutController.LogOutAsync();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented remote sign-out from being confirmed.");

                ShowLogOutConnectionError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The sign-out request exceeded the time limit. Remote sign-out could not be confirmed.");

                ShowLogOutConnectionError();
            }
            finally
            {
                IsEnabled = true;
                NavigateHomeAfterLogOut();
            }
        }

        private void OnRulesClick(object sender, RoutedEventArgs eventArgs)
        {
            _navigate(new Rules());
        }

        private void Navigate(Page page)
        {
            NavigationService.Navigate(page);
        }

        private void NavigateHomeAfterLogOut()
        {
            NavigationService.Navigated += OnLogOutNavigationCompleted;
            NavigationService.Navigate(new Home());
        }

        private void OnLogOutNavigationCompleted(object sender, NavigationEventArgs navigationArguments)
        {
            var navigationFrame = (Frame)sender;
            NavigationService pageNavigation = navigationFrame.NavigationService;

            pageNavigation.Navigated -= OnLogOutNavigationCompleted;

            while (pageNavigation.CanGoBack)
            {
                pageNavigation.RemoveBackEntry();
            }
        }

        private void ShowLogOutConnectionError()
        {
            var connectionDialog = new AccountDialog(
                Properties.Resources.TextBlock_LogOutConnectionErrorTitle,
                Properties.Resources.TextBlock_LogOutConnectionErrorMessage);

            connectionDialog.ShowOver(Window.GetWindow(this));
        }

        private async void OnPageLoaded(object sender, RoutedEventArgs eventArgs)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                return;
            }

            await RefreshMenuAsync();
        }

        internal async Task RefreshMenuAsync()
        {
            bool accountFeaturesEnabled = !PlayerSessionContext.GetSession().IsGuest;
            int loadVersion = ++_menuLoadVersion;

            buttonLeaderboard.IsEnabled = accountFeaturesEnabled;
            buttonProfile.IsEnabled = accountFeaturesEnabled;
            buttonFriends.IsEnabled = accountFeaturesEnabled;

            _activeMatch = null;
            buttonContinueMatch.Visibility = Visibility.Collapsed;
            buttonContinueMatch.IsEnabled = false;

            if (!accountFeaturesEnabled)
            {
                return;
            }

            try
            {
                MatchSession activeMatch = await _findActiveMatch();

                if (!_isMenuLoaded() || loadVersion != _menuLoadVersion)
                {
                    return;
                }

                _activeMatch = activeMatch;

                if (activeMatch != null)
                {
                    buttonContinueMatch.Visibility = Visibility.Visible;
                    buttonContinueMatch.IsEnabled = true;
                }
                return;
            }
            catch (FaultException<MatchFault>)
            {
                // The service logs the rejection.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The active match could not be checked.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Checking the active match exceeded the time limit.");
            }

            if (_isMenuLoaded() && loadVersion == _menuLoadVersion)
            {
                _showActiveMatchLookupError();
            }
        }

        private void ShowActiveMatchLookupError()
        {
            var dialog = new AlertDialog(Properties.Resources.Button_ContinueMatch,
                Properties.Resources.Message_ActiveMatchLookupError, AlertType.Error)
            {
                Owner = Window.GetWindow(this)
            };
            dialog.ShowDialog();
        }
    }
}
