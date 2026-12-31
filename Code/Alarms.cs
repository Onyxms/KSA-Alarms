using System.Globalization;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using KSA;
using StarMap.API;

namespace Alarms;

// Alarms that stop time warp at a moment you choose, and a warp to the next morning. The alarms belong to the game you are in, so they are kept in a small
// file next to each save.
[StarMapMod]
public partial class Mod
{
    private const string FileName = "alarms.txt";

    private sealed record Alarm(UniverseTime Time, string Name);

    private static readonly List<Alarm> _alarms = new();
    private static readonly List<Alarm> _ringing = new();
    private static List<Alarm>? _fromFile;          // read from the save that is being loaded
    private static bool _pause;                     // pause when an alarm rings, instead of going to normal speed

    private static string SettingsFile => Path.Combine(KSA.Constants.DocumentsFolderPath, "Alarms.settings.txt");

    private static bool _open, _ready;
    private static string _name = "";
    private static int _days, _hours, _minutes = 10, _before = 1;

    [StarMapAllModsLoaded]
    public void OnFullyLoaded()
    {
        try
        {
            var harmony = new Harmony("alarms.patches");
            harmony.Patch(Method(typeof(InputEvents), "ApplyInputEvents"), postfix: Hook(nameof(EveryFrame)));
            harmony.Patch(Method(typeof(UniverseData), "WriteTo", typeof(DirectoryInfo)), postfix: Hook(nameof(AfterWrite)));
            harmony.Patch(Method(typeof(UniverseData), "LoadFrom", typeof(UncompressedSave)), postfix: Hook(nameof(AfterRead)));
            harmony.Patch(Method(typeof(Program), "OnGameLoaded"), postfix: Hook(nameof(AfterGameLoaded)));
            if (File.Exists(SettingsFile)) _pause = File.ReadAllText(SettingsFile).Contains("pause=1");
            _ready = true;
            Log("ready");
        }
        catch (Exception e) { Log($"could not start, the game may have changed: {e.Message}"); }
    }

    private static void MenuClicked() => _open = !_open;

    // ---------------------------------------------------------------- ringing

    private static void EveryFrame()
    {
        try
        {
            if (_morningClicked) { _morningClicked = false; WarpToMorning(); }
            if (_alarms.Count == 0 || Universe.CurrentSystem == null) return;
            var now = Universe.GetElapsedTime();
            while (_alarms.Count > 0 && _alarms[0].Time <= now)
            {
                Ring(_alarms[0]);
                _alarms.RemoveAt(0);
            }
            if (_alarms.Count > 0) Universe.LimitNextStep(_alarms[0].Time);   // even the fastest warp cannot jump over it
        }
        catch (Exception e) { Log($"error: {e}"); }
    }

    private static void Ring(Alarm alarm)
    {
        Universe.AutoWarpStop(resetSimulationSpeed: false);
        if (_pause) Universe.SetSimulationSpeed(0.0, alert: false);
        else if (Universe.GetSimulationSpeed() > 1) Universe.SetSimulationSpeed(1.0, alert: false);
        _ringing.Add(alarm);
        TimedAlert.Create($"Alarm: {alarm.Name}", Color.Yellow, 8);
        Log($"rang '{alarm.Name}', {(Universe.GetElapsedTime() - alarm.Time).Seconds():F3} s late");
    }

    private static void Add(string name, UniverseTime time)
    {
        if (time <= Universe.GetElapsedTime()) { TimedAlert.CreateWarning("That moment has already passed", 3); return; }
        _alarms.Add(new Alarm(time, name.Trim() == "" ? "Alarm" : name.Trim().Replace('\t', ' ')));
        _alarms.Sort((a, b) => a.Time.CompareTo(b.Time));
        Log($"added '{_alarms.First(a => a.Time == time).Name}'");
    }

    // ---------------------------------------------------------------- with the saves

