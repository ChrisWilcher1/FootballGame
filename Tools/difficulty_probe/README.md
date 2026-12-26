# Difficulty probe

Plays whole games against the CPU opponent at Rookie, Pro and All-Pro with the same scripted person, to show that the levels differ. No Unity needed (.NET 8).

    cd Tools/difficulty_probe
    dotnet build -c Release -o /tmp/dprobe --property:BaseIntermediateOutputPath=/tmp/dprobe_obj/
    dotnet /tmp/dprobe/probe.dll auto 600                    # all three levels, about 70 s on 4 cores
    dotnet /tmp/dprobe/probe.dll good 400 AllPro             # one level
    dotnet /tmp/dprobe/probe.dll auto 200 Pro React=1.6      # one number of DifficultyTuning (or of Match) changed
    dotnet /tmp/dprobe/probe.dll auto-Deep 150 Pro Adapt=1   # a person who calls nothing but one kind of play
    dotnet /tmp/dprobe/probe.dll auto 600 from=1000          # other games than the ones the levels were tuned on

- `auto`: the CPU moves the person's players too. `good`: throws to the open man, uses JUKE, times his tackles.
  `poor`: throws to anybody after a random wait, runs straight ahead, never presses TACKLE.
- `BRIEF=1` in the environment leaves out the box score lines.
- The levels are in `Sim/Players/AttributeConfig.cs`. Pro must stay `DifficultyTuning.Even`: it is the game as it was balanced.
