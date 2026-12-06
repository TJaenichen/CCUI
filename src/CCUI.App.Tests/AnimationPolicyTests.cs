using CCUI.App.Hosting;
using CCUI.Core.Settings;

namespace CCUI.App.Tests;

public sealed class AnimationPolicyTests
{
    [Theory]
    [InlineData("On", false, false, true, true)]
    [InlineData("On", false, true, true, false)] // frozen over Remote Desktop
    [InlineData("On", false, true, false, true)] // unless the option is off
    [InlineData("Off", true, false, true, false)]
    [InlineData("System", true, false, true, true)]
    [InlineData("System", false, false, true, false)]
    [InlineData("system", true, true, true, false)]
    public void TheSettingAndTheSessionDecideTogether(string setting, bool systemAnimations, bool remote, bool freeze, bool expected)
    {
        var appearance = new AppearanceOptions { Animations = setting, FreezeOnRemoteDesktop = freeze };
        Assert.Equal(expected, AnimationPolicy.Enabled(appearance, systemAnimations, remote));
    }

    [Fact]
    public void AskingWindowsForTheSessionTypeDoesNotThrow() => _ = AnimationPolicy.IsRemoteSession;
}
