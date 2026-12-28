using System.Windows;
using System.Windows.Controls;
using System;

using Backgammon.Client.Settings.Localization;

namespace Backgammon.Client.Views.Pages
{
    public partial class Language : Page
    {
        private readonly Action<string> _changeLanguage;

        public Language()
            : this(cultureName => LocalizationService.Current.ChangeLanguage(cultureName))
        {
        }

        internal Language(Action<string> changeLanguage)
        {
            InitializeComponent();
            _changeLanguage = changeLanguage;
        }

        private void OnSpanishClick(object sender, RoutedEventArgs eventArgs)
        {
            _changeLanguage(LanguageOptions.SpanishCultureName);
        }

        private void OnEnglishClick(object sender, RoutedEventArgs eventArgs)
        {
            _changeLanguage(LanguageOptions.EnglishCultureName);
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new Settings());
        }
    }
}
