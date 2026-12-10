using FootballGame.Sim.Net;

namespace FootballGame.Game
{
    /// <summary>The head-to-head connection, carried across the scene reload that starts the online game.</summary>
    public static class OnlineSession
    {
        public static LanMatch Lan;
        public static LockstepPeer Peer => Lan != null && Lan.Now == LanMatch.State.Ready ? Lan.Peer : null;

        public static void End()
        {
            Lan?.Dispose();
            Lan = null;
            GameSetup.Online = false;
        }
    }
}
