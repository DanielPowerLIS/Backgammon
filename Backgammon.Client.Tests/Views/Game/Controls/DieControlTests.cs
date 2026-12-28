using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class DieControlTests
    {
        private const int GridWidth = 3;

        [TestMethod]
        [DataRow(1, new[] { 4 })]
        [DataRow(2, new[] { 0, 8 })]
        [DataRow(3, new[] { 0, 4, 8 })]
        [DataRow(4, new[] { 0, 2, 6, 8 })]
        [DataRow(5, new[] { 0, 2, 4, 6, 8 })]
        [DataRow(6, new[] { 0, 2, 3, 5, 6, 8 })]
        public void DieValue_FaceChanges_ShowsExpectedPipPositions(int face, int[] expected)
        {
            var control = new DieControl { DieValue = face == 1 ? 6 : 1 };

            control.DieValue = face;

            var positions = new List<int>();
            foreach (Ellipse dot in control.GridDots.Children.OfType<Ellipse>())
            {
                if (dot.Visibility == Visibility.Visible)
                {
                    positions.Add(Grid.GetRow(dot) * GridWidth + Grid.GetColumn(dot));
                }
            }

            CollectionAssert.AreEqual(expected, positions);
        }

        [TestMethod]
        public void DieColor_ChangePlayerColor_RecolorsBorderAndEveryPip()
        {
            var control = new DieControl { DieValue = 5, DieColor = CheckerColor.Blue };

            control.DieColor = CheckerColor.Pink;

            Color border = ((SolidColorBrush)control.BorderDie.BorderBrush).Color;
            bool pipsMatchBorder = true;
            foreach (Ellipse dot in control.GridDots.Children.OfType<Ellipse>())
            {
                pipsMatchBorder &= ((SolidColorBrush)dot.Fill).Color == border;
            }

            Assert.AreEqual((Color.FromRgb(0xE7, 0x95, 0xEC), true), (border, pipsMatchBorder));
        }
    }
}
