using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Regex = System.Text.RegularExpressions.Regex;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// The same game on every device, to the last bit: the simulation never asks the system for a sine or an exponential
    /// (each system rounds them its own way), its own versions give the numbers written down here, and so do whole games.
    /// Run on Linux, on the Mac and in Unity: a machine that disagrees with these would fall out of step online.
    /// </summary>
    public class DeterminismTests
    {
        static ulong Mix(ulong h, ulong v) { unchecked { return (h ^ v) * 1099511628211UL; } }
        const ulong H0 = 14695981039346656037UL;

        static string SimFolder([CallerFilePath] string here = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Scripts", "Sim"));

        [Test]
        public void TheSimulationUsesOnlyItsOwnMath()
        {
            var banned = new Regex(@"\bMath\s*\.\s*(Sin|Cos|Tan|SinCos|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh|Exp|Pow|Log|Log2|Log10|Cbrt|FusedMultiplyAdd|ScaleB)\b|\bMathF\b|\bMathf\b|\bnew (System\.)?Random\b|using static System\.Math");
            string dir = SimFolder(); Assert.IsTrue(Directory.Exists(dir), dir);
            var bad = new List<string>(); int files = 0;
            foreach (var f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                files++; int n = 0;
                foreach (var line in File.ReadAllLines(f)) { n++; if (banned.IsMatch(Regex.Replace(line, "//.*", ""))) bad.Add($"{Path.GetFileName(f)}:{n} {line.Trim()}"); }
            }
            Assert.Greater(files, 40);
            Assert.IsEmpty(bad, "use DetMath (and SimRandom) instead:\n" + string.Join("\n", bad));
        }

        // worked out on Linux x64; the same on every machine
        static readonly (string name, Func<double, double> own, Func<double, double> system, double lo, double hi, string bits)[] Functions =
        {
            ("sin", DetMath.Sin, Math.Sin, -7, 7, "27e6192f74bc15ec"), ("cos", DetMath.Cos, Math.Cos, -7, 7, "5d5bd19d2d5a78ee"), ("tan", DetMath.Tan, Math.Tan, -1.5, 1.5, "6d93c6c23313854c"),
            ("atan", DetMath.Atan, Math.Atan, -30, 30, "252d8ef495b4fdd2"), ("exp", DetMath.Exp, Math.Exp, -20, 5, "e7c081852bc1fdd1"),
            ("2^x", DetMath.Exp2, x => Math.Pow(2, x), -5, 5, "1a00e36213d43f64"), ("log2", DetMath.Log2, x => Math.Log(x, 2), 0.3, 3, "3c26bfff82aa9ce8"),
        };

        [Test]
        public void ItsMathGivesTheSameBitsEverywhere()
        {
            var wrong = new List<string>();
            void Check(string name, ulong h, string bits) { TestContext.WriteLine($"{name}: {h:x16}"); if (h.ToString("x16") != bits) wrong.Add(name + " " + h.ToString("x16")); }
            foreach (var f in Functions)
            {
                var r = new SimRandom(77); ulong h = H0;
                for (int i = 0; i < 20000; i++)
                {
                    double x = r.Range(f.lo, f.hi), y = f.own(x);
                    h = Mix(h, (ulong)BitConverter.DoubleToInt64Bits(y));
                    Assert.AreEqual(f.system(x), y, 1e-15 * Math.Max(1, Math.Abs(y)) * (f.name == "tan" ? 4 : 1), $"{f.name}({x:R})");
                }
                Check(f.name, h, f.bits);
            }
            var q = new SimRandom(77); ulong g = H0;
            for (int i = 0; i < 20000; i++)
            {
                double y = q.Range(-40, 40), x = q.Range(-40, 40), a = DetMath.Atan2(y, x);
                g = Mix(g, (ulong)BitConverter.DoubleToInt64Bits(a)); Assert.AreEqual(Math.Atan2(y, x), a, 2e-15);
            }
            Check("atan2", g, "8f5f8f353599552c");
            Assert.IsEmpty(wrong, "this machine works these out differently: " + string.Join(", ", wrong));
        }

        [Test]
        public void ItsMathHandlesTheEdges()
        {
            Assert.AreEqual(0, DetMath.Sin(0)); Assert.AreEqual(1, DetMath.Cos(0)); Assert.AreEqual(0, DetMath.Tan(0)); Assert.AreEqual(1, DetMath.Exp(0));
            for (int k = -10; k <= 10; k++) Assert.AreEqual(Math.Pow(2, k), DetMath.Exp2(k), "whole powers of two are exact");
            foreach (double y in new[] { 0.0, -0.0, 1, -1, 3 }) foreach (double x in new[] { 0.0, -0.0, 1, -1, 2 })
                Assert.AreEqual(Math.Atan2(y, x), DetMath.Atan2(y, x), 1e-15, $"atan2({y}, {x})");
            Assert.AreEqual(0, DetMath.Exp(-800)); Assert.IsTrue(double.IsPositiveInfinity(DetMath.Exp(800))); Assert.AreEqual(Math.Exp(-740), DetMath.Exp(-740), 1e-321);
            Assert.IsTrue(double.IsNegativeInfinity(DetMath.Log(0))); Assert.IsTrue(double.IsNaN(DetMath.Log(-1))); Assert.IsTrue(double.IsNaN(DetMath.Atan2(double.NaN, 1)));
            foreach (double x in new[] { Math.PI, Math.PI / 2, -3 * Math.PI, 1000 * Math.PI, 12345.678 }) { Assert.AreEqual(Math.Sin(x), DetMath.Sin(x), 1e-15); Assert.AreEqual(Math.Cos(x), DetMath.Cos(x), 1e-15); }
        }

        /// <summary>
        /// The device check's games (half CPU against CPU, half two scripted players who press everything). A change to
        /// what the simulation does shows up here too: it needs a new rules version, or two builds would take each other
        /// for the same. Then copy what this test prints into DeviceCheck.
        /// </summary>
        [Test]
        public void WholeGamesPlayTheSameEverywhere()
        {
            var c = new DeviceCheck(); c.Run();
            Assert.IsNull(c.Error);
            var sb = new StringBuilder($"public const int Rules = {Match.RulesVersion};\n");
            for (int i = 0; i < c.Games.Length; i++) sb.Append($"0x{c.Games[i]:x16},").Append(i % 4 == 3 ? "\n" : " ");
            sb.Append($"ExpectedMath = 0x{c.MathBits:x16};");
            TestContext.WriteLine(sb.ToString());
            Assert.AreEqual(Match.RulesVersion, DeviceCheck.Rules, "the rules changed: put these in DeviceCheck\n" + sb);
            Assert.IsTrue(c.MathSame, "the math differs");
            Assert.AreEqual(DeviceCheck.Count, c.Same, "this machine plays the same games differently, or the simulation changed without a new rules version\n" + sb);
            Assert.IsTrue(c.Matches);
            StringAssert.IsMatch("^[0-9A-F]{4}-[0-9A-F]{4}$", c.Code);
        }

        [Test]
        public void TheDeviceCheckNoticesAWrongGameAndStopsWhenAsked()
        {
            var c = new DeviceCheck(); c.Run(2);
            Assert.AreEqual(2, c.Done); Assert.IsFalse(c.Matches, "not finished, so no verdict");
            Assert.AreEqual(2, c.Same);
            c.Games[1] ^= 1; Assert.AreEqual(1, c.Same);
            var stopped = new DeviceCheck(); stopped.Stop(); stopped.Run();
            Assert.AreEqual(0, stopped.Done); Assert.IsFalse(stopped.Matches);
        }

        [Test]
        public void TheFingerprintNoticesBlocksAndTurbo()
        {
            var m = new Match(League.Build(1, 5), League.Build(4, 6), 99, human: -1);
            for (int i = 0; i < 60 * 60 && !(m.Phase == Phase.Live && m.PlayT > 1); i++) m.Tick(default, 1.0 / 60);
            Assert.AreEqual(Phase.Live, m.Phase);
            void Sees(string what, Action change) { ulong was = m.StateHash(); change(); Assert.AreNotEqual(was, m.StateHash(), what); }
            var p = m.All[3];
            Sees("turbo", () => p.B.TurboEnergy -= 1e-12); Sees("a block", () => p.BlkWin += 1e-12); Sees("who he blocks", () => p.Eng = p.Eng == null ? m.All[9] : null);
            Sees("a timer", () => p.TackleCd += 1e-12); Sees("what he does", () => p.SetAct(Act.Stumble, 0.5)); Sees("on the ground", () => p.B.Down = !p.B.Down);
        }
    }
}
