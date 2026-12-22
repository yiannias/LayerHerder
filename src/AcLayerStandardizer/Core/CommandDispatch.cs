namespace AcLayerStandardizer.Core;

public static class CommandDispatch
{
    /// <summary>
    /// Asks for the job to be queued and waits for it. The start clock runs from before
    /// the request, so one that AutoCAD accepts late cannot change the drawing.
    /// </summary>
    public static async Task<T> RunAsync<T>(CommandJob<T> job, Func<Task> request, TimeSpan startTimeout)
    {
        var result = job.ResultAsync(startTimeout);
        var asked = request();
        if (await Task.WhenAny(result, asked).ConfigureAwait(false) == asked && asked.IsFaulted)
        {
            job.Withdraw();
            await asked.ConfigureAwait(false);
        }
        return await result.ConfigureAwait(false);
    }
}
