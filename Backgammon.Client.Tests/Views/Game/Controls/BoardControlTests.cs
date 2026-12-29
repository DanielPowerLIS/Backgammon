using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers.Game;
using Backgammon.Client.GameReference;
using Backgammon.Client.Views.Game.Controls;
using Backgammon.Client.Views.Game.Models;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class BoardControlTests
    {
        private const int PinkBarPoint = 0;
        private const int BlueBarPoint = 25;
        private const int FirstTopPoint = 13;
        private const int FirstBottomPoint = 12;

        [TestMethod]
        public void RenderBoard_InitialBoard_DrawsFifteenCheckersOfEachColor()
        {
            var control = new BoardControl();

            control.RenderBoard(BoardState.CreateInitial());

            CheckerControl[] checkers = GetCheckers(control);
            int blue = checkers.Count(checker => checker.CheckerColor == CheckerColor.Blue);
            int pink = checkers.Count(checker => checker.CheckerColor == CheckerColor.Pink);
            Assert.AreEqual((15, 15), (blue, pink));
        }

        [TestMethod]
        public void RenderBoard_NewSnapshot_ReplacesPreviousCheckers()
        {
            var control = new BoardControl();
            control.RenderBoard(BoardState.CreateInitial());
            var updatedBoard = new BoardState();
            PlaceCheckers(updatedBoard, FirstTopPoint, CheckerColor.Blue, 1);

            control.RenderBoard(updatedBoard);

            int[] occupiedPoints = GetCheckers(control).Select(checker => checker.PointNumber).ToArray();
            Assert.AreSequenceEqual(new[] { FirstTopPoint }, occupiedPoints);
        }

        [TestMethod]
        public void RenderBoard_CapturedCheckers_AppearOnTheirOwnBars()
        {
            var control = new BoardControl();
            var state = new BoardState { BlueOnBar = 2, PinkOnBar = 1 };

            control.RenderBoard(state);

            var expected = new[]
            {
                (BlueBarPoint, CheckerColor.Blue), (BlueBarPoint, CheckerColor.Blue), (PinkBarPoint, CheckerColor.Pink)
            };
            var actual = GetCheckers(control).Select(checker => (checker.PointNumber, checker.CheckerColor)).ToArray();
            Assert.AreSequenceEqual(expected, actual, SequenceOrder.InAnyOrder);
        }

        [TestMethod]
        public void RenderBoard_BorneOffCheckers_AppearInTheCorrespondingAreas()
        {
            var control = new BoardControl();
            var state = new BoardState { BlueBorneOff = 3, PinkBorneOff = 2 };

            control.RenderBoard(state);

            Assert.AreEqual((3, 2),
                (control.blueBorneOffArea.stackPanelCheckers.Children.Count,
                    control.pinkBorneOffArea.stackPanelCheckers.Children.Count));
        }

        [TestMethod]
        [DataRow(FirstTopPoint, 3, 40.0)]
        [DataRow(FirstTopPoint, 5, 25.0)]
        [DataRow(FirstBottomPoint, 3, -40.0)]
        public void RenderBoard_StackedCheckers_SpacesFromTheCorrectEdge(
            int pointNumber, int checkerCount, double expectedSpacing)
        {
            var control = new BoardControl();
            var state = new BoardState();
            PlaceCheckers(state, pointNumber, CheckerColor.Blue, checkerCount);

            control.RenderBoard(state);

            CheckerControl[] checkers = GetCheckers(control);
            double spacing = Canvas.GetTop(checkers[1]) - Canvas.GetTop(checkers[0]);
            Assert.AreEqual(expectedSpacing, spacing, 0.001);
        }

        [TestMethod]
        public void HighlightCheckers_OnlyOnePointAvailable_HighlightsItsEntireStack()
        {
            var control = new BoardControl();
            var state = new BoardState();
            PlaceCheckers(state, FirstTopPoint, CheckerColor.Blue, 2);
            PlaceCheckers(state, FirstBottomPoint, CheckerColor.Blue, 1);
            control.RenderBoard(state);

            control.HighlightCheckers(new[] { FirstTopPoint });

            int[] highlightedPoints = GetCheckers(control)
                .Where(checker => checker.IsHighlighted)
                .Select(checker => checker.PointNumber)
                .ToArray();
            Assert.AreSequenceEqual(new[] { FirstTopPoint, FirstTopPoint }, highlightedPoints);
        }

        [TestMethod]
        public void HighlightCheckers_EmptyAvailablePoints_ClearsPreviousHighlights()
        {
            var control = new BoardControl();
            control.RenderBoard(new BoardState { BlueOnBar = 1 });
            control.HighlightCheckers(new[] { BlueBarPoint });

            control.HighlightCheckers(Array.Empty<int>());

            Assert.IsFalse(GetCheckers(control).Single().IsHighlighted);
        }

        [TestMethod]
        public void HighlightDestinations_NewPoint_ReplacesPreviousDestination()
        {
            var control = new BoardControl();
            Polygon[] polygons = GetPoints(control);
            control.HighlightDestinations(new[] { FirstTopPoint });

            control.HighlightDestinations(new[] { FirstBottomPoint });

            Assert.AreEqual((Colors.Transparent, Color.FromArgb(0x66, 0x00, 0xC9, 0xF2)),
                (((SolidColorBrush)polygons[0].Fill).Color, ((SolidColorBrush)polygons[12].Fill).Color));
        }

        [TestMethod]
        [DataRow(CheckerColor.Blue, true, false)]
        [DataRow(CheckerColor.Pink, false, true)]
        public void HighlightDestinations_BearingOffAllowed_EnablesOnlyCurrentPlayersArea(
            CheckerColor color, bool blueEnabled, bool pinkEnabled)
        {
            var control = new BoardControl();

            control.HighlightDestinations(new[] { BoardPointSelection.BorneOffDestinationPointNumber }, color);

            Assert.AreEqual((blueEnabled, pinkEnabled),
                (control.blueBorneOffArea.IsHitTestVisible, control.pinkBorneOffArea.IsHitTestVisible));
        }

        [TestMethod]
        public void CheckerClick_HighlightedSource_RaisesCheckerSelection()
        {
            var control = new BoardControl();
            control.RenderBoard(new BoardState { BlueOnBar = 1 });
            control.HighlightCheckers(new[] { BlueBarPoint });
            var selected = new List<BoardPointSelection>();
            control.CheckerSelected += (sender, selection) => selected.Add(selection);
            CheckerControl checker = GetCheckers(control).Single();

            Click(checker);

            Assert.AreSequenceEqual(
                new[] { BlueBarPoint }, selected.Select(selection => selection.PointNumber).ToArray());
        }

        [TestMethod]
        public void CheckerClick_OccupiedDestination_RaisesDestinationSelection()
        {
            var control = new BoardControl();
            var state = new BoardState();
            PlaceCheckers(state, FirstTopPoint, CheckerColor.Pink, 1);
            control.RenderBoard(state);
            control.HighlightDestinations(new[] { FirstTopPoint });
            var selected = new List<BoardPointSelection>();
            control.DestinationSelected += (sender, selection) => selected.Add(selection);
            CheckerControl checker = GetCheckers(control).Single();

            Click(checker);

            Assert.AreSequenceEqual(
                new[] { FirstTopPoint }, selected.Select(selection => selection.PointNumber).ToArray());
        }

        [TestMethod]
        public void PointClick_OnlyHighlightedPoint_RaisesDestinationSelection()
        {
            var control = new BoardControl();
            Polygon[] points = GetPoints(control);
            control.HighlightDestinations(new[] { FirstBottomPoint });
            var selected = new List<BoardPointSelection>();
            control.DestinationSelected += (sender, selection) => selected.Add(selection);

            Click(points[0]);
            Click(points[12]);

            Assert.AreSequenceEqual(new[] { FirstBottomPoint },
                selected.Select(selection => selection.PointNumber).ToArray());
        }

        private static void PlaceCheckers(BoardState board, int pointNumber, CheckerColor color, int count)
        {
            BoardPoint point = board.GetPoint(pointNumber);
            point.Owner = color;
            point.Count = count;
        }

        private static CheckerControl[] GetCheckers(BoardControl control)
        {
            return control.CanvasBoard.Children.OfType<CheckerControl>().ToArray();
        }

        private static Polygon[] GetPoints(BoardControl control)
        {
            return control.CanvasBoard.Children.OfType<Polygon>().ToArray();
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
