using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 26 (Chris): the other team scored on a fumble return, his team gathered round and cheered, and the man who scored
    /// just stood there. In a real game a defender gets the ball three yards from the goal line and runs it in; the test
    /// checks who celebrates and that the scorer really dances, once for each celebration. Silent.
    /// Writes Logs/run_back/*.png (eight stills from the game's own camera) and Logs/run_back/report.txt.
    /// </summary>
    public class RunBackCelebrationCaptureTests
    {
        const int W = 480, H = 270, Stills = 8;
        const string Dir = "Logs/run_back";
        const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, NP).GetValue(o);

        [UnityTest, Timeout(900000)]
        public IEnumerator TheTeamThatRanItBackCelebrates()
        {
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume; int capture = Time.captureFramerate;
            AudioListener.volume = 0f; Time.captureFramerate = 60; MatchRunner.Autoplay = true;
            var log = new StringBuilder(); var wrong = new StringBuilder();
            try
            {
                for (int kind = 0; kind < 3; kind++)
                {
                    MatchRunner.SeedOverride = (uint)(2612 + kind * 7919);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    var td = Get<TouchdownDirector>(runner, "_td");
                    string name = ((TouchdownDirector.Kind)kind).ToString().ToLowerInvariant();

                    // an ordinary play, then the ball is the defender's
                    float t0 = Time.realtimeSinceStartup;
                    Match m = null;
                    while (Time.realtimeSinceStartup - t0 < 120f)
                    {
                        yield return null;
                        m = Get<Match>(runner, "_m");
                        if (m.Phase == Phase.Live && m.Kick == KickKind.None && m.Conv == ConvType.None && m.PlayT > 0.5 && m.Ball.Holder != null && m.Ball.Holder.Offense) break;
                    }
                    Assert.AreEqual(Phase.Live, m.Phase, "no play started");
                    var man = m.Def[5];
                    m.Ball.Holder.B.Carrying = false;
                    man.B.X = 4; man.B.Z = 3; man.B.Vx = 0; man.B.Vz = -6; man.B.Carrying = true; man.Eng = null;
                    m.Ball.Holder = man;
                    // whose turn it is, set only now: an earlier touchdown in this game takes a turn too
                    typeof(TouchdownDirector).GetField("_count", NP).SetValue(td, kind);   // the floss, the C-walk, the rally
                    while (m.Phase == Phase.Live) yield return null;
                    Assert.AreEqual(End.DefTouchdown, m.LastEnd, "he didn't get in");
                    int me = m.All.IndexOf(man), team = man.TeamIdx;
                    Assert.IsTrue(td.Active, "nobody celebrates");
                    Assert.AreEqual((TouchdownDirector.Kind)kind, Get<TouchdownDirector.Kind>(td, "_kind"));
                    int who = Get<int>(td, "_scorer");
                    if (who != me) wrong.AppendLine($"{name}: {m.All[who].Label} of team {m.All[who].TeamIdx} dances, not the scorer {man.Label} of team {team}");

                    var views = Get<MatchPlayerView[]>(runner, "_views");
                    var strip = new Texture2D(W * Stills, H, TextureFormat.RGB24, false);
                    float t = 0f, moved = 0f; int shot = 0;
                    Quaternion last = views[me].Rig.ThighL.localRotation;
                    while (td.Active && t < 9f)
                    {
                        yield return null;   // (WaitForEndOfFrame never fires in batchmode)
                        t += Time.deltaTime;
                        if (t > 2.5f) moved += Quaternion.Angle(last, views[me].Rig.ThighL.localRotation);
                        last = views[me].Rig.ThighL.localRotation;
                        if (shot < Stills && t >= 0.4f + shot * 0.75f)
                        {
                            Still(Camera.main, strip, shot++);
                            for (int i = 0; i < views.Length && m.Phase == Phase.Dead; i++)
                                if (m.All[i].TeamIdx != team && (views[i].Puppet || views[i].CurrentPose == Pose.Celebrate)) wrong.AppendLine($"{name} at {t:0.0} s: {m.All[i].Label} of the team that gave it up celebrates");
                                else if (i == me && views[i].CurrentPose != Pose.Celebrate) wrong.AppendLine($"{name} at {t:0.0} s: the scorer's pose is {views[i].CurrentPose}");
                        }
                    }
                    strip.Apply(); File.WriteAllBytes($"{Dir}/{name}.png", strip.EncodeToPNG()); Object.Destroy(strip);
                    log.AppendLine($"{name}: scorer {man.Label} team {team}, celebration {t:0.0} s, his left thigh turned {moved:0} degrees");
                    if (moved < 60f) wrong.AppendLine($"{name}: the scorer just stood there ({moved:0} degrees of leg movement)");
                }
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                AudioListener.volume = volume; Time.captureFramerate = capture;
                File.WriteAllText($"{Dir}/report.txt", log.ToString() + wrong);
            }
            Assert.AreEqual("", wrong.ToString());
        }

        static void Still(Camera cam, Texture2D strip, int k)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24); var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt; strip.ReadPixels(new Rect(0, 0, W, H), k * W, 0); RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
