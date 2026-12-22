namespace Rubber.Gameplay.Ducks.Traits
{
    public readonly struct RubberDuckTraitExecution
    {
        public bool UsesInteraction { get; }
        /// <summary>Negative disables ticks, zero runs every physics step, positive sets the interval in seconds.</summary>
        public float Interval { get; }

        public RubberDuckTraitExecution(bool usesInteraction, float interval)
        {
            UsesInteraction = usesInteraction;
            Interval = interval;
        }
    }
}
