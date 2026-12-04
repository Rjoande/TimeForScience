using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using KSP.Localization;
using UnityEngine;

namespace TimeForScience
{
    /// <summary>The rules in use for every experiment, kept in
    /// PluginData/ExperimentRules.txt and reconciled with the
    /// TIMEFORSCIENCE_DEFAULT nodes at every game start.</summary>
    internal static class ExperimentRules
    {
        private const string DefaultNodeName = "TIMEFORSCIENCE_DEFAULT";
        private const string LegacyNodeName = "TIMEFORSCIENCE_EXCLUSION";
        private const string RootNodeName = "TIMEFORSCIENCE_RULES";
        private const string EntryNodeName = "EXPERIMENT";

        private const string FileHeader =
            "TimeForScience experiment rules, written by the game: edit only with KSP closed.\n" +
            "// Each EXPERIMENT holds the rule in use; its DEFAULT node is the default it had at the last check.\n" +
            "// To customise by hand, change the rule fields and leave DEFAULT as it is: a rule equal to\n" +
            "// its DEFAULT follows future default changes, a different one is kept as your choice.\n" +
            "// Fields: time = normal | multiplier | fixed | instant, multiplier, fixedTime (seconds),\n" +
            "// fixedTimeMode = scaled | constant | always, drawsEC, banks.";

        private sealed class Entry
        {
            internal ExperimentRule Rule;
            // Null for a hand-written entry without DEFAULT: adopted at the next check.
            internal ExperimentRule Default;
        }

        private enum LegacyNotice { None, Imported, Found }

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private static Dictionary<string, ExperimentRule> defaults;
        private static Dictionary<string, string> defaultSources;
        private static bool initialized;
        private static bool legacyNoticeDismissed;
        private static LegacyNotice pendingNotice;

