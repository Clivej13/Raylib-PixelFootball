using System.Text.Json;
using RaylibGameFramework.Configuration;
using RaylibGameFramework.Input;
using RaylibGameFramework.Menus;
using RaylibPixelFootball.Application;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class StartupConfigTests
{
    [Fact]
    public void BlockLossHasKeyboardAndControllerBindings()
    {
        var input = InputConfigLoader.Load(Path.Combine(AppContext.BaseDirectory, "input.json"));
        var bindings = input.Bindings.Where(binding => binding.Action == "BlockLoss").ToArray();
        Assert.Contains(bindings, binding =>
            binding.Device.ToString() == "Keyboard" && binding.Input.ToString() == "L");
        Assert.Contains(bindings, binding =>
            binding.Device.ToString() == "GamepadButton" && binding.Input.ToString() == "MiddleLeft");
    }

    [Fact]
    public void ReturnerSwitchUsesEAndCatchRunMovesToT()
    {
        var input = InputConfigLoader.Load(Path.Combine(AppContext.BaseDirectory, "input.json"));
        var keyboard = input.Bindings.Where(binding =>
            binding.Device.ToString() == "Keyboard").ToArray();
        Assert.Equal("SwitchReturner", keyboard.Single(binding =>
            binding.Input.ToString() == "E").Action);
        Assert.Equal("CatchRac", keyboard.Single(binding =>
            binding.Input.ToString() == "T").Action);
    }

    [Theory]
    [InlineData("W", "Up")]
    [InlineData("A", "Left")]
    [InlineData("S", "Down")]
    [InlineData("D", "Right")]
    public void WasdNavigatesPlaySelectionAndStillMovesPlayers(string key, string direction)
    {
        var input = InputConfigLoader.Load(Path.Combine(AppContext.BaseDirectory, "input.json"));
        string[] actions = input.Bindings.Where(binding =>
                binding.Device.ToString() == "Keyboard"
                && binding.Input.ToString() == key)
            .Select(binding => binding.Action).ToArray();

        Assert.Contains("Move" + direction, actions);
        Assert.Contains("Menu" + direction, actions);
    }

    [Fact]
    public void StartupFilesLoadAndMenusReferenceAvailableActions()
    {
        string path = AppContext.BaseDirectory;
        var window = ConfigLoader.Load(Path.Combine(path, "config.json"));
        var game = JsonSerializer.Deserialize<PixelGameConfig>(
            File.ReadAllText(Path.Combine(path, "config.json")));
        var input = InputConfigLoader.Load(Path.Combine(path, "input.json"));
        var menus = MenuConfigLoader.Load(Path.Combine(path, "menu.json"));

        Assert.Equal("Pixel Football", window.WindowTitle);
        Assert.NotNull(game);
        Assert.Equal(1280, game.LogicalWidth);
        Assert.Equal(720, game.LogicalHeight);
        Assert.True(DisplayResolutions.IsWindowOption(window.WindowWidth, window.WindowHeight));
        Assert.True(DisplayResolutions.IsRenderOption(game.LogicalWidth, game.LogicalHeight));
        Assert.Contains("Main", menus.Menus.Keys);
        Assert.Contains("Pause", menus.Menus.Keys);
        Assert.Contains(menus.Menus["Main"].Items, item => item.Function == "StartGame");
        Assert.Contains(menus.Menus["Options"].Items, item => item.Function == "SetDebug");
        var windowSelector = menus.Menus["Options"].Items.Single(item => item.Function == "SetWindowResolution");
        var renderSelector = menus.Menus["Options"].Items.Single(item => item.Function == "SetRenderResolution");
        Assert.Equal(DisplayResolutions.WindowOptions, windowSelector.Options);
        Assert.Equal(DisplayResolutions.RenderOptions, renderSelector.Options);
        Assert.Equal(DisplayResolutions.Label(window.WindowWidth, window.WindowHeight),
            windowSelector.Value.GetString());
        Assert.Equal(DisplayResolutions.Label(game.LogicalWidth, game.LogicalHeight),
            renderSelector.Value.GetString());

        var actions = input.Bindings.Select(binding => binding.Action)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in menus.Menus.Values.SelectMany(menu => menu.Items))
        {
            if (item.Type == "KeyBind")
                Assert.Contains(item.Action!, actions);
            if (item.Function == "OpenMenu")
                Assert.Contains(item.Target!, menus.Menus.Keys);
        }
    }
}
