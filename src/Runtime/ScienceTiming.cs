using System;

namespace TimeForScience
{
    /// <summary>Shared math for freezing a science subject at deploy time and
    /// turning its value into a run duration, used identically by the stock,
    /// DMagic and US2 deploy paths.</summary>
    internal static class ScienceTiming
    {
        // Below this a run yields no science: instantaneous unless its rule
        // says to run anyway (fixed time, "always").
        internal const float ScienceEpsilon = 0.01f;

        internal static ExperimentSituations ComputeCurrentSituation(Vessel vessel)
        {
            return ScienceUtil.GetExperimentSituation(vessel);
        }

        internal static string ComputeBiome(Vessel vessel, ScienceExperiment experiment, ExperimentSituations situation)
        {
            if (!experiment.BiomeIsRelevantWhile(situation))
            {
                return "";
            }

            // Mirrors stock OnScienceCompleteDelay, which reads biome from the EVA
            // ladder's host vessel when relevant; a no-op for a normal craft.
            Vessel biomeVessel = vessel.EVALadderVessel;

            if (!string.IsNullOrEmpty(biomeVessel.landedAt))
            {
                return Vessel.GetLandedAtString(biomeVessel.landedAt);
            }

            return ScienceUtil.GetExperimentBiome(biomeVessel.mainBody, biomeVessel.latitude, biomeVessel.longitude);
        }

        internal static string ComputeSubjectId(ScienceExperiment experiment, CelestialBody body, ExperimentSituations situation, string biome)
        {
            return experiment.id + "@" + body.name + situation.ToString() + biome.Replace(" ", "");
        }

        internal static float ComputeScienceValue(ScienceExperiment experiment, CelestialBody body, ExperimentSituations situation, string biome, string subjectId, float scienceValueRatio)
        {
            float dataAmount = experiment.baseValue * experiment.dataScale;
            return ComputeScienceValueForData(dataAmount, experiment, body, situation, biome, subjectId, scienceValueRatio);
        }

        /// <summary>Variant with an explicit data amount, for modules that
        /// scale it themselves (DMagic multiplies by totalScienceLevel).</summary>
        internal static float ComputeScienceValueForData(float dataAmount, ScienceExperiment experiment, CelestialBody body, ExperimentSituations situation, string biome, string subjectId, float scienceValueRatio)
        {
            ScienceSubject subject = ResearchAndDevelopment.GetSubjectByID(subjectId)
                ?? new ScienceSubject(experiment, situation, body, biome, "");

            return ResearchAndDevelopment.GetScienceValue(dataAmount, scienceValueRatio, subject, 1f);
        }

        /// <summary>Science of a run on a subject nobody has recorded yet. Builds a
        /// detached ScienceSubject: nothing is registered in R&amp;D.</summary>
        internal static float ComputeFirstRunScienceValue(ScienceExperiment experiment, CelestialBody body, ExperimentSituations situation, string biome, string displayBiome)
        {
            var subject = new ScienceSubject(experiment, situation, body, biome, displayBiome);
            return ResearchAndDevelopment.GetScienceValue(experiment.baseValue * experiment.dataScale, 1f, subject, 1f);
        }

        /// <summary>Run duration for this experiment and subject under its
        /// rule, given the science the run would yield now. 0 = instantaneous.
        /// firstRun ignores what R&amp;D already holds for the subject.</summary>
        internal static double ComputeRunSeconds(string experimentId, string subjectId, float scienceValue, ExperimentSituations situation, bool firstRun = false)
        {
            ExperimentRule rule = ExperimentRules.GetRule(experimentId);
            bool hasScience = scienceValue >= ScienceEpsilon;

            switch (rule.Time)
            {
                case TimeMode.Instant:
                    return 0;
                case TimeMode.Multiplier:
                    return hasScience ? NormalSeconds(scienceValue, situation) * rule.Multiplier : 0;
                case TimeMode.Fixed:
                    switch (rule.FixedMode)
                    {
                        case FixedTimeMode.Always:
                            return rule.FixedTime;
                        case FixedTimeMode.Constant:
                            return hasScience ? rule.FixedTime : 0;
                        default:
                            return hasScience ? rule.FixedTime * (firstRun ? 1.0 : RemainingFraction(subjectId)) : 0;
                    }
                default:
                    return hasScience ? NormalSeconds(scienceValue, situation) : 0;
            }
        }

        /// <summary>Placeholder balancing: one second of run time per point of
        /// science value, scaled by the experiment situation's category.</summary>
        private static double NormalSeconds(float scienceValue, ExperimentSituations situation)
        {
            return Math.Max(scienceValue, 0f) * SecondsPerScience(Category(situation));
        }

        /// <summary>Share of the subject's science still unclaimed: 1 for a
        /// subject never recorded (or with no R&amp;D, as in Sandbox).</summary>
        private static double RemainingFraction(string subjectId)
        {
            ScienceSubject subject = ResearchAndDevelopment.GetSubjectByID(subjectId);
            if (subject == null || subject.scienceCap <= 0f)
            {
                return 1.0;
            }

            return Math.Min(Math.Max(1.0 - subject.science / subject.scienceCap, 0.0), 1.0);
        }

        private enum TimeCategory { Space, Atmosphere, Surface }

        private static TimeCategory Category(ExperimentSituations situation)
        {
            switch (situation)
            {
                case ExperimentSituations.InSpaceLow:
                case ExperimentSituations.InSpaceHigh:
                    return TimeCategory.Space;
                case ExperimentSituations.FlyingLow:
                case ExperimentSituations.FlyingHigh:
                    return TimeCategory.Atmosphere;
                default:
                    return TimeCategory.Surface;
            }
        }

        private static double SecondsPerScience(TimeCategory category)
        {
            // All three equal for now.
            switch (category)
            {
                case TimeCategory.Space:
                    return 1.0;
                case TimeCategory.Atmosphere:
                    return 1.0;
                default:
                    return 1.0;
            }
        }

        /// <summary>Formats with the game's own time formatter (localized units,
        /// Kerbin/Earth days, Kronometer calendars), three units at most.</summary>
        internal static string FormatRemaining(double secondsRemaining)
        {
            return KSPUtil.PrintTime(Math.Ceiling(Math.Max(secondsRemaining, 0)), 3, false);
        }
    }
}
