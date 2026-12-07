using System;
using System.Collections.Generic;
using KSP.Localization;

namespace TimeForScience
{
    /// <summary>One entry of the body menu: a celestial body, or the KSC area of
    /// the home body (its mini-biomes), with its depth in the system tree.</summary>
    internal sealed class SimBody
    {
        internal CelestialBody Body;
        internal bool Ksc;
        internal int Depth;
        internal string Name;
    }

    /// <summary>One biome of a body: the name the science subject uses, and the
    /// one shown to the player.</summary>
    internal sealed class SimBiome
    {
        internal string Tag;
        internal string Display;
    }

    /// <summary>What a run of the selected experiment would be at the chosen location.</summary>
    internal sealed class SimResult
    {
        internal bool Possible;
        internal float Science;
        internal float SubjectScience;
        internal float SubjectCap;
        internal bool SubjectKnown;
        internal double Seconds;
        internal float ECRate;
    }

    /// <summary>The location picked in the Simulation tab, kept for the game
    /// session and shared with the Vessel tab, plus the lists it is picked from.</summary>
    internal static class Simulation
    {
        internal static readonly ExperimentSituations[] Situations =
        {
            ExperimentSituations.SrfLanded, ExperimentSituations.SrfSplashed,
            ExperimentSituations.FlyingLow, ExperimentSituations.FlyingHigh,
            ExperimentSituations.InSpaceLow, ExperimentSituations.InSpaceHigh,
        };

        internal static CelestialBody Body;
        internal static bool Ksc;
        internal static ExperimentSituations Situation = ExperimentSituations.InSpaceLow;
        internal static string Biome = "";
        internal static bool FirstRun = true;

        /// <summary>R&amp;D keeps subjects only in Career and Science games.</summary>
        internal static bool HasRnD => ResearchAndDevelopment.Instance != null;

        /// <summary>Bodies as a tree like the Tracking Station: stars, then the
        /// bodies orbiting each by semi-major axis, recursively. Bodies hidden by
        /// ResearchBodies are left out; their moons hang on the nearest visible one.</summary>
        internal static List<SimBody> Bodies()
        {
            var list = new List<SimBody>();
            List<CelestialBody> all = FlightGlobals.Bodies;
            if (all == null || all.Count == 0)
            {
                return list;
            }

            var roots = new List<CelestialBody>();
            foreach (CelestialBody b in all)
            {
                if (b != null && (b.referenceBody == null || b.referenceBody == b))
                {
                    roots.Add(b);
                }
            }
            CelestialBody first = all[0];
            roots.Sort((a, b) => a == first ? -1 : b == first ? 1 : string.Compare(BodyName(a), BodyName(b), StringComparison.CurrentCultureIgnoreCase));

            var visited = new HashSet<CelestialBody>();
            foreach (CelestialBody root in roots)
            {
                AddTree(list, all, root, 0, visited);
            }
            return list;
        }

        private static void AddTree(List<SimBody> list, List<CelestialBody> all, CelestialBody body, int depth, HashSet<CelestialBody> visited)
        {
            if (!visited.Add(body))
            {
                return;
            }

            bool visible = !ResearchBodiesBridge.IsHidden(body);
            int childDepth = depth;
            if (visible)
            {
                list.Add(new SimBody { Body = body, Depth = depth, Name = BodyName(body) });
                childDepth = depth + 1;
                if (body == FlightGlobals.GetHomeBody() && KscBiomes(body).Count > 0)
                {
                    list.Add(new SimBody { Body = body, Ksc = true, Depth = childDepth, Name = Localizer.Format("#LOC_T4S_SimKscBody", BodyName(body)) });
                }
            }

            var children = new List<CelestialBody>();
            foreach (CelestialBody b in all)
            {
                if (b != null && b != body && b.referenceBody == body)
                {
                    children.Add(b);
                }
            }
            children.Sort((a, b) => SemiMajorAxis(a).CompareTo(SemiMajorAxis(b)));
            foreach (CelestialBody child in children)
            {
                AddTree(list, all, child, childDepth, visited);
            }
        }

        private static double SemiMajorAxis(CelestialBody body)
        {
            return body.orbit != null ? body.orbit.semiMajorAxis : 0.0;
        }

        internal static string BodyName(CelestialBody body)
        {
            return body.displayName.LocalizeRemoveGender();
        }

        /// <summary>Whether the location itself allows the situation, whatever the experiment.</summary>
        internal static bool LocationAllows(CelestialBody body, bool ksc, ExperimentSituations situation)
        {
            if (ksc)
            {
                return situation == ExperimentSituations.SrfLanded;
            }
            switch (situation)
            {
                case ExperimentSituations.SrfLanded:
                    return body.hasSolidSurface;
                case ExperimentSituations.SrfSplashed:
                    return body.ocean;
                case ExperimentSituations.FlyingLow:
                case ExperimentSituations.FlyingHigh:
                    return body.atmosphere;
                default:
                    return true;
            }
        }

        /// <summary>The situation can be both reached here and used by the experiment.</summary>
        internal static bool Allows(ScienceExperiment experiment, CelestialBody body, bool ksc, ExperimentSituations situation)
        {
            return LocationAllows(body, ksc, situation) && experiment.IsAvailableWhile(situation, body);
        }

