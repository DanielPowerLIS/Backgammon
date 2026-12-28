using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class BorneOffAreaControlTests
    {
        [TestMethod]
        [DataRow(CheckerColor.Blue, 3, nameof(Resources.TextBlock_BlueBorneOffCount))]
        [DataRow(CheckerColor.Pink, 15, nameof(Resources.TextBlock_PinkBorneOffCount))]
        public void ApplyCheckers_ValidCount_ShowsCountAndCheckersForThatColor(
            CheckerColor color, int count, string labelKey)
        {
            var control = new BorneOffAreaControl();
            string format = Resources.ResourceManager.GetString(labelKey, Resources.Culture);

            control.ApplyCheckers(count, color);

            bool correctColor = control.stackPanelCheckers.Children
                .OfType<CheckerControl>()
                .All(checker => checker.CheckerColor == color);
            Assert.AreEqual((count, string.Format(format, count), true),
                (control.stackPanelCheckers.Children.Count, control.textBlockCheckerCount.Text, correctColor));
        }

        [TestMethod]
        public void ApplyCheckers_CountResetsToZero_RemovesOldCheckersAndHighlight()
        {
            var control = new BorneOffAreaControl();
            control.ApplyCheckers(3, CheckerColor.Blue);
            control.SetHighlighted(true);

            control.ApplyCheckers(0, CheckerColor.Blue);

            Assert.AreEqual((0, false), (control.stackPanelCheckers.Children.Count, control.IsHitTestVisible));
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(16)]
        public void ApplyCheckers_CountOutsideRange_ThrowsArgumentOutOfRangeException(int count)
        {
            var control = new BorneOffAreaControl();

            Assert.Throws<ArgumentOutOfRangeException>(() => control.ApplyCheckers(count, CheckerColor.Blue));
        }

        [TestMethod]
        public void ApplyCheckers_UnassignedColor_ThrowsArgumentOutOfRangeException()
        {
            var control = new BorneOffAreaControl();

            Assert.Throws<ArgumentOutOfRangeException>(() => control.ApplyCheckers(1, CheckerColor.None));
        }

        [TestMethod]
        public void AreaClick_HighlightEnabled_RaisesSelectionOnce()
        {
            var control = new BorneOffAreaControl();
            control.ApplyCheckers(2, CheckerColor.Blue);
            var senders = new List<object>();
            control.Selected += (sender, args) => senders.Add(sender);
            Click(control);
            control.SetHighlighted(true);

            Click(control);

            CollectionAssert.AreEqual(new[] { control }, senders);
        }

        private static void Click(UIElement element)
        {
            var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonUpEvent
            };
            element.RaiseEvent(click);
        }
    }
}
