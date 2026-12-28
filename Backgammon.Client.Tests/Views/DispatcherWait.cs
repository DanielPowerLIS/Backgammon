using System;
using System.Diagnostics;
using System.Windows.Threading;

namespace Backgammon.Client.Tests.Views
{
    internal static class DispatcherWait
    {
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(15);
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        public static void Until(Func<bool> condition)
        {
            if (condition())
            {
                return;
            }

            var frame = new DispatcherFrame();
            Stopwatch elapsed = Stopwatch.StartNew();
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = PollInterval };
            void CheckState(object sender, EventArgs args)
            {
                frame.Continue = !condition() && elapsed.Elapsed < Timeout;
            }

            timer.Tick += CheckState;
            try
            {
                timer.Start();
                Dispatcher.PushFrame(frame);
            }
            finally
            {
                timer.Stop();
                timer.Tick -= CheckState;
            }

            if (!condition())
            {
                throw new TimeoutException("The view did not reach the expected state.");
            }
        }
    }
}
