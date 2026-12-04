using System;
using System.Globalization;

namespace TimeForScience
{
    internal enum TimeMode { Normal, Multiplier, Fixed, Instant }

    internal enum FixedTimeMode { Scaled, Constant, Always }

    /// <summary>How one experimentID is timed, powered and banked. Same fields
    /// in ExperimentRules.txt entries and TIMEFORSCIENCE_DEFAULT nodes.</summary>
    internal sealed class ExperimentRule
    {
        internal const float MinMultiplier = 0.01f;
        internal const float MaxMultiplier = 1000f;

        internal TimeMode Time = TimeMode.Normal;
        internal float Multiplier = 1f;
        internal double FixedTime;
        internal FixedTimeMode FixedMode = FixedTimeMode.Scaled;
        internal bool DrawsEC = true;
        internal bool Banks = true;

        /// <summary>The hardcoded base rule: normal timing, draws EC, banks.</summary>
        internal static ExperimentRule Base()
        {
            return new ExperimentRule();
        }

        /// <summary>True when every deploy is instantaneous whatever the science.</summary>
        internal bool IsInstant
        {
            get { return Time == TimeMode.Instant; }
        }

        internal ExperimentRule Clone()
        {
            return (ExperimentRule)MemberwiseClone();
        }

        /// <summary>Equality on the fields that matter for the current mode, so
        /// a leftover multiplier on a normal rule never makes it "customised".</summary>
        internal bool SameAs(ExperimentRule other)
        {
            if (other == null || Time != other.Time || DrawsEC != other.DrawsEC || Banks != other.Banks)
            {
                return false;
            }

            switch (Time)
            {
                case TimeMode.Multiplier:
                    return Multiplier == other.Multiplier;
                case TimeMode.Fixed:
                    return FixedTime == other.FixedTime && FixedMode == other.FixedMode;
                default:
                    return true;
            }
        }

        /// <summary>Reads a rule; missing or invalid fields keep the base value,
        /// out-of-range numbers are clamped.</summary>
        internal static ExperimentRule Load(ConfigNode node)
        {
            var rule = new ExperimentRule();
            if (node == null)
            {
                return rule;
            }

            rule.Time = ParseEnum(node.GetValue("time"), TimeMode.Normal);
            rule.FixedMode = ParseEnum(node.GetValue("fixedTimeMode"), FixedTimeMode.Scaled);
            node.TryGetValue("drawsEC", ref rule.DrawsEC);
            node.TryGetValue("banks", ref rule.Banks);

            float multiplier = 1f;
            if (node.TryGetValue("multiplier", ref multiplier))
            {
                rule.Multiplier = Math.Min(Math.Max(multiplier, MinMultiplier), MaxMultiplier);
            }

            double fixedTime = 0;
            if (node.TryGetValue("fixedTime", ref fixedTime))
            {
                rule.FixedTime = Math.Min(Math.Max(fixedTime, 0), MaxFixedTime);
            }

            // A zero fixed time is the same thing as instantaneous.
            if (rule.Time == TimeMode.Fixed && rule.FixedTime <= 0)
            {
                rule.Time = TimeMode.Instant;
            }

            return rule;
        }

        /// <summary>Writes only the fields that differ from the base rule, so
        /// a "normal" rule is an empty node.</summary>
        internal void Save(ConfigNode node)
        {
            if (Time != TimeMode.Normal)
            {
                node.AddValue("time", FormatEnum(Time));
            }
            if (Time == TimeMode.Multiplier)
            {
                node.AddValue("multiplier", Multiplier.ToString("R", CultureInfo.InvariantCulture));
            }
            if (Time == TimeMode.Fixed)
            {
                node.AddValue("fixedTime", FixedTime.ToString("R", CultureInfo.InvariantCulture));
                node.AddValue("fixedTimeMode", FormatEnum(FixedMode));
            }
            if (!DrawsEC)
            {
                node.AddValue("drawsEC", "false");
            }
            if (!Banks)
            {
                node.AddValue("banks", "false");
            }
        }

        /// <summary>Upper bound for a fixed time: ten years of the game calendar.</summary>
        internal static double MaxFixedTime
        {
            get { return 10.0 * KSPUtil.dateTimeFormatter.Year; }
        }

        private static T ParseEnum<T>(string value, T fallback) where T : struct
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            T parsed;
            return Enum.TryParse(value.Trim(), true, out parsed) && Enum.IsDefined(typeof(T), parsed) ? parsed : fallback;
        }

        // Lower camel case in the files: "multiplier", "always".
        private static string FormatEnum<T>(T value) where T : struct
        {
            string name = value.ToString();
            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
