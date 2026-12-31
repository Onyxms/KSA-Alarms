using Brutal.Numerics;
using KSA;

namespace Alarms;

// The button that warps to the next morning: where your vehicle stands, or at the launch site if it is not
// on the ground. A second click stops.
public partial class Mod
{
    private const double MorningSunDegrees = 5;    // how high the sun stands then
    private const int StepsPerTurn = 240;          // how finely one turn of the planet is searched
    private const int MaxTurns = 400;              // a bit more than a year on Earth, for places near the poles
    private const double AskFromDays = 2;           // longer warps ask first, the crew could run out of air on the way

    private static UniverseTime? _morning;
    private static bool _morningClicked;            // the warp starts at the next frame, not in the middle of drawing
    private static bool _longWarpConfirmed;

    private static bool WarpingToMorning => Universe.IsAutoWarpActive && Universe.AutoWarpTime == _morning;

    private static void WarpToMorning()
    {
        var confirmed = _longWarpConfirmed;
        _longWarpConfirmed = false;
        if (Universe.CurrentSystem == null) return;
        if (Program.IsEditorOpen) { TimedAlert.CreateWarning("Leave the vehicle editor first", 4); return; }
        if (WarpingToMorning) { Universe.AutoWarpStop(resetSimulationSpeed: true); return; }
        if (!FindPlace(out var body, out var place, out var name)) return;
        if (NextMorning(body, place) is not { } morning) { TimedAlert.CreateWarning($"The sun does not rise at {name}", 5); return; }
        var days = (morning - Universe.GetElapsedTime()).Seconds() / 86400;
        if (days > AskFromDays && !confirmed)
        {
            ConfirmActionPopup.Create(() => _longWarpConfirmed = _morningClicked = true, "WARP TO MORNING",
                $"The next morning at {name} is {days:F0} days away. Make sure your crew has enough life support. Warp there?");
            Log($"asking first, morning at {name} is {days:F1} days away");
            return;
        }
        _morning = morning;
        Universe.AutoWarpTo(morning);
        TimedAlert.Create($"Warping to morning at {name}", Color.Yellow, 4);
        Log($"warping {(morning - Universe.GetElapsedTime()).Seconds() / 3600:F2} hours to morning at {name}, sun now {Sun(body, place, Universe.GetElapsedTime()):F1} degrees");
    }

    // A place on a body, as a direction that turns with it
    private static bool FindPlace(out Celestial body, out double3 place, out string name)
    {
        (body, place, name) = (null!, default, "");
        if (Program.ControlledVehicle is { } vehicle && vehicle.Parent is Celestial under)
        {
            var height = vehicle.GetPositionCci().Length();
            if (vehicle.Situation.HasAnyContact())
            {
                (body, place, name) = (under, vehicle.GetPositionCce().Transform(under.GetCce2Ccf()).Normalized(), vehicle.Id);
                return true;
            }
            var air = ((IParentBody)under).GetAtmosphereRadius();
            if (height < air || vehicle.Orbit.Periapsis < Math.Max(air, under.MaxTerrainRadius))   // an orbit that dips into the air would burn the vehicle up
            {
                TimedAlert.CreateWarning("Land or reach orbit first", 4);
                return false;
            }
        }
        if (Universe.CurrentSystem?.HomeBody is not Celestial home) return false;
        var locations = home.BodyTemplate.Locations;
        var site = locations.FirstOrDefault(l => l.Key == VehicleEditor.StartingLocation) ?? locations.FirstOrDefault();
        if (site == null) { TimedAlert.CreateWarning("There is no launch site here", 4); return false; }
        const double toDegrees = 180 / Math.PI;
        (body, place, name) = (home, home.GetDirCcfFromLatLon((double)site.Latitude * toDegrees, (double)site.Longitude * toDegrees), site.Key);
        return true;
    }

    // How high the sun stands over the horizon there, in degrees
    private static double Sun(Celestial body, double3 place, UniverseTime time)
    {
        var up = place.Transform(((IParentBody)body).GetCcf2Cce(time));
        var sun = (Universe.CurrentSystem!.GetWorldSun()!.GetPositionEcl() - body.GetPositionEcl(time)).Normalized();
        return Math.Asin(Math.Clamp(double3.Dot(up, sun), -1, 1)) * 180 / Math.PI;
    }

    private static UniverseTime? NextMorning(Celestial body, double3 place)
    {
        if (Universe.CurrentSystem?.GetWorldSun() == null) return null;
        var turn = 2 * Math.PI / Math.Abs(body.GetAngularVelocity());
        if (!double.IsFinite(turn)) turn = body.Orbit.Period;
        var step = turn / StepsPerTurn;
        var from = Universe.GetElapsedTime();
        var before = Sun(body, place, from);
        for (var i = 1; i <= StepsPerTurn * MaxTurns; i++)
        {
            var to = from + step;
            var after = Sun(body, place, to);
            if (before < MorningSunDegrees && after >= MorningSunDegrees)
            {
                double low = 0, high = step;   // narrow it down to about a second
                while (high - low > 1)
                {
                    var middle = (low + high) / 2;
                    if (Sun(body, place, from + middle) >= MorningSunDegrees) high = middle; else low = middle;
                }
                return from + high;
            }
            (from, before) = (to, after);
        }
        return null;
    }
}
