// ***Claude created tests***
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Edit Mode tests for <see cref="IAPLog"/>. Low value overall: they pin down the "[GG.IAP] " prefix
    /// (people filter the console and device logs by it) and the log level of each method.
    /// Ordered most important first.
    /// </summary>
    public sealed class IAPLogTests
    {
        // Why: errors must reach the console as errors, so they show up in crash and log tools.
        [Test]
        public void Error_LogsErrorWithPrefix()
        {
            LogAssert.Expect(LogType.Error, "[GG.IAP] something broke");
            IAPLog.Error("something broke");
        }

        // Why: retries and store failures are logged as warnings, and must not be lost as plain logs.
        [Test]
        public void Warn_LogsWarningWithPrefix()
        {
            LogAssert.Expect(LogType.Warning, "[GG.IAP] be careful");
            IAPLog.Warn("be careful");
        }

        // Why: info messages must not be logged as warnings or errors, which would create noise.
        [Test]
        public void Info_LogsMessageWithPrefix()
        {
            LogAssert.Expect(LogType.Log, "[GG.IAP] hello");
            IAPLog.Info("hello");
        }
    }
}
