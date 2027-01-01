# Shed probe

A bot plays one lineman on every defensive snap and differs only in how he gets off blocks. No Unity needed (.NET 8).

    cd Tools/shed_probe
    dotnet build -c Release -o /tmp/shed
    dotnet /tmp/shed/probe.dll 300 push,flick,late,wrong,spam

`push` leans on the stick toward the ball, as before Dec 28. `flick` also flicks toward the ball about 0.3 s into a block (0.1 s standard
deviation), `late` at 1 s, `wrong` at 0.3 s away from the ball, `spam` five times a second. Game i uses the same seed in every scenario.

A third argument gives him that Block Shedding rating: `300 flick 60,72,82,95`.
