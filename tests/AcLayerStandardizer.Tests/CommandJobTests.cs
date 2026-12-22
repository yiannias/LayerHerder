using Xunit;
using AcLayerStandardizer.Core;

namespace AcLayerStandardizer.Tests;

public class CommandJobTests
{
    [Fact]
    public async Task A_job_that_runs_returns_its_result()
    {
        var job = new CommandJob<int>(() => 7);

        job.Run();

        Assert.Equal(7, await job.ResultAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task A_job_that_fails_reports_the_failure()
    {
        var job = new CommandJob<int>(() => throw new InvalidOperationException("locked"));

        job.Run();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => job.ResultAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("locked", error.Message);
    }

    [Fact]
    public async Task A_job_that_never_starts_is_withdrawn_and_cannot_run_later()
    {
        var runs = 0;
        var job = new CommandJob<int>(() => ++runs);

        await Assert.ThrowsAsync<TimeoutException>(() => job.ResultAsync(TimeSpan.FromMilliseconds(20)));
        job.Run();

        Assert.Equal(0, runs);
    }

    [Fact]
    public async Task A_started_job_is_waited_for_however_long_it_takes()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var job = new CommandJob<int>(() =>
        {
            started.Set();
            release.Wait();
            return 1;
        });
        var run = Task.Run(job.Run);
        started.Wait();

        var result = job.ResultAsync(TimeSpan.FromMilliseconds(1));
        await Task.Delay(50);
        Assert.False(result.IsCompleted);
        release.Set();

        Assert.Equal(1, await result);
        await run;
    }
}
