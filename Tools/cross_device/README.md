# Cross-device check

Does the same game come out bit for bit the same on another machine? Tool only: no game code is changed.

    cd Tools/cross_device
    ./make_trial.sh /tmp/trial        # sys = the simulation as it is, det = with its own math functions (DetMath.cs)
    dotnet build -c Release -o /tmp/x_det -p:Sim=/tmp/trial/det -p:BaseIntermediateOutputPath=/tmp/x_det_obj/
    dotnet /tmp/x_det/cross_device.dll play /tmp/games 0 100     # 50 CPU games and 50 scripted two-player games
    dotnet /tmp/x_det/cross_device.dll check /tmp/games 0 100    # on the other machine: replays those logs, says where they fall apart
    dotnet /tmp/x_det/cross_device.dll funcs /tmp/f 100000       # fingerprints of each math function, system and own
    dotnet /tmp/x_det/cross_device.dll speed /tmp/f

- `play` prints a fingerprint per game and one for all of them (`ALL`). Two machines agree when `ALL` is the same.
- `-p:TF=net472` builds for Mono, the engine inside the Unity editor.
- `GLIBC_TUNABLES=glibc.cpu.hwcaps=-FMA,-FMA4,-AVX2` makes one Linux PC act like an older one.
- Rules 23 at ef243ed: `ALL cd6f11d3e75ccb7f` (sys, Linux with FMA), `ALL dffacc645549c6ae` (det, everywhere).
