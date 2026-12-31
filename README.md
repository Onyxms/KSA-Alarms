# Alarms

Alarms that stop time warp at the moment you choose, and a button that warps to the next morning, for Kitten Space Agency.

- Click Mods > QoLity in the menu bar and choose Alarms, to see your alarms and to add one.
- Set one for a number of days, hours and minutes from now.
- Or set one some minutes before your next apoapsis, periapsis, change of body or burn.
- When an alarm rings, the game goes back to normal speed and shows its name. You can also let it pause.
- Even the fastest time warp does not jump over an alarm.
- "Warp to" next to an alarm warps to it.

Alarms are saved with your game. An alarm for an apoapsis or a burn keeps the time it was set for, so set it again if you change your orbit.

## Warp to morning

No more launching in the dark: click "Warp to morning" on the same page. Click it again to stop.

- If your vehicle is on the ground, you get the morning where it stands, also on other planets and moons.
- If it is in orbit, you get the morning at the launch site.
- It stops when the sun is 5 degrees above the horizon, or earlier if an alarm rings first.
- In the air, or on an orbit that dips into the air or the ground, it does nothing, because the warp would destroy your ship.
- If the morning is more than 2 days away, as on the Moon, it asks first, so your crew does not run out of air on the way.

Near the poles the sun can stay away for months. The mod then finds the first morning after that.

## The QoLity menu

This is one of the seven QoLity mods (QoL is for quality of life). They share one menu, **Mods > QoLity**, with a page for each one you have. Every mod works on its own too: the menu then shows only that one.

## Install

1. You need the StarMap mod loader.
2. Put the `Alarms` folder in `Documents\My Games\Kitten Space Agency\mods`.
3. Start the game through StarMap. When it says it found a new mod called Alarms, click Enable.

Made for KSA 2026.12.16.6121 and StarMap 0.5.4.

## Building

Set `KSA_DIR` to your Kitten Space Agency folder (the one with KSA.dll), then in `Code`:

```
dotnet build -c Release
```
