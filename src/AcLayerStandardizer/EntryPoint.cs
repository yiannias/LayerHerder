using System.IO;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using AcLayerStandardizer.Core;

[assembly: ExtensionApplication(typeof(AcLayerStandardizer.EntryPoint))]

namespace AcLayerStandardizer;

public class EntryPoint : IExtensionApplication
{
    private DispatcherTimer? _uiTimer;

    public void Initialize()
    {
        var config = PluginConfig.Load();

        if (string.IsNullOrWhiteSpace(config.MemoryFilePath))
        {
            config.MemoryFilePath = Path.Combine(
                PluginConfig.ConfigDirectory, "standards_memory.json");
            config.Save();
        }

        SetupMenuAndRibbon(config);

        // Once more shortly after startup, so plug-ins that loaded in the meantime
        // and this one settle into the shared menu and panel.
        ScheduleMenuAndRibbon();
        Application.SystemVariableChanged += OnSystemVariableChanged;

        try
        {
            LayerHerderHost.Install();
            IpcBridgeServer.Start();
            ActiveDrawingTracker.Start();
        }
        catch (System.Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to start IPC Bridge Server: {ex.Message}");
        }

        System.Diagnostics.Debug.WriteLine("AcLayerStandardizer loaded.");
    }

    // False while the ribbon is not ready yet.
    private static bool SetupMenuAndRibbon(PluginConfig config)
    {
        LayerHerderHost.SetupMenu(config);
        return LayerHerderHost.SetupRibbon(config);
    }

    // Runs the setup after a short delay, and again until the ribbon is ready.
    private void ScheduleMenuAndRibbon()
    {
        _uiTimer?.Stop();
        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _uiTimer.Tick += OnUiTimer;
        _uiTimer.Start();
    }

    private void OnUiTimer(object? sender, EventArgs e)
    {
        try
        {
            if (SetupMenuAndRibbon(PluginConfig.Load()))
            {
                _uiTimer?.Stop();
                _uiTimer = null;
            }
        }
        catch
        {
        }
    }

    // A workspace switch rebuilds the menu bar and the ribbon.
    private void OnSystemVariableChanged(object sender, SystemVariableChangedEventArgs e)
    {
        if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            ScheduleMenuAndRibbon();
    }

    public void Terminate()
    {
        try
        {
            ActiveDrawingTracker.Stop();
            IpcBridgeServer.Stop();
        }
        catch { }

        try { Application.SystemVariableChanged -= OnSystemVariableChanged; }
        catch { }

        _uiTimer?.Stop();
        _uiTimer = null;
    }
}
