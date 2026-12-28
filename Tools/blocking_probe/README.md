# Blocking probe

What each play does with the computer on both sides, whether its blockers get where the play needs them, and pictures of a
snap from above. Needs .NET 8; the pictures need Python with Pillow.

```
dotnet build Tools/blocking_probe/probe.csproj -c Release -o /tmp/blocking_probe
dotnet /tmp/blocking_probe/probe.dll plays 1500                 # every play, 1,500 snaps each against the whole call sheet
dotnet /tmp/blocking_probe/probe.dll calls 1500 screen,counter  # the same, split by defensive call
dotnet /tmp/blocking_probe/probe.dll games 300                  # whole games: score, sacks, share of runs, yards per play
dotnet /tmp/blocking_probe/probe.dll film dblreverse cover2 12 > snap.json
python3 Tools/blocking_probe/draw.py snap.json snap.png 0 3.6
```

In a picture white is the offense, red the defense, a yellow ring is a block, and a white line shows whom a blocker is after.
