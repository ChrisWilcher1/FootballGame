# Tackle timing probe

Bots play every defensive snap of whole games and differ only in how they use the TACKLE button. No Unity needed (.NET 8).

    cd Tools/tackle_timing_probe
    dotnet build -c Release -o /tmp/probe
    dotnet /tmp/probe/probe.dll 2000 none,timed,mash5
    dotnet /tmp/probe/probe.dll 2000 human level=Rookie
    dotnet /tmp/probe/probe.dll 2000 human delay=100 jitter=50

To measure another version of the simulation with the same bots, add `-p:Sim=/path/to/its/Assets/_Project/Scripts/Sim` to the build.

- Buttons: `none`, `timed` (one press about 0.22 s before contact), `human` (the same with a 0.10 s standard deviation of error),
  `early`, `late`, `mash5` and `mash8` (5 and about 8.5 presses a second), `hold` (pressed every tick), `dive`.
  `hit-` in front makes them hit sticks, `strip-` makes them STRIP. `flickstrip-` and `flickdive-` press TACKLE
  and turn it into a STRIP or a dive 5 ticks later, as a thumb flicking off the button does.
- `level`: the assist setting's numbers (Rookie, Pro, AllPro), copied from `ControlSettings.ApplyTo`.
- `delay`, `jitter`: milliseconds between the bot deciding and the simulation getting the input; jitter is plus or minus, redrawn at each press.
- `details`: for each kind of tackle and timing, how often the odds were over the cap, decided by it (within a
  twentieth of a point) or at the 97% maximum, the mean odds before and after the cap, and fumbles caused against turnovers. Works on older versions
  with whatever they report.
- Game i uses seed 1000 + 37i in every scenario, so scenarios start from the same games.