    private static string Text() =>
        string.Concat(_alarms.Select(a => $"{a.Time.Nanoseconds.ToString(CultureInfo.InvariantCulture)}\t{a.Name}\n"));

    private static void AfterWrite(DirectoryInfo directory)
    {
        try { if (_alarms.Count > 0) File.WriteAllText(Path.Combine(directory.FullName, FileName), Text()); }
        catch (Exception e) { Log($"the alarms could not be saved: {e.Message}"); }
    }

    private static void AfterRead(UncompressedSave uncompressedSave)
    {
        _fromFile = new List<Alarm>();
        try
        {
            var file = Path.Combine(uncompressedSave.Directory.FullName, FileName);
            if (!File.Exists(file)) return;
            foreach (var line in File.ReadAllLines(file))
            {
                var parts = line.Split('\t', 2);
                if (parts.Length == 2 && Int128.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var time))
                    _fromFile.Add(new Alarm(UniverseTime.FromNanoseconds(time), parts[1]));
            }
        }
        catch (Exception e) { Log($"the alarms could not be read: {e.Message}"); }
    }

    private static void AfterGameLoaded()
    {
        _alarms.Clear();
        _ringing.Clear();
        if (_fromFile != null) _alarms.AddRange(_fromFile.OrderBy(a => a.Time.Nanoseconds));
        _fromFile = null;
    }

    // ---------------------------------------------------------------- the windows

    [StarMapAfterGui]
    public void OnAfterGui(double dt)
    {
        if (!_ready || Universe.CurrentSystem == null || Program.IsEditorOpen) return;
        if (_ringing.Count > 0) DrawRinging();
        if (_open) DrawList();
    }

    private static void DrawRinging()
    {
        var screen = ImGui.GetMainViewport();
        var size = new float2(360, 160) * ImGuiHelper.InterfaceScale;
        ImGui.SetNextWindowPos(screen.Pos + new float2((screen.Size.X - size.X) / 2, screen.Size.Y / 4), ImGuiCond.Appearing);
        if (!ConsoleStyle.BeginWindow("AlarmRinging", "ALARM", "MOD", size)) return;
        ConsoleStyle.BeginBody();
        foreach (var alarm in _ringing) ImGui.TextWrapped(alarm.Name);
        ConsoleStyle.EndBody();
        ConsoleStyle.BeginFooter();
        ConsoleStyle.FooterRightAlign(ConsoleWidgets.ButtonWidth("OK"));
        if (ConsoleWidgets.PrimaryButton("OK")) _ringing.Clear();
        ConsoleStyle.EndFooter();
        ConsoleStyle.EndWindow();
    }

    private static void DrawList()
    {
        var scale = ImGuiHelper.InterfaceScale;
        if (!ConsoleStyle.BeginWindow("AlarmList", "ALARMS", "MOD", ref _open, new float2(480, 510) * scale)) return;
        ConsoleStyle.BeginBody();
        ConsoleStyle.PushWidgetStyle();
        var now = Universe.GetElapsedTime();

        if (_alarms.Count == 0) ImGui.TextDisabled("No alarms yet"u8);
        Alarm? remove = null;
        if (_alarms.Count > 0 && ImGui.BeginTable("alarms"u8, 3, ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn("name"u8, ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("time"u8, ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("buttons"u8, ImGuiTableColumnFlags.WidthFixed);
            for (var i = 0; i < _alarms.Count; i++)
            {
                ImGui.PushID(i);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.Text(_alarms[i].Name);
                ImGui.TableNextColumn();
                ImGui.Text($"in {Duration((_alarms[i].Time - now).Seconds())}");
                ImGui.TableNextColumn();
                if (ImGui.SmallButton("Warp to"u8)) InputEvents.AutoWarpBuffer.Add(new InputEvents.AutoWarpData { WarpToTime = _alarms[i].Time });
                ImGui.SameLine();
                if (ImGui.SmallButton("Delete"u8)) remove = _alarms[i];
                ImGui.PopID();
            }
            ImGui.EndTable();
        }
        if (remove != null) _alarms.Remove(remove);

        ImGui.SeparatorText("New alarm"u8);
        ImGui.SetNextItemWidth(250 * scale);
        var input = new ImInputString(64, _name);
        if (ImGui.InputText("name"u8, input)) _name = input.ToString();
        Number("days"u8, ref _days, 100000);
        ImGui.SameLine();
        Number("hours"u8, ref _hours, 23);
        ImGui.SameLine();
        Number("minutes"u8, ref _minutes, 59);
        if (ConsoleWidgets.PrimaryButton("ADD"))
        {
            Add(_name, now + (_days * 86400.0 + _hours * 3600.0 + _minutes * 60.0));
            _name = "";
        }

        ImGui.SeparatorText("Before something in your orbit"u8);
        Number("minutes before"u8, ref _before, 100000);
        if (Program.ControlledVehicle is { } vehicle)
        {
            var flying = !vehicle.Situation.HasAnyContact();
            var never = UniverseTime.EndOfTime;
            Event("APOAPSIS", "Apoapsis", flying ? OnThisOrbit(vehicle, vehicle.NextApoapsisTime) : never, now, vehicle);
            ImGui.SameLine();
            Event("PERIAPSIS", "Periapsis", flying ? OnThisOrbit(vehicle, vehicle.NextPeriapsisTime) : never, now, vehicle);
            ImGui.SameLine();
            Event("NEXT BODY", "Next body", flying ? vehicle.NextPatchEventTime : never, now, vehicle);
            ImGui.SameLine();
            Event("BURN", "Burn", vehicle.FlightComputer.Burn?.IgnitionTime ?? never, now, vehicle);
        }
        else ImGui.TextDisabled("Fly a vehicle to use these"u8);

        ImGui.SeparatorText("Next morning"u8);
        if (ConsoleWidgets.Button(WarpingToMorning ? "STOP WARP" : "WARP TO MORNING")) _morningClicked = true;

        ImGui.Separator();
        if (ImGui.Checkbox("Pause when an alarm rings"u8, ref _pause))
        {
            try { File.WriteAllText(SettingsFile, _pause ? "pause=1\n" : "pause=0\n"); }
            catch (Exception e) { Log($"the settings could not be saved: {e.Message}"); }
        }
        ConsoleStyle.PopWidgetStyle();
        ConsoleStyle.EndBody();
        ConsoleStyle.EndWindow();
    }

    private static void Number(ReadOnlySpan<byte> label, ref int value, int max)
    {
        ImGui.SetNextItemWidth(60 * ImGuiHelper.InterfaceScale);
        ImGui.InputInt(label, ref value, 0);
        value = Math.Clamp(value, 0, max);
    }

    // A vehicle that leaves this body first never gets to that point
    private static UniverseTime OnThisOrbit(Vehicle vehicle, UniverseTime time) =>
        time <= vehicle.NextPatchEventTime ? time : UniverseTime.EndOfTime;

    private static void Event(string label, string name, UniverseTime time, UniverseTime now, Vehicle vehicle)
    {
        var alarm = time >= UniverseTime.EndOfTime ? time : time - _before * 60.0;
        var possible = time < UniverseTime.EndOfTime && alarm > now;
        ConsoleStyle.PushDisabled(!possible);
        if (ConsoleWidgets.Button(label) && possible) Add($"{name} of {vehicle.Id}", alarm);
        ConsoleStyle.PopDisabled();
    }

    private static string Duration(double seconds)
    {
        if (seconds >= 86400) return $"{Math.Floor(seconds / 86400):0} d {Math.Floor(seconds % 86400 / 3600):0} h";
        if (seconds >= 3600) return $"{Math.Floor(seconds / 3600):0} h {Math.Floor(seconds % 3600 / 60):0} m";
        return $"{Math.Floor(seconds / 60):0} m {Math.Floor(seconds % 60):0} s";
    }
}