        /// <summary>The biomes to pick from, sorted by shown name: the map biomes,
        /// or the KSC mini-biomes (as a craft landed there reports them).</summary>
        internal static List<SimBiome> Biomes(CelestialBody body, bool ksc)
        {
            if (ksc)
            {
                return KscBiomes(body);
            }

            var list = new List<SimBiome>();
            if (body.BiomeMap != null && body.BiomeMap.Attributes != null)
            {
                var seen = new HashSet<string>();
                foreach (CBAttributeMapSO.MapAttribute attribute in body.BiomeMap.Attributes)
                {
                    if (attribute != null && !string.IsNullOrEmpty(attribute.name) && seen.Add(attribute.name))
                    {
                        list.Add(new SimBiome { Tag = attribute.name, Display = ScienceUtil.GetBiomedisplayName(body, attribute.name) });
                    }
                }
            }
            Sort(list);
            return list;
        }

        private static List<SimBiome> KscBiomes(CelestialBody body)
        {
            var list = new List<SimBiome>();
            if (body.MiniBiomes == null)
            {
                return list;
            }

            var seen = new HashSet<string>();
            foreach (MiniBiome mini in body.MiniBiomes)
            {
                if (mini == null)
                {
                    continue;
                }
                string tag = MiniBiome.ConvertTagtoLandedAt(mini.TagKey);
                if (string.IsNullOrEmpty(tag) || !seen.Add(tag))
                {
                    continue;
                }
                string display = mini.GetDisplayName;
                list.Add(new SimBiome { Tag = tag, Display = string.IsNullOrEmpty(display) ? tag : display });
            }
            Sort(list);
            return list;
        }

        private static void Sort(List<SimBiome> list)
        {
            list.Sort((a, b) => string.Compare(a.Display, b.Display, StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>Brings the location back to something valid for this
        /// experiment: home body at first, the same situation when still
        /// possible, else the first possible one; a biome of the list.</summary>
        internal static void Normalize(ScienceExperiment experiment, List<SimBody> bodies)
        {
            bool found = false;
            foreach (SimBody b in bodies)
            {
                if (b.Body == Body && b.Ksc == Ksc)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                CelestialBody home = FlightGlobals.GetHomeBody();
                SimBody pick = bodies.Find(b => b.Body == home && !b.Ksc) ?? (bodies.Count > 0 ? bodies[0] : null);
                Body = pick != null ? pick.Body : null;
                Ksc = false;
            }
            if (Body == null || experiment == null)
            {
                return;
            }

            if (!Allows(experiment, Body, Ksc, Situation))
            {
                foreach (ExperimentSituations s in Situations)
                {
                    if (Allows(experiment, Body, Ksc, s))
                    {
                        Situation = s;
                        break;
                    }
                }
            }

            if (!BiomeMatters(experiment))
            {
                return;
            }
            List<SimBiome> biomes = Biomes(Body, Ksc);
            if (biomes.Count == 0)
            {
                Biome = "";
            }
            else if (biomes.Find(b => b.Tag == Biome) == null)
            {
                Biome = biomes[0].Tag;
            }
        }

        /// <summary>The experiment records a biome in the chosen situation.</summary>
        internal static bool BiomeMatters(ScienceExperiment experiment)
        {
            return experiment.BiomeIsRelevantWhile(Situation);
        }

        /// <summary>The run at the chosen location, with the same math as a deploy.</summary>
        internal static SimResult Compute(ExperimentInfo info)
        {
            var result = new SimResult();
            ScienceExperiment experiment = info.Experiment;
            if (Body == null || experiment == null || !Allows(experiment, Body, Ksc, Situation))
            {
                return result;
            }

            string biome = "";
            string display = "";
            if (BiomeMatters(experiment))
            {
                SimBiome b = Biomes(Body, Ksc).Find(x => x.Tag == Biome);
                if (b != null)
                {
                    biome = b.Tag;
                    display = b.Display;
                }
            }

            bool firstRun = FirstRun || !HasRnD;
            string subjectId = ScienceTiming.ComputeSubjectId(experiment, Body, Situation, biome);
            ScienceSubject known = firstRun ? null : ResearchAndDevelopment.GetSubjectByID(subjectId);

            result.Possible = true;
            result.Science = firstRun
                ? ScienceTiming.ComputeFirstRunScienceValue(experiment, Body, Situation, biome, display)
                : ScienceTiming.ComputeScienceValue(experiment, Body, Situation, biome, subjectId, 1f);
            ScienceSubject subject = known ?? new ScienceSubject(experiment, Situation, Body, biome, display);
            result.SubjectKnown = known != null;
            result.SubjectScience = subject.science;
            result.SubjectCap = subject.scienceCap;
            result.Seconds = ScienceTiming.ComputeRunSeconds(info.Id, subjectId, result.Science, Situation, firstRun);
            result.ECRate = result.Seconds > 0 ? TimeForScienceSettings.ComputeECRate(experiment) : 0f;
            return result;
        }
    }
}
