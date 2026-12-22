using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;

namespace AcLayerStandardizer.Commands;

/// <summary>
/// Changes asked for by the window run inside a real AutoCAD command, so that each
/// Apply or Purge is one step of AutoCAD's undo.
/// </summary>
public static class RunPendingCommand
{
    private const string Name = "LH_RUNPENDING";

    private static Action? _pending;

    // Call in AutoCAD's command context. The queued command runs after the caller returns.
    internal static void Queue(Document document, Action run)
    {
        if (Convert.ToInt32(Application.GetSystemVariable("CMDACTIVE")) != 0)
            throw new InvalidOperationException(
                "AutoCAD is busy with a command. Finish or cancel it and try again. No changes were made.");
        _pending = run;
        document.SendStringToExecute($"ACLAYERSTD.{Name} ", true, false, false);
    }

    [CommandMethod("ACLAYERSTD", "LH_RUNPENDING", CommandFlags.Modal)]
    public static void RunPending()
    {
        var run = _pending;
        _pending = null;
        run?.Invoke();
    }
}
