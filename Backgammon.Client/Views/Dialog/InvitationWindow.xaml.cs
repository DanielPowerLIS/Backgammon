using System.Windows;

using Backgammon.Client.InvitationReference;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Views.Dialog
{
    public partial class InvitationWindow : Window
    {
        public InvitationPage Card { get; }

        public InvitationWindow(Invitation invitation)
        {
            InitializeComponent();

            Card = new InvitationPage(invitation);
            invitationHost.Navigate(Card);
        }
    }
}
