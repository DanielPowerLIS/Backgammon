using System.Windows.Media;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class CheckerControlTests
    {
        [TestMethod]
        [DataRow(CheckerColor.Blue, "#FF00C9F2", "#FFE795EC")]
        [DataRow(CheckerColor.Pink, "#FFE795EC", "#FF00C9F2")]
        public void CheckerColor_ChangePlayerColor_AppliesFillAndOutline(
            CheckerColor checkerColor, string expectedFill, string expectedOutline)
        {
            var control = new CheckerControl();

            control.CheckerColor = checkerColor;

            Assert.AreEqual((expectedFill, expectedOutline),
                (control.ellipseChecker.Fill.ToString(), control.ellipseChecker.Stroke.ToString()));
        }

        [TestMethod]
        public void SetHighlighted_SelectionCleared_RestoresNormalOutline()
        {
            var control = new CheckerControl { CheckerColor = CheckerColor.Blue };
            control.SetHighlighted(true);
            Color selected = ((SolidColorBrush)control.ellipseChecker.Stroke).Color;

            control.SetHighlighted(false);

            Assert.AreEqual((Colors.White, "#FFE795EC", false),
                (selected, control.ellipseChecker.Stroke.ToString(), control.IsHighlighted));
        }
    }
}
