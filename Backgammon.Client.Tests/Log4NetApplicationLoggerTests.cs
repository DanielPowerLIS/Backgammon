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

            Assert.AreEqual(1, matchingEvents.Length);
            Assert.AreEqual(Level.Info, matchingEvents[0].Level);
            Assert.AreEqual(
                typeof(Log4NetApplicationLoggerTests).FullName,
                matchingEvents[0].LoggerName);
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

            Assert.AreEqual(GetExpectedLevel(logLevel), logEvent.Level);
            Assert.IsNull(logEvent.ExceptionObject);
            Assert.AreEqual(string.Empty, logEvent.GetExceptionString());
            StringAssert.Contains(renderedOutput, "ExceptionType: System.InvalidOperationException");
            StringAssert.Contains(renderedOutput, "CausedBy:");
            StringAssert.Contains(renderedOutput, nameof(ThrowException));
            StringAssert.Contains(renderedOutput, nameof(CaptureException));
            Assert.IsFalse(renderedOutput.Contains(SensitiveMarker));
            Assert.IsFalse(renderedOutput.Contains("SensitiveData"));
            Assert.IsFalse(renderedOutput.Contains("C:\\Private"));
            Assert.IsFalse(renderedOutput.Contains(".cs:"));
            Assert.IsFalse(renderedOutput.Contains("System.Int32"));
            Assert.IsFalse(renderedOutput.Contains("System.Exception innerException"));

            foreach (string sensitiveValue in new[]
            {
                "private-password", "123456", "private-session", "private@example.test", "https://example.test"
            })
            {
                Assert.IsFalse(renderedOutput.Contains(sensitiveValue));
            }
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

            StringAssert.Contains(logEvent.RenderedMessage, "Trace: <unavailable>");
            Assert.IsFalse(logEvent.RenderedMessage.Contains(SensitiveMarker));
            Assert.IsNull(logEvent.ExceptionObject);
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

            Assert.AreEqual(expectedMessage, logEvent.RenderedMessage);
            Assert.IsNull(logEvent.ExceptionObject);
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

            Assert.AreEqual(9, traceSections.Length);
            StringAssert.Contains(logEvent.RenderedMessage, "[further frames omitted]");
            Assert.IsFalse(logEvent.RenderedMessage.Contains(nameof(CaptureException)));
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

            Assert.AreEqual(3, causeSections.Length);
            StringAssert.Contains(logEvent.RenderedMessage, "Further causes omitted.");
            Assert.IsFalse(logEvent.RenderedMessage.Contains("System.FormatException"));
            Assert.IsFalse(logEvent.RenderedMessage.Contains(SensitiveMarker));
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