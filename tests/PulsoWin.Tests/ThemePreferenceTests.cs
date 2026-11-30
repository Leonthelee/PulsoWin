// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
using PulsoWin.Presentation.Services;

namespace PulsoWin.Tests;

public class ThemePreferenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pulsowin-tema-" + Guid.NewGuid().ToString("N"));
    private string File => Path.Combine(_dir, "tema.txt");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Without_a_saved_choice_the_app_starts_dark() => Assert.False(ThemePreference.LoadIsLight(File));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_choice_survives_a_restart(bool light)
    {
        Assert.True(ThemePreference.Save(light, File));
        Assert.Equal(light, ThemePreference.LoadIsLight(File));
    }

    [Fact]
    public void An_unknown_value_falls_back_to_dark()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "neón");
        Assert.False(ThemePreference.LoadIsLight(File));
    }
}
