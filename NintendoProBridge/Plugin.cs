using System.Numerics;
using System.Text.Json;
using System.Diagnostics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace NintendoProBridge;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/npro";
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly WindowSystem windowSystem = new("NintendoProBridge");
    private readonly SettingsWindow settingsWindow;
    private readonly ProControllerInput controllerInput;

    public string Name => "Nintendo Pro Bridge";

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commandManager, IGameInteropProvider interop)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        var configDirectory = pluginInterface.ConfigDirectory?.FullName
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "XIVLauncher", "pluginConfigs", "NintendoProBridge");
        var settingsPath = Path.Combine(configDirectory, "settings.json");
        var firstRun = !File.Exists(settingsPath);
        var settings = PluginSettings.Load(settingsPath);
        var saveLock = new object();
        Action saveSettings = () =>
        {
            lock (saveLock) Save(settingsPath, settings);
        };

        controllerInput = new ProControllerInput(interop, settings, saveSettings);
        settingsWindow = new SettingsWindow(settings, controllerInput,
            saveSettings, () => pluginInterface.UiLanguage);
        windowSystem.AddWindow(settingsWindow);

        pluginInterface.UiBuilder.Draw += Draw;
        pluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        commandManager.AddHandler(Command, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Nintendo Pro Bridge settings.",
        });

        if (firstRun) settingsWindow.IsOpen = true;
    }

    public void Dispose()
    {
        commandManager.RemoveHandler(Command);
        pluginInterface.UiBuilder.Draw -= Draw;
        pluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        windowSystem.RemoveAllWindows();
        controllerInput.Dispose();
    }

    private void Draw() => windowSystem.Draw();
    private void OpenSettings() => settingsWindow.IsOpen = true;
    private void OnCommand(string command, string arguments) => settingsWindow.IsOpen = !settingsWindow.IsOpen;

    private static void Save(string path, PluginSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(settings, PluginSettings.JsonOptions));
    }
}

internal sealed class SettingsWindow : Window
{
    private const string WindowId = "###NintendoProBridgeSettings";

    private static readonly (ExtraButtonMapping Value, string TextKey)[] ExtraButtonOptions =
    [
        (ExtraButtonMapping.None, "mappingNone"),
        (ExtraButtonMapping.A, "mappingA"), (ExtraButtonMapping.B, "mappingB"),
        (ExtraButtonMapping.X, "mappingX"), (ExtraButtonMapping.Y, "mappingY"),
        (ExtraButtonMapping.L, "mappingL"), (ExtraButtonMapping.R, "mappingR"),
        (ExtraButtonMapping.ZL, "mappingZL"), (ExtraButtonMapping.ZR, "mappingZR"),
        (ExtraButtonMapping.LeftStick, "mappingLeftStick"),
        (ExtraButtonMapping.RightStick, "mappingRightStick"),
        (ExtraButtonMapping.Plus, "mappingPlus"), (ExtraButtonMapping.Minus, "mappingMinus"),
        (ExtraButtonMapping.DPadUp, "mappingDPadUp"),
        (ExtraButtonMapping.DPadDown, "mappingDPadDown"),
        (ExtraButtonMapping.DPadLeft, "mappingDPadLeft"),
        (ExtraButtonMapping.DPadRight, "mappingDPadRight"),
    ];

    private readonly PluginSettings settings;
    private readonly ProControllerInput controller;
    private readonly Action save;
    private readonly Func<string> language;

