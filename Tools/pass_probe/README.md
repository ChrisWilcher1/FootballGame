# Pass probe

Measures a person's throws: the same snap, receiver and moment, thrown in different ways (tapped, held, slid up, down or
away from the defender), with the left thumb at rest or still pushing. No Unity needed (.NET 8).

    cd Tools/pass_probe
    dotnet build -c Release -o /tmp/pass --property:BaseIntermediateOutputPath=/tmp/pass_obj/
    dotnet /tmp/pass/probe.dll 2000              # every way to throw, one row each
    dotnet /tmp/pass/probe.dll 2000 lay far tap  # one way, split by where the defender is, how far the throw is, and the lane
    dotnet /tmp/pass/probe.dll 300 games         # whole games against the CPU, by how the person throws (about a minute)

Add `Name=value` for any public number of `Match`, such as `LeadTraffic=0.1`. To measure another version of the
simulation, add `-p:Sim=/path/to/its/Assets/_Project/Scripts/Sim` to the build.

- Add `near` to split a way by how far the nearest defender was from the receiver at the throw.
- Add `room` to split a way by how open the spot was at the throw (`Match.SpotRoom`, which colors the aiming ring).
- "reach": the ball comes down within the receiver's 1.75 yards. "long by": how far past him downfield (minus: short).
- "sep" / "spot": yards from the receiver / from the ball to the nearest defender as it comes down.
- "speed": how fast he is going when he catches it. "after": yards after the catch.
- `pt` is the length of the thumb's slide on the screen: 60 points ask for the full 5 yards.
- In `games` the person's team is otherwise played by the CPU, so the rows compare throws, not whole players. "right way"
  slides away from the nearest defender, "always up" slides up whatever the defense does.
