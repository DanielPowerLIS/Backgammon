using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.Controllers.Session;

namespace Backgammon.Client.Views.Pages
{
    public partial class Settings : Page
    {
        public Settings()
        {
            InitializeComponent();

            Loaded += OnPageLoaded;
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new MainMenu());
        }

        private void OnLanguageClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new Language());
        }

        private void OnChangePasswordClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new ChangePassword());
        }

        private void OnPageLoaded(object sender, RoutedEventArgs eventArgs)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                return;
            }

            bool accountFeaturesEnabled = !PlayerSessionContext.GetSession().IsGuest;

            buttonAccount.IsEnabled = accountFeaturesEnabled;
            buttonChangePassword.IsEnabled = accountFeaturesEnabled;
        }
    }
}
