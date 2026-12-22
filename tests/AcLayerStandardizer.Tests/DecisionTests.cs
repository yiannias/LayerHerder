using Xunit;
using AcLayerStandardizer.Core;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Tests;

public class DecisionTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("EXECUTEFUNCTION", 1)] // how AutoCAD may report our own request
    [InlineData("executefunction", 64)]
    [InlineData("", 1)]
    public void Our_own_request_does_not_count_as_busy(string names, int active)
    {
        Assert.Null(CommandState.BusyReason(names, active));
    }

    [Theory]
    [InlineData("LINE", 1)]
    [InlineData("EXECUTEFUNCTION'ZOOM", 3)]
    [InlineData("LINE'ZOOM", 3)]
    [InlineData("", 8)]
    [InlineData("EXECUTEFUNCTION", 33)]
    public void The_users_work_is_busy_and_the_message_says_what_was_seen(string names, int active)
    {
        var reason = CommandState.BusyReason(names, active);

        Assert.Contains($"CMDNAMES='{names}', CMDACTIVE={active}", reason);
    }

    [Fact]
    public void An_erased_record_is_never_found_or_opened()
    {
        var records = new[] { (Name: "A", Erased: true, Id: 1), (Name: "A", Erased: false, Id: 2) };

        var found = LiveLookup.TryFind(
            records,
            r => r.Erased,
            r => r.Erased ? throw new InvalidOperationException("eWasErased") : r.Name,
            "a",
            out var record);

        Assert.True(found);
        Assert.Equal(2, record.Id);
    }

    [Fact]
    public void An_object_that_refuses_does_not_stop_the_others()
    {
        var changed = new List<int>();

        var refused = Changes.TryEach(new[] { 1, 2, 3 }, i =>
        {
            if (i == 2) throw new InvalidOperationException("proxy");
            changed.Add(i);
        });

        Assert.Equal(new[] { 2 }, refused);
        Assert.Equal(new[] { 1, 3 }, changed);
    }

    [Fact]
    public void A_merge_that_changes_what_is_visible_is_warned_about()
    {
        Assert.Null(Visibility.MergeWarning(new[] { ("A", true, "B", true), ("C", false, "D", false) }));

        var warning = Visibility.MergeWarning(new[] { ("OFF", true, "B", false), ("C", false, "D", true) });

        Assert.Contains("Hidden objects on OFF will show", warning);
        Assert.Contains("Objects on C will be hidden", warning);
    }

    [Fact]
    public void The_drawing_is_given_a_hash_and_never_the_path()
    {
        var stamp = RollbackStamp.Next(null, @"S:\Client Name\a.dwg");

        Assert.DoesNotContain("Client", stamp.PathHash, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PathHash.Of(@"s:\client name\A.DWG"), stamp.PathHash);
    }

    [Fact]
    public void Each_process_gets_its_own_pipe_and_passes_it_to_its_window()
    {
        Assert.NotEqual(Session.PipeName(1), Session.PipeName(2));
        Assert.Equal(" --pipe=p", Session.WindowArguments("p", null));
        Assert.Equal(" --pipe=p \"--settings=D:\\a b\"", Session.WindowArguments("p", @"D:\a b"));
    }

    [Fact]
    public async Task A_request_AutoCAD_never_accepts_times_out_and_cannot_run_later()
    {
        var runs = 0;
        var job = new CommandJob<int>(() => ++runs);
        var never = new TaskCompletionSource<bool>();

        var waiting = CommandDispatch.RunAsync(job, () => never.Task, TimeSpan.FromMilliseconds(20));
        var first = await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(5)));

        Assert.Same(waiting, first);
        await Assert.ThrowsAsync<TimeoutException>(() => waiting);
        job.Run();
        Assert.Equal(0, runs);
    }

    [Fact]
    public async Task A_refused_request_is_reported_at_once_and_withdraws_the_job()
    {
        var runs = 0;
        var job = new CommandJob<int>(() => ++runs);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CommandDispatch.RunAsync(
            job, () => Task.FromException(new InvalidOperationException("busy")), TimeSpan.FromSeconds(30)));
        job.Run();

        Assert.Equal(0, runs);
    }
}
