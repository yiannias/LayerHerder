namespace AcLayerStandardizer.Core;

/// <summary>
/// Work handed to an AutoCAD command. It runs at most once. If the command does not
/// start in time, the job is withdrawn so it cannot change the drawing afterwards.
/// </summary>
public sealed class CommandJob<T>(Func<T> work)
{
    private const int Waiting = 0, Started = 1, Withdrawn = 2;

    private readonly TaskCompletionSource<T> _result =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _state = Waiting;

    public void Run()
    {
        if (Interlocked.CompareExchange(ref _state, Started, Waiting) != Waiting) return;
        try { _result.TrySetResult(work()); }
        catch (Exception ex) { _result.TrySetException(ex); }
    }

    /// <summary>Stops a job that has not started from ever running.</summary>
    public void Withdraw() => Interlocked.CompareExchange(ref _state, Withdrawn, Waiting);

    public async Task<T> ResultAsync(TimeSpan startTimeout)
    {
        var finished = await Task.WhenAny(_result.Task, Task.Delay(startTimeout)).ConfigureAwait(false);
        if (finished != _result.Task
            && Interlocked.CompareExchange(ref _state, Withdrawn, Waiting) == Waiting)
            throw new TimeoutException(
                "AutoCAD did not start the change. Finish or cancel the current command and try again. "
                + "No changes were made.");
        return await _result.Task.ConfigureAwait(false);
    }
}
