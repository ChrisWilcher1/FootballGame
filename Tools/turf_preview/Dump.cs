using System;
using System.IO;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;

/// <summary>Writes the turf shader's textures as raw RGBA, painted by the game's own code.</summary>
public static class Dump
{
    static void Save(string path, Color32[] px)
    {
        var b = new byte[px.Length * 4];
        for (int i = 0; i < px.Length; i++) { b[i * 4] = px[i].r; b[i * 4 + 1] = px[i].g; b[i * 4 + 2] = px[i].b; b[i * 4 + 3] = px[i].a; }
        File.WriteAllBytes(path, b);
    }

    public static void Main(string[] a)
    {
        string dir = a[0];
        Save(Path.Combine(dir, "blades.raw"), TurfMaps.BladePixels(512));
        Save(Path.Combine(dir, "noise.raw"), TurfMaps.NoisePixels(256));
        foreach (int home in new[] { 2, 4 })
            Save(Path.Combine(dir, "field_" + (home == 4 ? "turf" : "grass") + ".raw"),
                 FieldPainter.Pixels(1024, 2048, League.Teams[home], League.Teams[(home + 3) % 8], home == 4, null, true));
    }
}
