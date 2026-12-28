using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Backgammon.Client.Tests.Views
{
    internal static class WpfViewInput
    {
        public static void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        public static void Navigate(Frame frame, Page page)
        {
            frame.Navigate(page);
            DispatcherWait.Until(() => ReferenceEquals(frame.Content, page));
        }

        public static void ReleaseLeftButton(UIElement element)
        {
            var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonUpEvent
            };
            element.RaiseEvent(click);
        }

        public static bool Type(TextBox input, string text)
        {
            var composition = new TextComposition(InputManager.Current, input, text);
            var textInput = new TextCompositionEventArgs(Keyboard.PrimaryDevice, composition)
            {
                RoutedEvent = TextCompositionManager.PreviewTextInputEvent
            };
            input.RaiseEvent(textInput);
            return textInput.Handled;
        }

        public static bool Paste(TextBox input, IDataObject data, string format)
        {
            var paste = new DataObjectPastingEventArgs(data, false, format)
            {
                RoutedEvent = DataObject.PastingEvent
            };
            input.RaiseEvent(paste);
            return paste.CommandCancelled;
        }

        public static Grid RenderRow(ItemsControl control, object item)
        {
            var presenter = new ContentPresenter { Content = item, ContentTemplate = control.ItemTemplate };
            presenter.Measure(new Size(640, 75));
            return (Grid)VisualTreeHelper.GetChild(presenter, 0);
        }
    }
}
