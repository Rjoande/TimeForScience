namespace TimeForScience
{
    // API proposed by celino (Evandro Celino da Silva) for [x] Science! integration.

    /// <summary>Public, reflection-friendly entry point for other mods to show
    /// TimeForScience run durations without copying its formula.</summary>
    public static class TimeForScienceAPI
    {
        /// <summary>Bumped only on breaking changes to the members below.</summary>
        public const int ApiVersion = 1;

        /// <summary>Seconds a stock-module run of this subject would take right
        /// now under its experiment rule; 0 when instantaneous (mod inactive,
        /// instant rule, or no science left unless the rule runs anyway).</summary>
        public static double EstimateSeconds(ScienceExperiment experiment, ScienceSubject subject, ExperimentSituations situation)
        {
            if (experiment == null || subject == null || !TimeForScienceSettings.ModActive)
            {
                return 0;
            }

            if (ExperimentRules.GetRule(experiment.id).IsInstant)
            {
                return 0;
            }

            float dataAmount = experiment.baseValue * experiment.dataScale;
            float scienceValue = ResearchAndDevelopment.GetScienceValue(dataAmount, 1f, subject, 1f);
            return ScienceTiming.ComputeRunSeconds(experiment.id, subject.id, scienceValue, situation);
        }

        /// <summary>Formats seconds with the game's time formatter (e.g.
        /// "1h, 12m, 54s"), the same format TimeForScience uses in the PAW.</summary>
        public static string FormatDuration(double seconds)
        {
            return ScienceTiming.FormatRemaining(seconds);
        }
    }
}
