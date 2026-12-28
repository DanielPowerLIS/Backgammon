using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.Controllers.GuestAccess;
using Backgammon.Client.GuestAccessReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Views.Pages
{
    public partial class Home : Page
    {
        private readonly Func<Task> _accessAsGuest;
        private readonly Action<string, string> _showError;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Home));

        public Home()
            : this(new GuestAccessController().AccessAsGuestAsync)
        {
        }

        internal Home(Func<Task> accessAsGuest, Action<string, string> showError = null)
        {
            InitializeComponent();

            _accessAsGuest = accessAsGuest;
            _showError = showError ?? ShowGuestAccessDialog;
        }

        private void OnButtonSignIn(object sender, RoutedEventArgs routedEventArgs)
        {
            NavigationService.Navigate(new Login());
        }

        private async void OnGuestClick(object sender, RoutedEventArgs routedEventArgs)
        {
            await EnterAsGuestAsync();
        }

        internal async Task EnterAsGuestAsync()
        {
            IsEnabled = false;

            try
            {
                await AccessAsGuestWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async Task AccessAsGuestWithFeedbackAsync()
        {
            try
            {
                await _accessAsGuest();

                IsEnabled = true;

                NavigationService.Navigate(new MainMenu());
            }
            catch (FaultException<GuestAccessFault>)
            {
                ShowGuestAccessError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented guest access from completing.");

                ShowGuestAccessError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The guest access request exceeded the time limit.");

                ShowGuestAccessError();
            }
        }

        private void ShowGuestAccessError()
        {
            _showError(
                Properties.Resources.TextBlock_GuestAccessErrorTitle,
                Properties.Resources.TextBlock_GuestAccessErrorMessage);
        }

        private void ShowGuestAccessDialog(string title, string message)
        {
            var errorDialog = new AccountDialog(title, message);
            errorDialog.ShowOver(Window.GetWindow(this));
        }
    }
}
