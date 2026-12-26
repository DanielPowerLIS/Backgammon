using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.Settings.Localization;

namespace Backgammon.Client.Views.Pages
{
    public partial class Language : Page
    {
        public Language()
        {
            InitializeComponent();
        }

        private void OnSpanishClick(object sender, RoutedEventArgs eventArgs)
        {
            LocalizationService.Current.ChangeLanguage(
                LanguageOptions.SpanishCultureName);
        }

        private void OnEnglishClick(object sender, RoutedEventArgs eventArgs)
        {
            LocalizationService.Current.ChangeLanguage(
                LanguageOptions.EnglishCultureName);
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new Settings());
        }
    }
}
