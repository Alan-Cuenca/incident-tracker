using IncidentTracker.Application.Services;

namespace IncidentTracker.Application.Tests;

public class InProcessUnitOfWorkTests
{
    private readonly InProcessUnitOfWork _sut = new();

    [Fact]
    public async Task AfterCommit_RunsOnlyOnceTheOperationHasFinished()
    {
        var log = new List<string>();

        await _sut.ExecuteAsync(async () =>
        {
            await _sut.AfterCommitAsync(() => { log.Add("notify"); return Task.CompletedTask; });
            log.Add("work");
        });

        Assert.Equal(new[] { "work", "notify" }, log);
    }

    [Fact]
    public async Task AfterCommit_IsDiscarded_WhenTheOperationThrows()
    {
        var notified = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ExecuteAsync(async () =>
        {
            await _sut.AfterCommitAsync(() => { notified = true; return Task.CompletedTask; });
            throw new InvalidOperationException();
        }));

        Assert.False(notified);
    }

    [Fact]
    public async Task NestedCalls_JoinTheOuterOne_AndWaitForItsCommit()
    {
        var log = new List<string>();

        await _sut.ExecuteAsync(async () =>
        {
            await _sut.ExecuteAsync(async () =>
            {
                await _sut.AfterCommitAsync(() => { log.Add("inner notify"); return Task.CompletedTask; });
                log.Add("inner work");
            });
            log.Add("outer work");
        });

        Assert.Equal(new[] { "inner work", "outer work", "inner notify" }, log);
    }

    [Fact]
    public async Task OutsideAnOperation_AfterCommitRunsImmediately()
    {
        var ran = false;
        await _sut.AfterCommitAsync(() => { ran = true; return Task.CompletedTask; });
        Assert.True(ran);
    }

    [Fact]
    public async Task AFailedOperation_DoesNotLeaveTheUnitOfWorkStuckInsideATransaction()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ExecuteAsync(() => throw new InvalidOperationException()));

        var ran = false;
        await _sut.AfterCommitAsync(() => { ran = true; return Task.CompletedTask; });
        Assert.True(ran);
    }
}
