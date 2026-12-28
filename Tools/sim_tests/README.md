# Football engine tests without Unity

Runs the NUnit tests in `Assets/_Project/Tests/EditMode` against `Scripts/Sim` on plain .NET 8, on Linux or a Mac.
GitHub runs them on every push (`.github/workflows/checks.yml`).

```
Tools/sim_tests/run.sh            # every part, side by side
Tools/sim_tests/run.sh tackling   # one part: league, balance, tackling or rest
```

- Build output and results go to `$SIM_TESTS_OUT`, or `/tmp/fg_sim_tests`.
- `rest` is every test the other parts don't name, so a new test runs without any setup.
- `league` plays the whole round robin and takes the longest.
- `UnityShim.cs` stands in for the few Unity calls the tests make.

**Unity only:** BodyPhysics, CareerSave, Controls, League, Rivals and SaveVersion tests, and the two invite-code tests in
the online tests. They use Unity-side code, so run EditMode in Unity as well before a merge.
