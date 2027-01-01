# Phase 2 probe

Measures what blocking, the pass rush, coverage and contact do over many staged snaps, with the simulation playing both sides. No Unity needed (.NET 8).

    cd Tools/phase2_probe
    dotnet build -c Release -o /tmp/probe --property:BaseIntermediateOutputPath=/tmp/probe_obj/
    dotnet /tmp/probe/probe.dll run 8000        # runs: yards, who makes the first try at a tackle, what the blocks did
    dotnet /tmp/probe/probe.dll pass 8000       # passes: pressure and who it came from, separation, results, by call
    dotnet /tmp/probe/probe.dll play 8000 teoff,power   # single plays, against every defensive call
    dotnet /tmp/probe/probe.dll ratings 8000    # the same with one group's ratings pushed low, even and high
    dotnet /tmp/probe/probe.dll pocket 8000     # a passer who never throws: how long he stays clean, by line ratings and rush
    dotnet /tmp/probe/probe.dll why 8000        # why linemen block nobody on runs, and why never-blocked rushers got through
    dotnet /tmp/probe/probe.dll games 8000      # whole CPU games (n / 20 of them) and their hash
    dotnet /tmp/probe/probe.dll all 8000        # everything, about a minute on 4 cores

To try other tuning values, add `Name=value` for any public number of `Match`, `BlockMath` or `ContactMath`, such as
`run 3000 RunHold=2.2 HolePull=0.5`.

To measure another version of the simulation, add `-p:Sim=/path/to/its/Assets/_Project/Scripts/Sim` to the build.

- Snaps start at the offense's own 35 in the practice drill, with random plays and an even mix of 11 defensive calls (all but
  GOAL LINE and PREVENT). That is not how often the CPU calls them in a game; `games` is.
- Seeds are fixed, so the same version prints the same numbers.
- "Never blocked": no blocker had engaged him at any point in the snap before he got there.
- "Between": share of block time with the blocker on the ball's side of his man (within about 45 degrees).
- "Runner past a blocked man untouched": the back came within a yard of a man on a block at least once, and that man, by the rules, can't try a tackle.
- "Ball through a defender": a pass on its way crossed within 0.6 yards of a defender on his feet, at reachable height, before the catch point.
- "Lineman blocking nobody": after the handoff, until the runner is more than a yard past him (Chris, Dec 24; target under 15% of runs). `why` still shows the time after that too.
