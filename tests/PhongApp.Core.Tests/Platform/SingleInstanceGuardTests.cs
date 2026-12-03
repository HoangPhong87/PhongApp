using PhongApp.Core.Platform;

namespace PhongApp.Core.Tests.Platform;

public sealed class SingleInstanceGuardTests
{
    private readonly string _appId = $"PhongApp.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void TryAcquire_FirstInstance_ReturnsGuard()
    {
        var acquired = SingleInstanceGuard.TryAcquire(_appId, out var guard);

        using (guard)
        {
            Assert.True(acquired);
            Assert.NotNull(guard);
        }
    }

    [Fact]
    public void TryAcquire_WhileHeld_ReturnsFalse()
    {
        Assert.True(SingleInstanceGuard.TryAcquire(_appId, out var first));
        using (first)
        {
            var acquired = SingleInstanceGuard.TryAcquire(_appId, out var second);

            Assert.False(acquired);
            Assert.Null(second);
        }
    }

    [Fact]
    public void TryAcquire_AfterDispose_SucceedsAgain()
    {
        Assert.True(SingleInstanceGuard.TryAcquire(_appId, out var first));
        first.Dispose();

        var acquired = SingleInstanceGuard.TryAcquire(_appId, out var again);

        using (again)
        {
            Assert.True(acquired);
        }
    }

    [Fact]
    public async Task SignalFirstInstance_WhileHeld_RaisesActivationRequested()
    {
        Assert.True(SingleInstanceGuard.TryAcquire(_appId, out var guard));
        using (guard)
        {
            var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            guard.ActivationRequested += (_, _) => raised.TrySetResult();

            var signalled = SingleInstanceGuard.SignalFirstInstance(_appId);

            Assert.True(signalled);
            await raised.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task SignalFirstInstance_Twice_RaisesTwice()
    {
        Assert.True(SingleInstanceGuard.TryAcquire(_appId, out var guard));
        using (guard)
        {
            var count = 0;
            var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            guard.ActivationRequested += (_, _) =>
            {
                if (Interlocked.Increment(ref count) == 2)
                {
                    second.TrySetResult();
                }
            };

            SingleInstanceGuard.SignalFirstInstance(_appId);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            SingleInstanceGuard.SignalFirstInstance(_appId);

            await second.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public void SignalFirstInstance_NoFirstInstance_ReturnsFalse() =>
        Assert.False(SingleInstanceGuard.SignalFirstInstance(_appId));

    [Fact]
    public void SignalFirstInstance_AfterGuardDisposed_ReturnsFalse()
    {
        Assert.True(SingleInstanceGuard.TryAcquire(_appId, out var guard));
        guard.Dispose();

        Assert.False(SingleInstanceGuard.SignalFirstInstance(_appId));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(@"a\b")]
    public void TryAcquire_InvalidAppId_Throws(string appId) =>
        Assert.ThrowsAny<ArgumentException>(() => SingleInstanceGuard.TryAcquire(appId, out _));
}
