# Cross-device check

Does the same game come out bit for bit the same on another machine? The simulation has its own sine, exponential and the
like for this (`Sim/Core/DetMath.cs`), and `DeterminismTests` guards six games. This tool plays as many as you like.

    cd Tools/cross_device
    dotnet build -c Release -o /tmp/x -p:BaseIntermediateOutputPath=/tmp/x_obj/
    dotnet /tmp/x/cross_device.dll play /tmp/games 0 100     # 50 CPU games and 50 scripted two-player games
    dotnet /tmp/x/cross_device.dll check /tmp/games 0 100    # on the other machine: replays those logs, says where they fall apart
    dotnet /tmp/x/cross_device.dll funcs /tmp/f 100000       # fingerprints of each math function, the system's and ours
    dotnet /tmp/x/cross_device.dll speed /tmp/f

- `play` prints a fingerprint per game and one for all of them (`ALL`). Two machines agree when `ALL` is the same.
- `-p:Sim=/path/to/Scripts/Sim` measures another version.
- For Mono, the engine inside the Unity editor: `copy_for_mono.sh <Sim folder> /tmp/sim`, then build with `-p:TF=net472 -p:Sim=/tmp/sim`.
- `GLIBC_TUNABLES=glibc.cpu.hwcaps=-FMA,-FMA4,-AVX2` makes one Linux PC act like an older one.
