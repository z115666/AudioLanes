using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Tests;

public class ValidationTests
{
    [Theory]
    [InlineData(Ids.Speakers, true)]
    [InlineData("{0.0.1.00000000}.{ABCDEF01-2345-6789-abcd-ef0123456789}", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("{0.0.0.00000000}.{not-a-guid}", false)]
    [InlineData(@"\\?\SWD#MMDEVAPI#{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}", false)]
    [InlineData("{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}\n", false)]
    public void DeviceId_is_allow_listed(string? value, bool expected) =>
        Assert.Equal(expected, InputValidator.IsValidDeviceId(value));

    [Theory]
    [InlineData("chrome.exe", true)]
    [InlineData("Nightcore Studio.exe", true)]
    [InlineData("chrome", false)]
    [InlineData(@"C:\evil\chrome.exe", false)]
    [InlineData("../chrome.exe", false)]
    [InlineData("a\u0001.exe", false)]
    [InlineData("   ", false)]
    [InlineData("chrome.exe\n", false)]
    public void AppKey_is_a_bare_executable_name(string value, bool expected) =>
        Assert.Equal(expected, InputValidator.IsValidAppKey(value));

    [Theory]
    [InlineData("chrome", "chrome.exe")]
    [InlineData(@"C:\Program Files\Google\Chrome.EXE", "chrome.exe")]
    [InlineData("  NightcoreStudio ", "nightcorestudio.exe")]
    public void NormalizeAppKey_strips_path_and_lowercases(string input, string expected) =>
        Assert.Equal(expected, InputValidator.NormalizeAppKey(input));

    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(2f, 1f)]
    [InlineData(0.5f, 0.5f)]
    public void ClampVolume_bounds_values(float input, float expected) =>
        Assert.Equal(expected, InputValidator.ClampVolume(input));

    [Fact]
    public void Name_rejects_control_characters_and_overlong_values()
    {
        Assert.True(InputValidator.IsValidName("Auriculares (USB)"));
        Assert.False(InputValidator.IsValidName("bad\u0007name"));
        Assert.False(InputValidator.IsValidName(new string('x', InputValidator.MaxNameLength + 1)));
        Assert.False(InputValidator.IsValidName(null));
    }
}