    public SettingsWindow(PluginSettings settings, ProControllerInput controller, Action save, Func<string> language)
        : base(LocalizedText.Get("windowTitle") + WindowId)
    {
        this.settings = settings;
        this.controller = controller;
        this.save = save;
        this.language = language;
        Size = new Vector2(300, 360);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        WindowName = T("windowTitle") + WindowId;
        ImGui.TextWrapped(T("intro"));
        ImGui.Spacing();
        ImGui.TextColored(controller.IsConnected
                ? new Vector4(.3f, 1f, .45f, 1f)
                : new Vector4(1f, .7f, .2f, 1f),
            T(controller.IsConnected ? "connected" : "disconnected"));
        ImGui.TextWrapped(T(controller.IsConnected ? "activeDetail" : "connectDetail"));
        if (!string.IsNullOrWhiteSpace(controller.LastError))
            ImGui.TextColored(new Vector4(1f, .55f, .3f, 1f), T("readError"));

        var devices = controller.AvailableDevices;
        var selectedDevice = devices.FirstOrDefault(device =>
            string.Equals(device.Path, settings.SelectedDevicePath, StringComparison.OrdinalIgnoreCase));
        var devicePreview = string.IsNullOrWhiteSpace(settings.SelectedDevicePath)
            ? T("automaticDevice")
            : selectedDevice?.DisplayName ?? T("selectedDeviceMissing");
        ImGui.Text(T("controllerDevice"));
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##controllerDevice", devicePreview))
        {
            var automatic = string.IsNullOrWhiteSpace(settings.SelectedDevicePath);
            if (ImGui.Selectable(T("automaticDevice"), automatic)) controller.SelectDevice(null);
            if (automatic) ImGui.SetItemDefaultFocus();
            for (var index = 0; index < devices.Count; index++)
            {
                var device = devices[index];
                var selected = string.Equals(device.Path, settings.SelectedDevicePath,
                    StringComparison.OrdinalIgnoreCase);
                if (ImGui.Selectable($"{device.DisplayName}##device{index}", selected))
                    controller.SelectDevice(device.Path);
                if (selected) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        if (ImGui.Button(T("refreshDevices"))) controller.RefreshDevices();

        ImGui.Separator();
        var changed = false;
        var enabled = settings.Enabled;
        var focusOnly = settings.FocusOnly;
        var enableRumble = settings.EnableRumble;
        var swapAb = settings.SwapAb;
        var swapXy = settings.SwapXy;
        var confirmWithA = settings.ConfirmWithA;
        var leftDeadzone = settings.LeftDeadzone;
        var rightDeadzone = settings.RightDeadzone;
        changed |= ImGui.Checkbox(T("enabled"), ref enabled);
        ImGui.SameLine();
        changed |= ImGui.Checkbox(T("focusOnly"), ref focusOnly);
        changed |= ImGui.Checkbox(T("enableRumble"), ref enableRumble);
        ImGui.SameLine();
        if (!controller.IsConnected || !enabled || !enableRumble) ImGui.BeginDisabled();
        if (ImGui.Button(T("testRumble"))) controller.TestRumble();
        if (!controller.IsConnected || !enabled || !enableRumble) ImGui.EndDisabled();
        changed |= ImGui.Checkbox(T("swapAb"), ref swapAb);
        changed |= ImGui.Checkbox(T("swapXy"), ref swapXy);
        changed |= ImGui.Checkbox(T("confirmWithA"), ref confirmWithA);
        ImGui.TextWrapped(T("confirmWithAGuide"));
        changed |= ImGui.SliderFloat(T("leftDeadzone"), ref leftDeadzone, 0f, .5f, "%.2f");
        changed |= ImGui.SliderFloat(T("rightDeadzone"), ref rightDeadzone, 0f, .5f, "%.2f");
        settings.Enabled = enabled;
        settings.FocusOnly = focusOnly;
        settings.EnableRumble = enableRumble;
        settings.SwapAb = swapAb;
        settings.SwapXy = swapXy;
        settings.ConfirmWithA = confirmWithA;
        settings.LeftDeadzone = leftDeadzone;
        settings.RightDeadzone = rightDeadzone;

        var switch2Selected = selectedDevice?.Kind == ControllerKind.Switch2Pro ||
            (string.IsNullOrWhiteSpace(settings.SelectedDevicePath) &&
             controller.ActiveControllerKind == ControllerKind.Switch2Pro);
        if (switch2Selected)
        {
            ImGui.Separator();
            ImGui.Text(T("switch2Mapping"));
            ImGui.TextWrapped(T("switch2MappingGuide"));
            var cMapping = settings.CButtonMapping;
            var glMapping = settings.GlButtonMapping;
            var grMapping = settings.GrButtonMapping;
            changed |= DrawMappingCombo("C", ref cMapping);
            changed |= DrawMappingCombo("GL", ref glMapping);
            changed |= DrawMappingCombo("GR", ref grMapping);
            settings.CButtonMapping = cMapping;
            settings.GlButtonMapping = glMapping;
            settings.GrButtonMapping = grMapping;
        }
        if (changed) save();

        ImGui.Separator();
        ImGui.Text(T("stickCalibration"));
        ImGui.TextWrapped(T("calibrationGuide"));
        var calibrationMode = controller.CurrentCalibrationMode;
        if (calibrationMode == CalibrationMode.None)
        {
            if (!controller.IsConnected) ImGui.BeginDisabled();
            if (ImGui.Button(T("calibrateCenter"))) controller.StartCenterCalibration();
            ImGui.SameLine();
            if (ImGui.Button(T("calibrateRange"))) controller.StartRangeCalibration();
            if (!controller.IsConnected) ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button(T("resetCalibration"))) controller.ResetCalibration();
        }
        else if (calibrationMode == CalibrationMode.Center)
        {
            ImGui.TextColored(new Vector4(1f, .75f, .2f, 1f), T("centerInProgress"));
            if (ImGui.Button(T("cancelCalibration"))) controller.CancelCalibration();
        }
        else
        {
            ImGui.TextColored(new Vector4(1f, .75f, .2f, 1f),
                string.Format(T("rangeInProgress"), controller.LeftRangeDirectionsCaptured,
                    controller.RightRangeDirectionsCaptured));
            if (ImGui.Button(T("finishCalibration"))) controller.FinishRangeCalibration();
            ImGui.SameLine();
            if (ImGui.Button(T("cancelCalibration"))) controller.CancelCalibration();
        }

        var calibrationResult = controller.LastCalibrationResult;
        if (calibrationResult != CalibrationResult.None)
        {
            var successful = calibrationResult != CalibrationResult.RangeIncomplete;
            var resultKey = calibrationResult switch
            {
                CalibrationResult.CenterComplete => "centerComplete",
                CalibrationResult.RangeComplete => "rangeComplete",
                CalibrationResult.RangeIncomplete => "rangeIncomplete",
                CalibrationResult.Reset => "calibrationReset",
                CalibrationResult.Disconnected => "calibrationDisconnected",
                _ => "calibrationReset",
            };
            ImGui.TextColored(successful
                ? new Vector4(.3f, 1f, .45f, 1f)
                : new Vector4(1f, .55f, .3f, 1f), T(resultKey));
        }

        ImGui.Spacing();
        ImGui.TextDisabled(T("command"));
    }

    private static string T(string key) => LocalizedText.Get(key);

    private bool DrawMappingCombo(string sourceButton, ref ExtraButtonMapping mapping)
    {
        var changed = false;
        var currentMapping = mapping;
        var current = ExtraButtonOptions.FirstOrDefault(option => option.Value == currentMapping);
        var preview = T(string.IsNullOrEmpty(current.TextKey) ? "mappingNone" : current.TextKey);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo($"{sourceButton}##mapping{sourceButton}", preview))
        {
            foreach (var option in ExtraButtonOptions)
            {
                var selected = mapping == option.Value;
                if (ImGui.Selectable(T(option.TextKey), selected))
                {
                    mapping = option.Value;
                    changed = true;
                }
                if (selected) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        return changed;
    }
}

internal static class LocalizedText
{
    private static readonly Dictionary<string, string> Values = new()
    {
        ["windowTitle"] = "Nintendo Pro Bridge Settings",
        ["intro"] = "Use a Nintendo Switch Pro Controller as an FFXIV gamepad.",
        ["connected"] = "Connected",
        ["disconnected"] = "No readable Pro Controller detected",
        ["activeDetail"] = "FFXIV gamepad input is active.",
        ["connectDetail"] = "Connect the controller and press any button. If Steam has exclusive access, disable Steam Input for this game and reconnect.",
        ["readError"] = "The controller exists but cannot currently be read; Steam or another controller tool may have exclusive access.",
        ["controllerDevice"] = "Controller device",
        ["automaticDevice"] = "Select automatically",
        ["selectedDeviceMissing"] = "Selected device is not connected",
        ["refreshDevices"] = "Refresh devices",
        ["enabled"] = "Enable controller support",
        ["focusOnly"] = "Only when the game window is focused",
        ["enableRumble"] = "Enable rumble",
        ["testRumble"] = "Test",
        ["swapAb"] = "Swap A / B",
        ["swapXy"] = "Swap X / Y",
        ["confirmWithA"] = "Confirm with A, cancel with B",
        ["confirmWithAGuide"] = "Outside the cross hotbar A and B act as confirm and cancel. While ZL or ZR is held they keep their position.",
        ["leftDeadzone"] = "Left stick deadzone",
        ["rightDeadzone"] = "Right stick deadzone",
        ["switch2Mapping"] = "Switch 2 Pro extra button mapping",
        ["switch2MappingGuide"] = "Choose the FFXIV gamepad button produced by C, GL, and GR.",
        ["mappingNone"] = "Not mapped",
        ["mappingA"] = "A button",
        ["mappingB"] = "B button",
        ["mappingX"] = "X button",
        ["mappingY"] = "Y button",
        ["mappingL"] = "L button",
        ["mappingR"] = "R button",
        ["mappingZL"] = "ZL button",
        ["mappingZR"] = "ZR button",
        ["mappingLeftStick"] = "Left stick button",
        ["mappingRightStick"] = "Right stick button",
        ["mappingPlus"] = "+ button",
        ["mappingMinus"] = "- button",
        ["mappingDPadUp"] = "D-pad up",
        ["mappingDPadDown"] = "D-pad down",
        ["mappingDPadLeft"] = "D-pad left",
        ["mappingDPadRight"] = "D-pad right",
        ["stickCalibration"] = "Stick calibration",
        ["calibrationGuide"] = "Calibrate the centered sticks first. Then start full-range calibration and rotate both sticks around their full outer edge.",
        ["calibrateCenter"] = "Calibrate center",
        ["calibrateRange"] = "Full-range calibration",
        ["resetCalibration"] = "Reset",
        ["centerInProgress"] = "Release both sticks. Sampling for 1 second…",
        ["rangeInProgress"] = "Rotate the sticks around the outer edge: left {0}/8, right {1}/8.",
        ["finishCalibration"] = "Finish",
        ["cancelCalibration"] = "Cancel",
        ["centerComplete"] = "Center calibration complete.",
        ["rangeComplete"] = "Full-range calibration complete.",
        ["rangeIncomplete"] = "Each stick needs all 8 endpoints. Keep rotating them around the outer edge.",
        ["calibrationReset"] = "Stick calibration reset.",
        ["calibrationDisconnected"] = "Controller disconnected; calibration cancelled.",
        ["command"] = "Settings command: /npro",
    };

    public static string Get(string key) => Values[key];
}

public sealed class PluginSettings
{
    public string Language { get; set; } = "auto";
    public bool Enabled { get; set; } = true;
    public bool FocusOnly { get; set; }
    public bool EnableRumble { get; set; } = true;
    public bool SwapAb { get; set; }
    public bool SwapXy { get; set; }
    public bool ConfirmWithA { get; set; } = true;
    public float LeftDeadzone { get; set; } = .35f;
    public float RightDeadzone { get; set; } = .35f;
    public string? SelectedDevicePath { get; set; }
    public ExtraButtonMapping CButtonMapping { get; set; }
    public ExtraButtonMapping GlButtonMapping { get; set; }
    public ExtraButtonMapping GrButtonMapping { get; set; }
    public StickCalibration LeftStickCalibration { get; set; } = new();
    public StickCalibration RightStickCalibration { get; set; } = new();
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static PluginSettings Load(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<PluginSettings>(File.ReadAllText(path), JsonOptions) ?? new();
            settings.LeftStickCalibration ??= new();
            settings.RightStickCalibration ??= new();
            settings.LeftStickCalibration.Validate();
            settings.RightStickCalibration.Validate();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or JsonException) { return new(); }
    }
}

public enum ExtraButtonMapping
{
    None, A, B, X, Y, L, R, ZL, ZR, LeftStick, RightStick, Plus, Minus,
    DPadUp, DPadDown, DPadLeft, DPadRight,
}

public sealed class StickCalibration
{
    private const int MaximumRadius = 5792;
    public int CenterX { get; set; } = 2048;
    public int CenterY { get; set; } = 2048;
    public int MinimumX { get; set; } = 500;
    public int MaximumX { get; set; } = 3500;
    public int MinimumY { get; set; } = 500;
    public int MaximumY { get; set; } = 3500;
    public int[] DirectionalRanges { get; set; } = CreateDefaultDirectionalRanges();

