using System.Runtime.InteropServices;
using System.Windows;
using CCUI.Core.Settings;

namespace CCUI.App.Hosting;

/// <summary>
/// Whether decorative animation (the working spinner, the mesh) runs: the Appearance:Animations setting, and the
/// option to freeze everything while CCUI is drawn over Remote Desktop, where every frame crosses the wire.
/// </summary>
public static partial class AnimationPolicy
{
    private const int RemoteSessionMetric = 0x1000;

    /// <summary>True when this process runs inside a Remote Desktop session. Asked of Windows each time, because a
    /// session can be taken over from the console or from a remote client while CCUI runs.</summary>
    public static bool IsRemoteSession => GetSystemMetrics(RemoteSessionMetric) != 0;

    public static bool Enabled(AppearanceOptions appearance) =>
        Enabled(appearance, SystemParameters.ClientAreaAnimation, IsRemoteSession);

    /// <summary>The decision itself, with the environment passed in so it can be tested.</summary>
    public static bool Enabled(AppearanceOptions appearance, bool systemAnimations, bool remoteSession)
    {
        var wanted = appearance.Animations.Trim().ToUpperInvariant() switch
        {
            "OFF" => false,
            "SYSTEM" => systemAnimations,
            _ => true,
        };
        return wanted && !(appearance.FreezeOnRemoteDesktop && remoteSession);
    }

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);
}
