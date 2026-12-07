using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace TimeForScience
{
    /// <summary>Soft-dependency read of ResearchBodies' discovery state, resolved
    /// by name: a body is hidden while ResearchBodies is on and hasn't found it.</summary>
    internal static class ResearchBodiesBridge
    {
        private static readonly FieldInfo InstanceField;      // static ResearchBodies.Instance
        private static readonly PropertyInfo EnabledProp;     // static bool enabled (dereferences Instance)
        private static readonly FieldInfo DatabaseField;      // static Database.instance
        private static readonly FieldInfo BodiesField;        // Dictionary<CelestialBody, CelestialBodyInfo>
        private static readonly FieldInfo IsResearchedField;  // bool CelestialBodyInfo.isResearched

        static ResearchBodiesBridge()
        {
            Type main = AccessTools.TypeByName("ResearchBodies.ResearchBodies");
            Type database = AccessTools.TypeByName("ResearchBodies.Database");
            Type info = AccessTools.TypeByName("ResearchBodies.CelestialBodyInfo");
            if (main == null || database == null || info == null)
            {
                return;
            }

            InstanceField = AccessTools.Field(main, "Instance");
            EnabledProp = AccessTools.Property(main, "enabled");
            DatabaseField = AccessTools.Field(database, "instance");
            BodiesField = AccessTools.Field(database, "CelestialBodies");
            IsResearchedField = AccessTools.Field(info, "isResearched");
        }

        private static bool Available =>
            InstanceField != null && EnabledProp != null && DatabaseField != null
            && BodiesField != null && IsResearchedField != null;

        /// <summary>True when ResearchBodies is installed, active in this save
        /// and the body is not yet discovered. Never throws.</summary>
        internal static bool IsHidden(CelestialBody body)
        {
            if (!Available || body == null)
            {
                return false;
            }

            try
            {
                if (InstanceField.GetValue(null) == null || !(bool)EnabledProp.GetValue(null, null))
                {
                    return false;
                }

                var bodies = BodiesField.GetValue(DatabaseField.GetValue(null)) as IDictionary;
                if (bodies == null || !bodies.Contains(body))
                {
                    return false;
                }

                object entry = bodies[body];
                return entry != null && !(bool)IsResearchedField.GetValue(entry);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
