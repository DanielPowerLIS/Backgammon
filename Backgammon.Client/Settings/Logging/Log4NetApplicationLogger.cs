using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

using log4net;

namespace Backgammon.Client.Settings.Logging
{
    public sealed class Log4NetApplicationLogger : IApplicationLogger
    {
        private static readonly int MaximumExceptionCount = 3;
        private static readonly int MaximumTraceFrameCount = 8;

        private readonly ILog _applicationLogger;

        public Log4NetApplicationLogger(Type sourceType)
        {
            if (sourceType == null)
            {
                throw new ArgumentNullException(nameof(sourceType));
            }

            _applicationLogger = LogManager.GetLogger(sourceType);
        }

        public void LogInformation(
            string messageTemplate,
            params object[] argumentValues)
        {
            _applicationLogger.InfoFormat(
                CultureInfo.InvariantCulture,
                messageTemplate,
                argumentValues);
        }

        public void LogWarning(
            string messageTemplate,
            params object[] argumentValues)
        {
            _applicationLogger.WarnFormat(
                CultureInfo.InvariantCulture,
                messageTemplate,
                argumentValues);
        }

        public void LogWarning(
            Exception warningException,
            string messageTemplate,
            params object[] argumentValues)
        {
            if (!_applicationLogger.IsWarnEnabled)
            {
                return;
            }

            string formattedMessage = FormatExceptionMessage(
                warningException, messageTemplate, argumentValues);

            _applicationLogger.Warn(formattedMessage);
        }

        public void LogError(
            Exception errorException,
            string messageTemplate,
            params object[] argumentValues)
        {
            if (!_applicationLogger.IsErrorEnabled)
            {
                return;
            }

            string formattedMessage = FormatExceptionMessage(
                errorException, messageTemplate, argumentValues);

            _applicationLogger.Error(formattedMessage);
        }

        public void LogDebug(
            string messageTemplate,
            params object[] argumentValues)
        {
            _applicationLogger.DebugFormat(
                CultureInfo.InvariantCulture,
                messageTemplate,
                argumentValues);
        }

        public void LogFatal(
            Exception errorException,
            string messageTemplate,
            params object[] argumentValues)
        {
            if (!_applicationLogger.IsFatalEnabled)
            {
                return;
            }

            string formattedMessage = FormatExceptionMessage(
                errorException, messageTemplate, argumentValues);

            _applicationLogger.Fatal(formattedMessage);
        }

        private static string FormatExceptionMessage(
            Exception errorException, string messageTemplate, object[] argumentValues)
        {
            string formattedMessage = string.Format(
                CultureInfo.InvariantCulture, messageTemplate, argumentValues);

            if (errorException != null)
            {
                string exceptionDetails = FormatExceptionDetails(errorException);

                formattedMessage = string.Concat(formattedMessage, " | ", exceptionDetails);
            }

            return formattedMessage;
        }

        private static string FormatExceptionDetails(Exception errorException)
        {
            var detailsBuilder = new StringBuilder();
            Exception currentException = errorException;
            int exceptionCount = 0;

            while (currentException != null && exceptionCount < MaximumExceptionCount)
            {
                if (exceptionCount > 0)
                {
                    detailsBuilder.Append(" | CausedBy: ");
                }

                detailsBuilder.Append("ExceptionType: ");
                detailsBuilder.Append(currentException.GetType().FullName);
                detailsBuilder.Append(". Trace: ");

                string exceptionTrace = FormatExceptionTrace(currentException);

                detailsBuilder.Append(exceptionTrace);
                currentException = currentException.InnerException;
                exceptionCount++;
            }

            if (currentException != null)
            {
                detailsBuilder.Append(" | Further causes omitted.");
            }

            string formattedDetails = detailsBuilder.ToString();

            return formattedDetails;
        }

        private static string FormatExceptionTrace(Exception errorException)
        {
            var exceptionTrace = new StackTrace(errorException, false);
            var traceBuilder = new StringBuilder();
            int frameCount = Math.Min(exceptionTrace.FrameCount, MaximumTraceFrameCount);

            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                if (frameIndex > 0)
                {
                    traceBuilder.Append(" -> ");
                }

                StackFrame traceFrame = exceptionTrace.GetFrame(frameIndex);
                string frameName = FormatTraceFrame(traceFrame);

                traceBuilder.Append(frameName);
            }

            if (exceptionTrace.FrameCount > MaximumTraceFrameCount)
            {
                traceBuilder.Append(" -> [further frames omitted]");
            }

            if (frameCount == 0)
            {
                traceBuilder.Append("<unavailable>");
            }

            string formattedTrace = traceBuilder.ToString();

            return formattedTrace;
        }

        private static string FormatTraceFrame(StackFrame traceFrame)
        {
            MethodBase traceMethod = traceFrame?.GetMethod();
            string frameName = "<unavailable>";

            if (traceMethod != null)
            {
                string typeName = traceMethod.DeclaringType?.FullName ?? "<unknown>";

                frameName = string.Concat(typeName, ".", traceMethod.Name);
            }

            return frameName;
        }
    }
}
