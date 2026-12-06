namespace Simulation
{
    /// <summary>
    /// Tunable probabilities for one simulation step. All values are per-cell, per-step, in [0, 1].
    /// These are placeholder defaults; tune them to taste.
    /// </summary>
    public sealed class GrowthSettings
    {
        /// <summary>Chance an empty cell becomes immature, per mature neighbor (capped at 1 total).</summary>
        public float SpreadChancePerMatureNeighbor { get; set; } = 0.05f;

        /// <summary>Chance an immature cell becomes mature.</summary>
        public float MatureChance { get; set; } = 0.1f;

        /// <summary>Chance a mature cell dies back to empty. 0 means grass never dies.</summary>
        public float DieChance { get; set; } = 0f;
    }
}
