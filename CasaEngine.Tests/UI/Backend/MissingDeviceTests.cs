using System.Reflection;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>A graphics test skipped for want of a device says why in its displayed name, and names a full table of window
/// objects (see <see cref="MissingDevice"/>). No test here creates or needs a device.</summary>
public class MissingDeviceTests
{
    private static readonly Exception Error = new InvalidOperationException("the device error");

    [Theory]
    [InlineData(MissingDevice.ProcessObjectLimit, 12_000)]
    [InlineData(30, MissingDevice.SessionObjectLimit)]
    public void AFullObjectTable_IsNamedAsTheCause(uint processObjects, uint sessionObjects)
    {
        var missing = new MissingDevice(Error, processObjects, sessionObjects);

        Assert.StartsWith("GPU TEST NOT RUN: Windows is out of window objects", missing.SkipReason);
        Assert.Contains($"{processObjects} of ", missing.SkipReason);
        Assert.Contains($"{sessionObjects} of ", missing.SkipReason);
        Assert.Contains(Error.Message, missing.SkipReason);
        Assert.Equal("SomeTests.Draws - GPU TEST NOT RUN: Windows is out of window objects", missing.NameSkippedTest("SomeTests.Draws"));
    }

    [Fact]
    public void AMachineWithoutADevice_IsNotBlamedOnWindowObjects()
    {
        var missing = new MissingDevice(Error, processObjects: 30, sessionObjects: 5_000);

        Assert.StartsWith("GPU TEST NOT RUN: no graphics device", missing.SkipReason);
        Assert.DoesNotContain("out of window objects", missing.SkipReason);
        Assert.Contains(Error.Message, missing.SkipReason);
    }

    [Fact]
    public async Task ASkippedTestCase_ReportsTheCauseInItsDisplayedName()
    {
        var missing = new MissingDevice(Error, processObjects: 30, sessionObjects: 5_000);
        using var testCase = new GpuTestCase(new NullMessageSink(), TestMethodDisplay.ClassAndMethod, TestMethodDisplayOptions.None, ThisTestMethod());
        string discoveredName = testCase.DisplayName;
        using var bus = new RecordingMessageBus();
        using var cancellation = new CancellationTokenSource();

        RunSummary summary = await GpuTestSkip.ReportAsync(testCase, missing, Array.Empty<object>(), bus, new ExceptionAggregator(), cancellation);

        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Failed);
        ITestSkipped skipped = Assert.Single(bus.Messages.OfType<ITestSkipped>());
        Assert.Equal($"{discoveredName} - GPU TEST NOT RUN: no graphics device (no GPU or no display?)", skipped.Test.DisplayName);
        Assert.Equal(missing.SkipReason, skipped.Reason);
        Assert.Equal(discoveredName, testCase.DisplayName);
    }

    // A test case needs a method that carries a fact attribute: the one of the test above is as good as any.
    private static TestMethod ThisTestMethod()
    {
        MethodInfo method = typeof(MissingDeviceTests).GetMethod(nameof(ASkippedTestCase_ReportsTheCauseInItsDisplayedName))!;
        var assembly = new TestAssembly(Reflector.Wrap(typeof(MissingDeviceTests).Assembly));
        var testClass = new TestClass(new TestCollection(assembly, null, "skipped"), Reflector.Wrap(typeof(MissingDeviceTests)));
        return new TestMethod(testClass, Reflector.Wrap(method));
    }

    private sealed class RecordingMessageBus : IMessageBus
    {
        public List<IMessageSinkMessage> Messages { get; } = new();

        public bool QueueMessage(IMessageSinkMessage message)
        {
            Messages.Add(message);
            return true;
        }

        public void Dispose()
        {
        }
    }
}
