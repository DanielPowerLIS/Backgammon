using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Layout;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Settings.Logging;

namespace Backgammon.Client.Tests
{
    [TestClass]
    public class Log4NetApplicationLoggerTests
    {
        private static readonly string SensitiveMarker =
            "password=private-password; code=123456; session=private-session; email=private@example.test";

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Log4NetApplicationLoggerTests));

        [TestMethod]
        public void LogInformation_ValidArguments_StoresFormattedEvent()
        {
            MemoryAppender memoryAppender = LogManager
                .GetRepository(typeof(Log4NetApplicationLogger).Assembly)
                .GetAppenders()
                .OfType<MemoryAppender>()
                .Single();

            string operationId = Guid.NewGuid().ToString();
            string expectedMessage = $"Test operation {operationId} completed with 42 points.";

            ApplicationLogger.LogInformation(
                "Test operation {0} completed with {1} points.", operationId, 42);

            LoggingEvent[] matchingEvents = memoryAppender.GetEvents()
                .Where(logEvent => logEvent.RenderedMessage == expectedMessage)
                .ToArray();

            LoggingEvent matchingEvent = matchingEvents.FirstOrDefault();
            var expected = (1, Level.Info, typeof(Log4NetApplicationLoggerTests).FullName);
            var actual = (matchingEvents.Length, matchingEvent?.Level, matchingEvent?.LoggerName);

            Assert.AreEqual(expected, actual);
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void LogException_ThrownException_StoresOnlyAllowedDetails(int logLevel)
        {
            Exception innerException = CaptureException(0, null);
            Exception errorException = CaptureException(0, innerException);
            errorException.Data["SensitiveData"] = SensitiveMarker;
            string operationId = Guid.NewGuid().ToString();

            LogException(logLevel, errorException, operationId);

            LoggingEvent logEvent = GetEvent(operationId);
            var layout = new PatternLayout("%message%newline%exception");
            var outputWriter = new StringWriter();
            layout.Format(outputWriter, logEvent);
            string renderedOutput = outputWriter.ToString();

            var requiredFragments = new[]
            {
                "ExceptionType: System.InvalidOperationException", "CausedBy:",
                nameof(ThrowException), nameof(CaptureException)
            };
            var forbiddenFragments = new[]
            {
                SensitiveMarker, "SensitiveData", "C:\\Private", ".cs:", "System.Int32",
                "System.Exception innerException", "private-password", "123456", "private-session",
                "private@example.test", "https://example.test"
            };
            string missingFragments = string.Join(", ",
                requiredFragments.Where(fragment => !renderedOutput.Contains(fragment)));
            string leakedFragments = string.Join(", ", forbiddenFragments.Where(renderedOutput.Contains));
            var expected = (GetExpectedLevel(logLevel), (Exception)null, string.Empty, string.Empty, string.Empty);
            var actual = (logEvent.Level, logEvent.ExceptionObject, logEvent.GetExceptionString(),
                missingFragments, leakedFragments);

            Assert.AreEqual(expected, actual,
                "Compare log level, raw exception, raw exception text, missing fragments, and leaked fragments.");
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void LogException_UnthrownException_UsesUnavailableTrace(int logLevel)
        {
            var errorException = new InvalidOperationException(SensitiveMarker);
            string operationId = Guid.NewGuid().ToString();

            LogException(logLevel, errorException, operationId);

            LoggingEvent logEvent = GetEvent(operationId);

            bool hasUnavailableTrace = logEvent.RenderedMessage.Contains("Trace: <unavailable>");
            bool containsSensitiveMarker = logEvent.RenderedMessage.Contains(SensitiveMarker);

            Assert.AreEqual((true, false, (Exception)null),
                (hasUnavailableTrace, containsSensitiveMarker, logEvent.ExceptionObject));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void LogException_NullException_StoresOnlyOperationMessage(int logLevel)
        {
            string operationId = Guid.NewGuid().ToString();

            LogException(logLevel, null, operationId);

            LoggingEvent logEvent = GetEvent(operationId);
            string expectedMessage = $"Test operation {operationId} failed.";

            Assert.AreEqual((expectedMessage, (Exception)null), (logEvent.RenderedMessage, logEvent.ExceptionObject));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void LogException_LongTrace_LimitsTraceFrames(int logLevel)
        {
            Exception errorException = CaptureException(20, null);
            string operationId = Guid.NewGuid().ToString();

            LogException(logLevel, errorException, operationId);

            LoggingEvent logEvent = GetEvent(operationId);
            string[] traceSections = logEvent.RenderedMessage.Split(
                new[] { " -> " }, StringSplitOptions.None);

            bool hasOmittedFramesNotice = logEvent.RenderedMessage.Contains("[further frames omitted]");
            bool containsCaptureFrame = logEvent.RenderedMessage.Contains(nameof(CaptureException));

            Assert.AreEqual((9, true, false), (traceSections.Length, hasOmittedFramesNotice, containsCaptureFrame));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void LogException_DeepExceptionChain_LimitsCauseCount(int logLevel)
        {
            Exception errorException = new FormatException(SensitiveMarker);

            for (int exceptionIndex = 0; exceptionIndex < 4; exceptionIndex++)
            {
                errorException = new InvalidOperationException(SensitiveMarker, errorException);
            }

            string operationId = Guid.NewGuid().ToString();

            LogException(logLevel, errorException, operationId);

            LoggingEvent logEvent = GetEvent(operationId);
            string[] causeSections = logEvent.RenderedMessage.Split(
                new[] { "CausedBy:" }, StringSplitOptions.None);

            bool hasOmittedCausesNotice = logEvent.RenderedMessage.Contains("Further causes omitted.");
            bool containsDeepestCause = logEvent.RenderedMessage.Contains("System.FormatException");
            bool containsSensitiveMarker = logEvent.RenderedMessage.Contains(SensitiveMarker);

            Assert.AreEqual((3, true, false, false),
                (causeSections.Length, hasOmittedCausesNotice, containsDeepestCause, containsSensitiveMarker));
        }

        private static void LogException(
            int logLevel, Exception errorException, string operationId)
        {
            if (logLevel == 2)
            {
                ApplicationLogger.LogFatal(errorException, "Test operation {0} failed.", operationId);
            }
            else if (logLevel == 1)
            {
                ApplicationLogger.LogWarning(errorException, "Test operation {0} failed.", operationId);
            }
            else
            {
                ApplicationLogger.LogError(errorException, "Test operation {0} failed.", operationId);
            }
        }

        private static Level GetExpectedLevel(int logLevel)
        {
            Level expectedLevel = Level.Error;

            if (logLevel == 1)
            {
                expectedLevel = Level.Warn;
            }
            else if (logLevel == 2)
            {
                expectedLevel = Level.Fatal;
            }

            return expectedLevel;
        }

        private static LoggingEvent GetEvent(string operationId)
        {
            MemoryAppender memoryAppender = LogManager
                .GetRepository(typeof(Log4NetApplicationLogger).Assembly)
                .GetAppenders()
                .OfType<MemoryAppender>()
                .Single();

            LoggingEvent logEvent = memoryAppender.GetEvents()
                .Single(savedEvent => savedEvent.RenderedMessage.Contains(operationId));

            return logEvent;
        }

        private static Exception CaptureException(int frameDepth, Exception innerException)
        {
            Exception capturedException = null;

            try
            {
                ThrowException(frameDepth, innerException);
            }
            catch (InvalidOperationException errorException)
            {
                capturedException = errorException;
            }

            return capturedException;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowException(int frameDepth, Exception innerException)
        {
            if (frameDepth > 0)
            {
                ThrowException(frameDepth - 1, innerException);

                return;
            }

            throw new InvalidOperationException(SensitiveMarker, innerException)
            {
                Source = "C:\\Private\\client.cs",
                HelpLink = "https://example.test/?session=private-session"
            };
        }
    }
}
