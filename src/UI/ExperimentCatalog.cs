using System;
using System.Collections.Generic;
using KSP.Localization;

namespace TimeForScience
{
    /// <summary>A part that carries an experiment, as listed in the Parts tab.</summary>
    internal sealed class ExperimentPart
    {
        internal AvailablePart Part;
        internal string Title;
        internal string Module;
        internal bool Supported;

        /// <summary>The module can run the experiment again (stock rerunnable).</summary>
        internal bool Rerunnable;

        /// <summary>A DMagic module, which scales the science by its own level.</summary>
        internal bool DMagic;
    }

    /// <summary>One installed experiment with what the window shows about it.</summary>
    internal sealed class ExperimentInfo
    {
        internal string Id;
        internal string Title;
        internal string Mod;
        internal string DefinitionFile;
        internal ScienceExperiment Experiment;
        internal readonly List<ExperimentPart> Parts = new List<ExperimentPart>();

        /// <summary>True when at least one part carries it in a module T4S times.</summary>
        internal bool Handled;
    }

    /// <summary>Every installed experiment, with its mod of origin and the parts
    /// that carry it. Built once per game start, on first use.</summary>
    internal static class ExperimentCatalog
    {
        private static List<ExperimentInfo> all;
        private static List<string> mods;

        internal static List<ExperimentInfo> All
        {
            get
            {
                if (all == null)
                {
                    Build();
                }
                return all;
            }
        }

        /// <summary>Distinct mods of origin, sorted.</summary>
        internal static List<string> Mods
        {
            get
            {
                if (mods == null)
                {
                    Build();
                }
                return mods;
            }
        }

        private static void Build()
        {
            all = new List<ExperimentInfo>();
            var byId = new Dictionary<string, ExperimentInfo>();

            foreach (string id in ResearchAndDevelopment.GetExperimentIDs())
            {
                ScienceExperiment experiment = ResearchAndDevelopment.GetExperiment(id);
                if (experiment == null || byId.ContainsKey(id))
                {
                    continue;
                }

                var info = new ExperimentInfo
                {
                    Id = id,
                    Experiment = experiment,
                    Title = string.IsNullOrEmpty(experiment.experimentTitle) ? id : Localizer.Format(experiment.experimentTitle),
                };
                byId[id] = info;
                all.Add(info);
            }

            foreach (UrlDir.UrlConfig config in GameDatabase.Instance.GetConfigs("EXPERIMENT_DEFINITION"))
            {
                ExperimentInfo info;
                string id = config.config.GetValue("id");
                if (id != null && byId.TryGetValue(id, out info) && config.parent != null)
                {
                    info.Mod = ModOf(config.parent.url);
                    info.DefinitionFile = config.parent.url + "." + config.parent.fileExtension;
                }
            }

            // Only KSP itself adds experiments without a definition (the stock "recovery").
            foreach (ExperimentInfo info in all)
            {
                if (info.DefinitionFile == null)
                {
                    info.Mod = "Squad";
                }
            }

            foreach (AvailablePart part in PartLoader.LoadedPartsList)
            {
                if (part == null || part.partPrefab == null)
                {
                    continue;
                }

                foreach (PartModule module in part.partPrefab.Modules)
                {
                    AddPart(byId, part, module);
                }
            }

            all.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));

            var modSet = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ExperimentInfo info in all)
            {
                modSet.Add(info.Mod);
            }
            mods = new List<string>(modSet);
        }

        private static void AddPart(Dictionary<string, ExperimentInfo> byId, AvailablePart part, PartModule module)
        {
            string id;
            bool supported;
            string moduleLabel;
            bool rerunnable = false;
            bool dmagic = false;

            var science = module as ModuleScienceExperiment;
            if (science != null)
            {
                id = science.experimentID;
                supported = true;
                moduleLabel = ModuleLabel(module);
                rerunnable = science.rerunnable;
                dmagic = DMagicBridge.IsDMagic(module);
            }
            else
            {
                id = GenericExperimentId(module);
                supported = false;
                moduleLabel = Localizer.Format("#LOC_T4S_ModuleUnsupported", module.moduleName);
            }

            ExperimentInfo info;
            if (string.IsNullOrEmpty(id) || !byId.TryGetValue(id, out info))
            {
                return;
            }

            string title = string.IsNullOrEmpty(part.title) ? part.name : part.title;
            foreach (ExperimentPart known in info.Parts)
            {
                // EVA kerbal variants share a title: one row each title and module.
                if (known.Title == title && known.Module == moduleLabel)
                {
                    return;
                }
            }

            info.Parts.Add(new ExperimentPart
            {
                Part = part,
                Title = title,
                Module = moduleLabel,
                Supported = supported,
                Rerunnable = rerunnable,
                DMagic = dmagic,
            });
            info.Handled |= supported;
        }

        /// <summary>Who provides a timed module: stock, or the assembly that defines it.</summary>
        private static string ModuleLabel(PartModule module)
        {
            Type type = module.GetType();
            if (type.Assembly == typeof(ModuleScienceExperiment).Assembly)
            {
                return Localizer.Format("#LOC_T4S_ModuleStock");
            }
            return type.Assembly.GetName().Name;
        }

        /// <summary>The experiment id of a module T4S doesn't time, read from a
        /// field named experimentID (any case), as most science modules call it.</summary>
        private static string GenericExperimentId(PartModule module)
        {
            if (module.Fields == null)
            {
                return null;
            }

            foreach (BaseField field in module.Fields)
            {
                if (string.Equals(field.name, "experimentID", StringComparison.OrdinalIgnoreCase))
                {
                    return field.GetValue(module) as string;
                }
            }
            return null;
        }

        /// <summary>Mod name from a GameData url: its first folder, with the two
        /// stock expansions spelled out.</summary>
        private static string ModOf(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return "?";
            }

            string[] parts = url.Split('/');
            if (parts.Length > 1 && parts[0] == "SquadExpansion")
            {
                if (parts[1] == "MakingHistory")
                {
                    return "Making History";
                }
                if (parts[1] == "Serenity")
                {
                    return "Breaking Ground";
                }
                return parts[0] + "/" + parts[1];
            }
            return parts[0];
        }
    }
}