        private static string ModRoot
        {
            get { return Path.GetDirectoryName(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        }

        private static string PluginDataPath { get { return Path.Combine(ModRoot, "PluginData"); } }
        private static string RulesPath { get { return Path.Combine(PluginDataPath, "ExperimentRules.txt"); } }
        private static string LegacyPath { get { return Path.Combine(Path.Combine(ModRoot, "Config"), "Exclusions.cfg"); } }
        private static string LegacyBackupPath { get { return Path.Combine(PluginDataPath, "Exclusions.cfg.imported"); } }

        /// <summary>The rule in use for an experiment; its default if the
        /// experiment wasn't installed at the last check.</summary>
        internal static ExperimentRule GetRule(string experimentId)
        {
            EnsureInitialized();

            Entry entry;
            if (experimentId != null && entries.TryGetValue(experimentId, out entry))
            {
                return entry.Rule;
            }

            return DefaultFor(experimentId);
        }

        /// <summary>Bumped at every rule change, so views know to refresh.</summary>
        internal static int Version { get; private set; }

        /// <summary>The current default of an experiment.</summary>
        internal static ExperimentRule GetDefault(string experimentId)
        {
            return DefaultFor(experimentId);
        }

        /// <summary>The file holding an experiment's default node, e.g.
        /// TimeForScience/Config/Defaults.cfg; null for the base rule.</summary>
        internal static string GetDefaultSource(string experimentId)
        {
            DefaultFor(experimentId);
            string source;
            return experimentId != null && defaultSources.TryGetValue(experimentId, out source) ? source : null;
        }

        /// <summary>True when the rule in use differs from the current default.</summary>
        internal static bool IsCustomised(string experimentId)
        {
            return !GetRule(experimentId).SameAs(DefaultFor(experimentId));
        }

        /// <summary>Replaces the rule of one experiment and saves the file.</summary>
        internal static void SetRule(string experimentId, ExperimentRule rule)
        {
            if (string.IsNullOrEmpty(experimentId) || rule == null)
            {
                return;
            }
            EnsureInitialized();

            Entry entry;
            if (!entries.TryGetValue(experimentId, out entry))
            {
                entry = new Entry { Default = DefaultFor(experimentId) };
                entries[experimentId] = entry;
            }
            entry.Rule = rule.Clone();
            Version++;
            Save();
        }

        /// <summary>Puts every rule, installed or not, back to its default.</summary>
        internal static void ResetAll()
        {
            EnsureInitialized();
            foreach (KeyValuePair<string, Entry> pair in entries)
            {
                pair.Value.Rule = DefaultFor(pair.Key);
            }
            Version++;
            Save();
        }

        /// <summary>Loads the rules file, imports Config/Exclusions.cfg on the
        /// first start after an update, and reconciles every installed
        /// experiment with its current default. Runs once, at the main menu.</summary>
        internal static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;

            bool fileLoaded = LoadFile();
            bool legacyPresent = File.Exists(LegacyPath);
            bool changed = false;

            if (!fileLoaded && legacyPresent)
            {
                ImportLegacy();
                pendingNotice = LegacyNotice.Imported;
                changed = true;
            }
            else if (legacyPresent && !legacyNoticeDismissed)
            {
                pendingNotice = LegacyNotice.Found;
            }

            changed |= Reconcile();
            changed |= !fileLoaded;

            if (changed)
            {
                Save();
            }
        }

        /// <summary>Tells the player Config/Exclusions.cfg is no longer read,
        /// offering to remove it (a copy stays in PluginData).</summary>
        internal static void ShowLegacyNoticeIfNeeded()
        {
            if (pendingNotice == LegacyNotice.None)
            {
                return;
            }

            string message = Localizer.Format(pendingNotice == LegacyNotice.Imported
                ? "#LOC_T4S_LegacyImported"
                : "#LOC_T4S_LegacyFound");
            pendingNotice = LegacyNotice.None;

            bool remove = true;
            PopupDialog.SpawnPopupDialog(
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new MultiOptionDialog(
                    "TimeForScienceLegacyExclusions",
                    message,
                    Localizer.Format("#LOC_T4S_ModName"),
                    HighLogic.UISkin,
                    new DialogGUIToggle(true, Localizer.Format("#LOC_T4S_LegacyRemove"), value => remove = value),
                    new DialogGUIButton(Localizer.Format("#autoLOC_174814"), () => OnLegacyNoticeClosed(remove), true)),
                false,
                HighLogic.UISkin);
        }

        private static void OnLegacyNoticeClosed(bool remove)
        {
            if (!remove)
            {
                legacyNoticeDismissed = true;
                Save();
                return;
            }

            try
            {
                Directory.CreateDirectory(PluginDataPath);
                File.Copy(LegacyPath, LegacyBackupPath, true);
                File.Delete(LegacyPath);
            }
            catch (Exception)
            {
                // Left in place: it's ignored anyway, and the notice won't
                // repeat once the rules file exists unless the file is kept.
            }
        }

        private static void EnsureInitialized()
        {
            if (!initialized)
            {
                Initialize();
            }
        }

        /// <summary>Current default for an experiment: its last
        /// TIMEFORSCIENCE_DEFAULT node, or the base rule.</summary>
        private static ExperimentRule DefaultFor(string experimentId)
        {
            if (defaults == null)
            {
                defaults = new Dictionary<string, ExperimentRule>();
                defaultSources = new Dictionary<string, string>();
                foreach (UrlDir.UrlConfig config in GameDatabase.Instance.GetConfigs(DefaultNodeName))
                {
                    string id = config.config.GetValue("experimentID");
                    if (!string.IsNullOrEmpty(id))
                    {
                        // Later nodes win, in GameDatabase order.
                        defaults[id] = ExperimentRule.Load(config.config);
                        defaultSources[id] = config.parent != null ? config.parent.url + "." + config.parent.fileExtension : null;
                    }
                }
            }

            ExperimentRule rule;
            return experimentId != null && defaults.TryGetValue(experimentId, out rule) ? rule.Clone() : ExperimentRule.Base();
        }

        /// <summary>Adds missing experiments and moves untouched rules to a
        /// changed default; customised rules are never touched. True if
        /// anything changed.</summary>
        private static bool Reconcile()
        {
            bool changed = false;

            foreach (string id in ResearchAndDevelopment.GetExperimentIDs())
            {
                ExperimentRule current = DefaultFor(id);

                Entry entry;
                if (!entries.TryGetValue(id, out entry))
                {
                    entries[id] = new Entry { Rule = current.Clone(), Default = current };
                    changed = true;
                }
                else if (entry.Default == null)
                {
                    entry.Default = current;
                    changed = true;
                }
                else if (!entry.Default.SameAs(current))
                {
                    if (entry.Rule.SameAs(entry.Default))
                    {
                        entry.Rule = current.Clone();
                    }
                    entry.Default = current;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>Rebuilds the rules from the old TIMEFORSCIENCE_EXCLUSION
        /// nodes: listed experiments get their exclusions, every other one is
        /// normal, as 0.2.x behaved.</summary>
        private static void ImportLegacy()
        {
            entries.Clear();

            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes(LegacyNodeName))
            {
                string id = node.GetValue("experimentID");
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                Entry entry;
                if (!entries.TryGetValue(id, out entry))
                {
                    entry = new Entry { Rule = ExperimentRule.Base(), Default = DefaultFor(id) };
                    entries[id] = entry;
                }

                bool excludeTimer = false;
                bool excludeEc = false;
                bool excludeBanking = false;
                node.TryGetValue("excludeFromTimer", ref excludeTimer);
                node.TryGetValue("excludeFromEC", ref excludeEc);
                node.TryGetValue("excludeFromBanking", ref excludeBanking);

                if (excludeTimer)
                {
                    entry.Rule.Time = TimeMode.Instant;
                }
                if (excludeEc)
                {
                    entry.Rule.DrawsEC = false;
                }
                if (excludeBanking)
                {
                    entry.Rule.Banks = false;
                }
            }

            foreach (string id in ResearchAndDevelopment.GetExperimentIDs())
            {
                if (!entries.ContainsKey(id))
                {
                    entries[id] = new Entry { Rule = ExperimentRule.Base(), Default = DefaultFor(id) };
                }
            }
        }

        /// <summary>Reads the rules file into memory. False if it's missing or
        /// unreadable (an unreadable one is kept aside as .bad).</summary>
        private static bool LoadFile()
        {
            entries.Clear();

            if (!File.Exists(RulesPath))
            {
                return false;
            }

            ConfigNode root = ConfigNode.Load(RulesPath);
            ConfigNode rules = root != null ? root.GetNode(RootNodeName) : null;
            if (rules == null)
            {
                try
                {
                    File.Copy(RulesPath, RulesPath + ".bad", true);
                }
                catch (Exception)
                {
                }
                return false;
            }

            rules.TryGetValue("legacyNoticeDismissed", ref legacyNoticeDismissed);

            foreach (ConfigNode node in rules.GetNodes(EntryNodeName))
            {
                string id = node.GetValue("experimentID");
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                ConfigNode defaultNode = node.GetNode("DEFAULT");
                entries[id] = new Entry
                {
                    Rule = ExperimentRule.Load(node),
                    Default = defaultNode != null ? ExperimentRule.Load(defaultNode) : null,
                };
            }

            return true;
        }

        private static void Save()
        {
            var root = new ConfigNode();
            ConfigNode rules = root.AddNode(RootNodeName);

            if (legacyNoticeDismissed)
            {
                rules.AddValue("legacyNoticeDismissed", "true");
            }

            foreach (KeyValuePair<string, Entry> pair in entries.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                ConfigNode node = rules.AddNode(EntryNodeName);
                node.AddValue("experimentID", pair.Key);
                pair.Value.Rule.Save(node);
                (pair.Value.Default ?? ExperimentRule.Base()).Save(node.AddNode("DEFAULT"));
            }

            try
            {
                Directory.CreateDirectory(PluginDataPath);
                root.Save(RulesPath, FileHeader);
            }
            catch (Exception)
            {
                // Unwritable PluginData: rules still apply for this session.
            }
        }
    }
}