    public void SetCenter(int x, int y)
    {
        CenterX = Math.Clamp(x, 1, 4094);
        CenterY = Math.Clamp(y, 1, 4094);
        Validate();
    }

    public void SetDirectionalRanges(IReadOnlyList<int> ranges)
    {
        if (ranges.Count != 8) throw new ArgumentException("Eight directional ranges are required.", nameof(ranges));
        DirectionalRanges = ranges.Select(radius => Math.Clamp(radius, 256, MaximumRadius)).ToArray();
        MaximumX = Math.Clamp(CenterX + DirectionalRanges[0], CenterX + 1, 4095);
        MaximumY = Math.Clamp(CenterY + DirectionalRanges[2], CenterY + 1, 4095);
        MinimumX = Math.Clamp(CenterX - DirectionalRanges[4], 0, CenterX - 1);
        MinimumY = Math.Clamp(CenterY - DirectionalRanges[6], 0, CenterY - 1);
        Validate();
    }

    public void Reset()
    {
        CenterX = CenterY = 2048;
        MinimumX = MinimumY = 500;
        MaximumX = MaximumY = 3500;
        DirectionalRanges = CreateDefaultDirectionalRanges();
    }

    public void Validate()
    {
        CenterX = Math.Clamp(CenterX, 1, 4094);
        CenterY = Math.Clamp(CenterY, 1, 4094);
        MinimumX = Math.Clamp(MinimumX, 0, CenterX - 1);
        MaximumX = Math.Clamp(MaximumX, CenterX + 1, 4095);
        MinimumY = Math.Clamp(MinimumY, 0, CenterY - 1);
        MaximumY = Math.Clamp(MaximumY, CenterY + 1, 4095);
        if (DirectionalRanges is null || DirectionalRanges.Length != 8)
            DirectionalRanges = CreateDirectionalRangesFromAxes();
        else
            DirectionalRanges = DirectionalRanges.Select(radius =>
                Math.Clamp(radius, 256, MaximumRadius)).ToArray();
    }

    private static int[] CreateDefaultDirectionalRanges() =>
        Enumerable.Repeat(1500, 8).ToArray();

    private int[] CreateDirectionalRangesFromAxes()
    {
        var ranges = new int[8];
        for (var index = 0; index < ranges.Length; index++)
        {
            var angle = index * Math.PI / 4;
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            var xRadius = cos >= 0 ? MaximumX - CenterX : CenterX - MinimumX;
            var yRadius = sin >= 0 ? MaximumY - CenterY : CenterY - MinimumY;
            var inverseSquared = cos * cos / (xRadius * xRadius) + sin * sin / (yRadius * yRadius);
            ranges[index] = Math.Clamp((int)Math.Round(1 / Math.Sqrt(inverseSquared)), 256, MaximumRadius);
        }
        return ranges;
    }
}
