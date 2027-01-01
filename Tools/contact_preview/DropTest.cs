using System;
using FootballGame.Presentation.Players;
using UnityEngine;

/// <summary>One body on its own, thrown at the turf every which way: it must come to rest, lying down, and stay there.</summary>
public static class DropTest
{
    public static void Run(int count) { foreach (int man in new[] { 0, 3, 5 }) Run(count, man); }   // lineman, middle, lean

    static void Run(int count, int man)
    {
        var rng = new System.Random(5); int bad = 0; float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var rig = new Stage(3).Views[man].Rig; var rot = rig.Pelvis.rotation; var pos = rig.Pelvis.position;
        for (int n = 0; n < count; n++)
        {
            rig.Pelvis.rotation = Quaternion.Euler(R(-160, 160), R(0, 360), R(-60, 60)); rig.Pelvis.position = pos + Vector3.up * 0.4f;
            var b = new FallingBody(); var w = new BodyWorld(); w.Falling.Add(b);
            var v = new Vector3(R(-6, 6), R(-1, 1), R(-6, 6)); b.Begin(rig, v, R(0, 1), n % 3 == 0); b.Home = rig.Pelvis.position; b.Leash = 9f;
            string line = $"{n}: "; bool up = false; Vector3 was = b.Pelvis;
            for (int f = 1; f <= 120; f++)
            {
                was = b.Pelvis; w.Step(1f / 60f);
                if (f % 15 == 0) { float hi = 0; for (int i = 0; i < FallingBody.N; i++) hi = Math.Max(hi, b.P[i].y); line += $" {hi:0.00}/{(b.Pelvis - was).magnitude * 60:0.0}"; if (f == 75 && hi > 0.55f) up = true; }
            }
            if (up) bad++;
            if (up || n < 4) Console.WriteLine(line + (up ? "  <- still up at 1.25 s" : ""));
        }
        rig.Pelvis.rotation = rot; rig.Pelvis.position = pos;
        Console.WriteLine($"{(PlayerBuild)(man / 2)}: {bad} of {count} still up at 1.25 s (highest joint, m / speed, m/s, every quarter second)");
    }
}
