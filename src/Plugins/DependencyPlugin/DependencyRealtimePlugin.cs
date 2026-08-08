using DynamicPlugin.Contracts;
using PrivatePluginDependency;

namespace DependencyPlugin;

public sealed class DependencyRealtimePlugin : IPlugin
{
    public string Id => "dependency";

    public string DisplayName => DependencyMessage.Ready();

    public bool IsReady { get; private set; }

    public async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(25, cancellationToken);
        IsReady = true;
    }

    public void Dispose() => IsReady = false;
}
