namespace lumen_sante.Gameplay
{
    // Custom hospital maps can report zero/different native interior IDs.
    // Physical population follows local streaming readiness, not interior identity.
    internal sealed class HospitalSceneReadiness
    {
        internal const float Radius = 80f;
        private const long StableMilliseconds = 1000;
        private long readySince = -1;
        private int readyPlayer;

        internal bool Observe(bool playerAvailable, int player, float distanceSquared, bool collisionLoaded, long now)
        {
            if (!playerAvailable || player == 0 || !collisionLoaded ||
                float.IsNaN(distanceSquared) || distanceSquared < 0 || distanceSquared > Radius * Radius)
            {
                readySince = -1;
                return false;
            }
            if (readySince < 0 || player != readyPlayer || now < readySince)
            {
                readySince = now;
                readyPlayer = player;
            }
            return now - readySince >= StableMilliseconds;
        }
    }
}
