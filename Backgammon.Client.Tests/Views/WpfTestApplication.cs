using System.Windows;
using System.Windows.Controls;

namespace Backgammon.Client.Tests.Views
{
    internal static class WpfTestApplication
    {
        public static void LoadResources()
        {
            if (Application.Current == null)
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                // The dice tests exercise button behavior independently of the application's theme.
                app.Resources["NeonButtonStyle"] = new Style(typeof(Button));
            }
        }
    }
}
