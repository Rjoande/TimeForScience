using System;
using System.Collections.Generic;
using System.Globalization;
using KSP.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TimeForScience
{
    /// <summary>The experiments window (Space Center and editors): experiment
    /// list on the left, Rules/Info/Parts/Simulation tabs on the right, save summary below.</summary>
    internal sealed class ExperimentWindow : MonoBehaviour
    {
        private const string LockHover = "TimeForScience_WindowHover";
        private const string LockKeyboard = "TimeForScience_WindowKeyboard";

        private const float WindowWidth = 940f;
        private const float WindowHeight = 600f;
        private const float ListWidth = 420f;
        private const float RowHeight = 22f;
        private const float ColMod = 100f;
        private const float ColTime = 92f;
        private const float ColEC = 34f;
        private const float ColBank = 40f;
        private const float SmallFont = 12f;

        private const float LabelColumn = 80f;
        private const int MenuRows = 12;

        private enum DetailTab { Rules, Info, Parts, Simulation }

        private sealed class RowView
        {
            internal ExperimentInfo Info;
            internal GameObject Go;
            internal Image Background;
            internal TextMeshProUGUI Name;
            internal TextMeshProUGUI Mod;
            internal TextMeshProUGUI Time;
            internal TextMeshProUGUI EC;
            internal TextMeshProUGUI Bank;
        }

        private static Vector2 savedPosition = Vector2.zero;
        private static string lastSelectedId;
        private static DetailTab lastTab = DetailTab.Rules;

        private Action onCloseClicked;
        private bool editor;
        private RectTransform rect;
        private Canvas canvas;

        private TMP_InputField searchField;
        private Toggle modifiedToggle;
        private Toggle handledToggle;
        private TMP_Dropdown modDropdown;
        private int modIndex = -1;
        private RectTransform listContent;
        private readonly List<RowView> rows = new List<RowView>();
        private TextMeshProUGUI noMatch;

        private readonly List<Button> tabButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
        private TextMeshProUGUI detailTitle;
        private TextMeshProUGUI detailSubtitle;
        private RectTransform detailContent;
        private ScrollRect detailScroll;

        private TextMeshProUGUI saveSummary;
        private TextMeshProUGUI changedCount;
        private Button resetAllButton;

        private readonly List<TMP_InputField> inputs = new List<TMP_InputField>();
        private readonly List<TMP_Dropdown> detailDropdowns = new List<TMP_Dropdown>();
        private bool pendingRebuild;
        private bool pointerInside;
        private ExperimentInfo selected;
        private DetailTab tab = DetailTab.Rules;
        private int unitIndex;
        private int seenVersion = -1;
        private bool building;
        private bool keyboardLocked;
        private bool hoverLocked;

        /// <summary>Opens the window on the main canvas.</summary>
        internal static ExperimentWindow Create(Action onCloseClicked)
        {
            RectTransform parent = MainCanvasUtil.MainCanvasRect;
            if (parent == null)
            {
                return null;
            }

            var go = new GameObject("TimeForScienceExperimentWindow", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ExperimentWindow window = go.AddComponent<ExperimentWindow>();
            window.onCloseClicked = onCloseClicked;
            window.editor = HighLogic.LoadedSceneIsEditor;
            window.Build();
            return window;
        }

        internal void Close()
        {
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (rect != null)
            {
                savedPosition = rect.anchoredPosition;
            }
            if (selected != null)
            {
                lastSelectedId = selected.Id;
            }
            lastTab = tab;
            SetKeyboardLock(false);
            SetHoverLock(false);
        }

        private void Update()
        {
            bool focused = false;
            foreach (TMP_InputField field in inputs)
            {
                if (field != null && field.isFocused)
                {
                    focused = true;
                    break;
                }
            }
            if (focused != keyboardLocked)
            {
                SetKeyboardLock(focused);
            }

            // Rules changed elsewhere (another window instance, a reset): refresh.
            if (ExperimentRules.Version != seenVersion)
            {
                RefreshAll();
            }
            else if (pendingRebuild)
            {
                RebuildDetail();
            }

            // An open menu list may reach outside the window: keep the scene locked meanwhile.
            bool expanded = modDropdown != null && modDropdown.IsExpanded;
            foreach (TMP_Dropdown d in detailDropdowns)
            {
                expanded |= d != null && d.IsExpanded;
            }
            SetHoverLock(pointerInside || expanded);
        }

        private void SetKeyboardLock(bool on)
        {
            keyboardLocked = on;
            if (on)
            {
                ControlTypes types = ControlTypes.KEYBOARDINPUT;
                if (editor)
                {
                    types |= ControlTypes.EDITOR_LOCK;
                }
                InputLockManager.SetControlLock(types, LockKeyboard);
            }
            else
            {
                InputLockManager.RemoveControlLock(LockKeyboard);
            }
        }

        private void SetHoverLock(bool on)
        {
            if (on == hoverLocked)
            {
                return;
            }
            hoverLocked = on;
            if (on)
            {
                // Camera too, or the mouse wheel scrolling the list would also zoom.
                ControlTypes types = ControlTypes.CAMERACONTROLS | (editor ? ControlTypes.EDITOR_LOCK : ControlTypes.KSC_FACILITIES);
                InputLockManager.SetControlLock(types, LockHover);
            }
            else
            {
                InputLockManager.RemoveControlLock(LockHover);
            }
        }

        // ------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------
        private void Build()
        {
            building = true;
            rect = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            rect.anchoredPosition = savedPosition;

            AddChrome();

            VerticalLayoutGroup vlg = gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 6, 10);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            BuildTitleBar();

            if (!TimeForScienceSettings.ModActive)
            {
                Ui.Para(transform, Localizer.Format("#LOC_T4S_Window_Inactive"), SmallFont, Ui.Warn);
            }

            GameObject body = Ui.Row(transform, "Body", -1f, 8f);
            body.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            Ui.Layout(body, -1f, -1f, 1f, 1f);
            BuildListPane(body.transform);
            BuildDetailPane(body.transform);

            BuildBottomBar();

            tab = lastTab;
            ExperimentInfo initial = null;
            foreach (ExperimentInfo info in ExperimentCatalog.All)
            {
                if (info.Id == lastSelectedId)
                {
                    initial = info;
                }
            }
            building = false;

            ApplyFilter();
            Select(initial ?? FirstVisible());
            RefreshAll();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

        private void AddChrome()
        {
            UISkinDef skin = Ui.Skin;
            var backing = new GameObject("Backing", typeof(RectTransform));
            backing.transform.SetParent(transform, false);
            backing.transform.SetAsFirstSibling();
            var brt = (RectTransform)backing.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(3f, 3f);
            brt.offsetMax = new Vector2(-3f, -3f);
            backing.AddComponent<LayoutElement>().ignoreLayout = true;
            Image bi = backing.AddComponent<Image>();
            bi.color = Ui.Opaque;
            bi.raycastTarget = false;

            Image bg = gameObject.AddComponent<Image>();
            Sprite ws = skin != null && skin.window != null && skin.window.normal != null ? skin.window.normal.background : null;
            bg.sprite = ws;
            bg.type = Image.Type.Sliced;
            bg.color = ws != null ? Color.white : Ui.Opaque;
            bg.raycastTarget = true;

            gameObject.AddComponent<HoverLock>().Window = this;
            gameObject.AddComponent<BringToFront>();
        }

        private void BuildTitleBar()
        {
            GameObject bar = Ui.Row(transform, "TitleBar", 26f, 4f);
            Image barImg = bar.AddComponent<Image>();
            barImg.color = new Color(1f, 1f, 1f, 0.03f);
            WindowDragger dragger = bar.AddComponent<WindowDragger>();
            dragger.Target = rect;
            dragger.Canvas = canvas;

            TextMeshProUGUI title = Ui.Label(bar.transform, Localizer.Format("#LOC_T4S_Window_Title"), -1f, 22f);
            title.fontStyle = FontStyles.Bold;
            Ui.Button(bar.transform, "X", 28f, 22f, () => onCloseClicked?.Invoke(), out _);
        }

        private void BuildListPane(Transform parent)
        {
            GameObject pane = Ui.Column(parent, "ListPane", 4f, new RectOffset(0, 0, 0, 0));
            Ui.Layout(pane, ListWidth, -1f, 0f, 1f);

            searchField = Ui.Input(pane.transform, "", -1f, 26f);
            Ui.SetPlaceholder(searchField, Localizer.Format("#LOC_T4S_Search"));
            searchField.onValueChanged.AddListener(_ => ApplyFilter());
            inputs.Add(searchField);

            GameObject filters = Ui.Row(pane.transform, "Filters", 24f, 6f);
            modifiedToggle = Ui.Toggle(filters.transform, Localizer.Format("#LOC_T4S_FilterModified"), false, 130f, 22f, _ => ApplyFilter());
            handledToggle = Ui.Toggle(filters.transform, Localizer.Format("#LOC_T4S_FilterHandled"), false, 150f, 22f, _ => ApplyFilter());
            modDropdown = Ui.Dropdown(filters.transform, -1f, 22f, MenuRows, out TextMeshProUGUI modCaption);
            var modOptions = new List<string> { Localizer.Format("#LOC_T4S_AllMods") };
            modOptions.AddRange(ExperimentCatalog.Mods);
            modDropdown.AddOptions(modOptions);
            modDropdown.value = modIndex + 1;
            modCaption.text = modOptions[modIndex + 1];
            modDropdown.onValueChanged.AddListener(v =>
            {
                modIndex = v - 1;
                modCaption.text = modOptions[v];
                ApplyFilter();
            });

            GameObject header = Ui.Row(pane.transform, "Header", 18f, 4f);
            header.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 26, 0, 0);
            HeaderLabel(header.transform, "#LOC_T4S_ColExperiment", -1f);
            HeaderLabel(header.transform, "#LOC_T4S_ColMod", ColMod);
            HeaderLabel(header.transform, "#LOC_T4S_ColTime", ColTime);
            HeaderLabel(header.transform, "#LOC_T4S_ColEC", ColEC);
            HeaderLabel(header.transform, "#LOC_T4S_ColBank", ColBank);

            listContent = Ui.ScrollList(pane.transform, out ScrollRect listScroll);
            Ui.Layout(Ui.RootUnder(listScroll, pane.transform), -1f, -1f, 1f, 1f);

            foreach (ExperimentInfo info in ExperimentCatalog.All)
            {
                rows.Add(BuildRow(info));
            }

            noMatch = Ui.Label(listContent, Localizer.Format("#LOC_T4S_NoMatch"), -1f, RowHeight);
            noMatch.color = Ui.Dim;
        }

        private static void HeaderLabel(Transform parent, string key, float width)
        {
            TextMeshProUGUI t = Ui.Label(parent, Localizer.Format(key), width, 18f);
            t.fontSize = SmallFont;
            t.color = Ui.Dim;
        }

        private RowView BuildRow(ExperimentInfo info)
        {
            GameObject go = Ui.Row(listContent, "Row_" + info.Id, RowHeight, 4f);
            go.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(4, 4, 0, 0);
            Image bg = go.AddComponent<Image>();
            bg.color = Ui.RowIdle;
            bg.raycastTarget = true;
            RowClick click = go.AddComponent<RowClick>();
            click.Window = this;
            click.Info = info;

            var row = new RowView
            {
                Info = info,
                Go = go,
                Background = bg,
                Name = Ui.Label(go.transform, "", -1f, RowHeight),
                Mod = Ui.Label(go.transform, info.Mod, ColMod, RowHeight),
                Time = Ui.Label(go.transform, "", ColTime, RowHeight),
                EC = Ui.Label(go.transform, "", ColEC, RowHeight),
                Bank = Ui.Label(go.transform, "", ColBank, RowHeight),
            };
            row.Mod.fontSize = SmallFont;
            row.EC.alignment = TextAlignmentOptions.Center;
            row.Bank.alignment = TextAlignmentOptions.Center;
            return row;
        }

        private void BuildDetailPane(Transform parent)
        {
            GameObject pane = Ui.Column(parent, "DetailPane", 4f, new RectOffset(0, 0, 0, 0));
            Ui.Layout(pane, -1f, -1f, 1f, 1f);

            GameObject tabs = Ui.Row(pane.transform, "Tabs", 24f, 3f);
            AddTab(tabs.transform, "#LOC_T4S_TabRules", DetailTab.Rules);
            AddTab(tabs.transform, "#LOC_T4S_TabInfo", DetailTab.Info);
            AddTab(tabs.transform, "#LOC_T4S_TabParts", DetailTab.Parts);
            AddTab(tabs.transform, "#LOC_T4S_TabSim", DetailTab.Simulation);

            GameObject box = Ui.Column(pane.transform, "Detail", 2f, new RectOffset(10, 6, 6, 6));
            Ui.Box(box);
            Ui.Layout(box, -1f, -1f, 1f, 1f);

            detailTitle = Ui.Label(box.transform, "", -1f, 24f);
            detailTitle.fontSize = 17f;
            detailTitle.fontStyle = FontStyles.Bold;
            detailTitle.color = Ui.Heading;
            detailSubtitle = Ui.Label(box.transform, "", -1f, 16f);
            detailSubtitle.fontSize = SmallFont;
            detailSubtitle.color = Ui.Dim;

            detailContent = Ui.ScrollList(box.transform, out detailScroll);
            Ui.Layout(Ui.RootUnder(detailScroll, box.transform), -1f, -1f, 1f, 1f);
            detailContent.GetComponent<VerticalLayoutGroup>().spacing = 3f;
        }

        private void AddTab(Transform parent, string key, DetailTab value)
        {
            Button b = Ui.Button(parent, Localizer.Format(key), 100f, 22f, () => SelectTab(value), out TextMeshProUGUI label);
            tabButtons.Add(b);
            tabLabels.Add(label);
        }

        private void BuildBottomBar()
        {
            GameObject bar = Ui.Row(transform, "BottomBar", 32f, 8f);
            HorizontalLayoutGroup h = bar.GetComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(8, 4, 3, 3);
            Ui.Box(bar);

            saveSummary = Ui.Label(bar.transform, "", -1f, 24f);
            saveSummary.fontSize = SmallFont;
            changedCount = Ui.Label(bar.transform, "", 190f, 24f);
            changedCount.fontSize = SmallFont;
            changedCount.alignment = TextAlignmentOptions.MidlineRight;
            resetAllButton = Ui.Button(bar.transform, Localizer.Format("#LOC_T4S_ResetAll"), 150f, 24f, OnResetAllClicked, out _);
        }

        // ------------------------------------------------------------------
        // List
        // ------------------------------------------------------------------
        private void ApplyFilter()
        {
            if (building || noMatch == null)
            {
                return;
            }

            string query = searchField != null ? searchField.text.Trim() : "";
            string mod = modIndex < 0 ? null : ExperimentCatalog.Mods[modIndex];
            int visible = 0;
            foreach (RowView row in rows)
            {
                ExperimentInfo info = row.Info;
                bool show = (query.Length == 0
                        || info.Title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                        || info.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    && (!modifiedToggle.isOn || ExperimentRules.IsCustomised(info.Id))
                    && (!handledToggle.isOn || info.Handled)
                    && (mod == null || info.Mod == mod);
                row.Go.SetActive(show);
                if (show)
                {
                    visible++;
                }
            }
            noMatch.gameObject.SetActive(visible == 0);
            noMatch.transform.SetAsLastSibling();
        }

        private ExperimentInfo FirstVisible()
        {
            foreach (RowView row in rows)
            {
                if (row.Go.activeSelf)
                {
                    return row.Info;
                }
            }
            return null;
        }

        private void RefreshRow(RowView row)
        {
            ExperimentInfo info = row.Info;
            ExperimentRule rule = ExperimentRules.GetRule(info.Id);
            bool customised = ExperimentRules.IsCustomised(info.Id);
            row.Name.text = (customised ? "<color=" + Ui.Hex(Ui.Heading) + "><b>* </b></color>" : "") + info.Title;

            if (info.Handled)
            {
                row.Time.text = TimeLabel(rule);
                row.EC.text = YesNo(rule.DrawsEC && !rule.IsInstant, rule.IsInstant);
                row.Bank.text = YesNo(rule.Banks && !rule.IsInstant, rule.IsInstant);
            }
            else
            {
                row.Time.text = "-";
                row.EC.text = "-";
                row.Bank.text = "-";
            }

            Color text = info.Handled ? Color.white : Ui.Dim;
            row.Name.color = text;
            row.Time.color = text;
            row.EC.color = text;
            row.Bank.color = text;
            row.Mod.color = Ui.Dim;
            row.Background.color = info == selected ? Ui.Selected : Ui.RowIdle;
        }

        private static string YesNo(bool value, bool dash)
        {
            if (dash)
            {
                return "-";
            }
            return Localizer.Format(value ? "#LOC_T4S_Yes" : "#LOC_T4S_No");
        }

        /// <summary>Short form of a rule's time: Normal, x2.5, Fixed 1h 30m, Instant.</summary>
        private static string TimeLabel(ExperimentRule rule)
        {
            switch (rule.Time)
            {
                case TimeMode.Multiplier:
                    return Localizer.Format("#LOC_T4S_TimeMultShort", FormatNumber(rule.Multiplier));
                case TimeMode.Fixed:
                    return rule.FixedTime <= 0
                        ? Localizer.Format("#LOC_T4S_TimeInstant")
                        : Localizer.Format("#LOC_T4S_TimeFixedShort", ShortDuration(rule.FixedTime));
                case TimeMode.Instant:
                    return Localizer.Format("#LOC_T4S_TimeInstant");
                default:
                    return Localizer.Format("#LOC_T4S_TimeNormal");
            }
        }

        /// <summary>A duration in its largest unit, plus the next one when the
        /// largest does not divide it (game calendar).</summary>
        private static string ShortDuration(double seconds)
        {
            IDateTimeFormatter f = KSPUtil.dateTimeFormatter;
            double unit = seconds >= f.Year ? f.Year
                : seconds >= f.Day ? f.Day
                : seconds >= f.Hour ? f.Hour
                : seconds >= f.Minute ? f.Minute
                : 1d;
            return KSPUtil.PrintTime(seconds, unit > 1d && seconds % unit >= 1d ? 2 : 1, false);
        }

        private static string FormatNumber(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------
        // Selection and tabs
        // ------------------------------------------------------------------
        private void Select(ExperimentInfo info)
        {
            selected = info;
            ExperimentRule rule = info != null ? ExperimentRules.GetRule(info.Id) : null;
            unitIndex = rule != null ? BestUnit(rule.FixedTime) : 0;
            foreach (RowView row in rows)
            {
                row.Background.color = row.Info == selected ? Ui.Selected : Ui.RowIdle;
            }
            RebuildDetail();
            if (detailScroll != null)
            {
                detailScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void SelectTab(DetailTab value)
        {
            tab = value;
            RebuildDetail();
            if (detailScroll != null)
            {
                detailScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void RefreshAll()
        {
            seenVersion = ExperimentRules.Version;
            foreach (RowView row in rows)
            {
                RefreshRow(row);
            }
            ApplyFilter();
            RefreshBottomBar();
            RebuildDetail();
        }

        /// <summary>Saves an edited rule of the selected experiment and redraws.</summary>
        private void Commit(ExperimentRule rule)
        {
            if (selected == null)
            {
                return;
            }
            if (rule.Time == TimeMode.Fixed && rule.FixedTime <= 0)
            {
                rule.Time = TimeMode.Instant;
            }
            ExperimentRules.SetRule(selected.Id, rule);
            RefreshAll();
        }

        private void RebuildDetail()
        {
            if (detailContent == null)
            {
                return;
            }

            building = true;
            pendingRebuild = false;
            inputs.RemoveAll(f => f != searchField);
            detailDropdowns.Clear();
            for (int i = detailContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = detailContent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            for (int i = 0; i < tabButtons.Count; i++)
            {
                bool on = (int)tab == i;
                tabLabels[i].color = on ? Ui.Heading : Color.white;
                tabLabels[i].fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
            }

            if (selected == null)
            {
                detailTitle.text = "";
                detailSubtitle.text = "";
            }
            else
            {
                detailTitle.text = selected.Title;
                detailSubtitle.text = selected.Id + "  ·  " + selected.Mod;
                switch (tab)
                {
                    case DetailTab.Info:
                        BuildInfoTab();
                        break;
                    case DetailTab.Parts:
                        BuildPartsTab();
                        break;
                    case DetailTab.Simulation:
                        BuildSimulationTab();
                        break;
                    default:
                        BuildRulesTab();
                        break;
                }
            }

            building = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailContent);
        }

        // ------------------------------------------------------------------
        // Rules tab
        // ------------------------------------------------------------------
        private void BuildRulesTab()
        {
            Transform c = detailContent;
            BuildGlobalWarning(c);

            if (!selected.Handled)
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_NotHandled"), -1f, Ui.Warn);
                return;
            }

            string id = selected.Id;
            ExperimentRule rule = ExperimentRules.GetRule(id);
            ExperimentRule def = ExperimentRules.GetDefault(id);
            TimeForScienceSettings settings = HighLogic.CurrentGame?.Parameters.CustomParams<TimeForScienceSettings>();

            // Time
            Heading(c, "#LOC_T4S_SecTime");
            GameObject modes = Ui.Row(c, "Modes", 24f, 4f);
            ModeButton(modes.transform, "#LOC_T4S_TimeNormal", TimeMode.Normal, rule);
            ModeButton(modes.transform, "#LOC_T4S_TimeMultiplier", TimeMode.Multiplier, rule);
            ModeButton(modes.transform, "#LOC_T4S_TimeFixed", TimeMode.Fixed, rule);
            ModeButton(modes.transform, "#LOC_T4S_TimeInstant", TimeMode.Instant, rule);
            Ui.Label(modes.transform, "", -1f, 22f);

            if (rule.Time == TimeMode.Multiplier)
            {
                BuildMultiplierRow(c, rule);
            }
            else if (rule.Time == TimeMode.Fixed)
            {
                BuildFixedRows(c, rule);
            }

            bool timeChanged = rule.Time != def.Time
                || (rule.Time == TimeMode.Multiplier && rule.Multiplier != def.Multiplier)
                || (rule.Time == TimeMode.Fixed && (rule.FixedTime != def.FixedTime || rule.FixedMode != def.FixedMode));
            SourceLine(c, timeChanged, TimeLabel(def));

            // Electric charge
            Heading(c, "#LOC_T4S_SecEC");
            GameObject ecRow = Ui.Row(c, "EC", 24f, 8f);
            Toggle ec = Ui.Toggle(ecRow.transform, Localizer.Format("#LOC_T4S_DrawsEC"), rule.DrawsEC, 260f, 22f, on =>
            {
                if (building)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(id).Clone();
                r.DrawsEC = on;
                Commit(r);
            });
            Ui.SetInteractable(ec, !rule.IsInstant);
            SourceLabel(ecRow.transform, rule.DrawsEC != def.DrawsEC, YesNo(def.DrawsEC, false));
            if (settings != null && !settings.EnableECConsumption)
            {
                Note(c, "#LOC_T4S_ECOffInSave");
            }

            // Banked progress
            Heading(c, "#LOC_T4S_SecBank");
            GameObject bankRow = Ui.Row(c, "Bank", 24f, 8f);
            Toggle bank = Ui.Toggle(bankRow.transform, Localizer.Format("#LOC_T4S_Banks"), rule.Banks, 260f, 22f, on =>
            {
                if (building)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(id).Clone();
                r.Banks = on;
                Commit(r);
            });
            Ui.SetInteractable(bank, !rule.IsInstant);
            SourceLabel(bankRow.transform, rule.Banks != def.Banks, YesNo(def.Banks, false));
            if (settings != null && !settings.EnableBankedProgress)
            {
                Note(c, "#LOC_T4S_BankOffInSave");
            }

            // Reset
            Spacer(c, 6f);
            GameObject resetRow = Ui.Row(c, "Reset", 26f, 8f);
            Button reset = Ui.Button(resetRow.transform, Localizer.Format("#LOC_T4S_ResetOne"), 150f, 24f, () =>
            {
                if (selected != null)
                {
                    Commit(ExperimentRules.GetDefault(selected.Id));
                }
            }, out _);
            Ui.SetInteractable(reset, ExperimentRules.IsCustomised(id));
            Ui.Para(c, Localizer.Format("#LOC_T4S_ResetOneNote"), SmallFont, Ui.Dim);
        }

        private void BuildGlobalWarning(Transform c)
        {
            GameObject box = Ui.Column(c, "GlobalWarning", 0f, new RectOffset(8, 8, 4, 4));
            Image img = box.AddComponent<Image>();
            img.raycastTarget = false;
            TextMeshProUGUI t = Ui.Para(box.transform, Localizer.Format("#LOC_T4S_GlobalWarning"), 13f, Ui.Dim);
            if (editor)
            {
                // In the editor a player could take the rules for this vessel's only.
                img.color = Ui.Warn;
                t.color = new Color(0.1f, 0.07f, 0f);
                t.fontStyle = FontStyles.Bold;
            }
            else
            {
                img.color = new Color(1f, 1f, 1f, 0.04f);
            }
        }

        private void ModeButton(Transform parent, string key, TimeMode mode, ExperimentRule rule)
        {
            Ui.Button(parent, Localizer.Format(key), 96f, 22f, () =>
            {
                if (selected == null)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(selected.Id).Clone();
                if (r.Time == mode)
                {
                    return;
                }
                r.Time = mode;
                if (mode == TimeMode.Multiplier && r.Multiplier == 1f)
                {
                    r.Multiplier = 2f;
                }
                if (mode == TimeMode.Fixed && r.FixedTime <= 0)
                {
                    r.FixedTime = 3600;
                    unitIndex = BestUnit(r.FixedTime);
                }
                Commit(r);
            }, out TextMeshProUGUI label);
            if (rule.Time == mode && label != null)
            {
                label.color = Ui.Heading;
                label.fontStyle = FontStyles.Bold;
            }
        }

        private void BuildMultiplierRow(Transform c, ExperimentRule rule)
        {
            GameObject row = Ui.Row(c, "Multiplier", 26f, 8f);
            Ui.Label(row.transform, Localizer.Format("#LOC_T4S_MultiplierLabel"), 90f, 22f);
            TMP_InputField field = Ui.Input(row.transform, FormatNumber(rule.Multiplier), 80f, 24f);
            field.onEndEdit.AddListener(text =>
            {
                if (building || selected == null)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(selected.Id).Clone();
                double value;
                if (TryParse(text, out value))
                {
                    r.Multiplier = (float)Math.Min(Math.Max(value, ExperimentRule.MinMultiplier), ExperimentRule.MaxMultiplier);
                    Commit(r);
                }
                else
                {
                    RebuildDetail();
                }
            });
            inputs.Add(field);
            TextMeshProUGUI hint = Ui.Label(row.transform, Localizer.Format("#LOC_T4S_MultiplierHint"), -1f, 22f);
            hint.fontSize = SmallFont;
            hint.color = Ui.Dim;
        }

        private static readonly string[] UnitKeys = { "#LOC_T4S_UnitSeconds", "#LOC_T4S_UnitMinutes", "#LOC_T4S_UnitHours", "#LOC_T4S_UnitDays" };

        private static double UnitSeconds(int index)
        {
            switch (index)
            {
                case 1: return 60;
                case 2: return 3600;
                case 3: return KSPUtil.dateTimeFormatter.Day;
                default: return 1;
            }
        }

        /// <summary>The largest unit that the time fills at least once.</summary>
        private static int BestUnit(double seconds)
        {
            for (int i = UnitKeys.Length - 1; i > 0; i--)
            {
                if (seconds >= UnitSeconds(i))
                {
                    return i;
                }
            }
            return 0;
        }

        private void BuildFixedRows(Transform c, ExperimentRule rule)
        {
            GameObject row = Ui.Row(c, "Duration", 26f, 8f);
            Ui.Label(row.transform, Localizer.Format("#LOC_T4S_DurationLabel"), 90f, 22f);
            TMP_InputField field = Ui.Input(row.transform, FormatNumber(rule.FixedTime / UnitSeconds(unitIndex)), 80f, 24f);
            field.onEndEdit.AddListener(text =>
            {
                if (building || selected == null)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(selected.Id).Clone();
                double value;
                if (TryParse(text, out value))
                {
                    r.FixedTime = Math.Min(Math.Max(value * UnitSeconds(unitIndex), 0), ExperimentRule.MaxFixedTime);
                    Commit(r);
                }
                else
                {
                    RebuildDetail();
                }
            });
            inputs.Add(field);
            TMP_Dropdown unit = Ui.Dropdown(row.transform, 110f, 24f, UnitKeys.Length, out TextMeshProUGUI unitCaption);
            var unitOptions = new List<string>();
            foreach (string key in UnitKeys)
            {
                unitOptions.Add(Localizer.Format(key));
            }
            unit.AddOptions(unitOptions);
            unit.value = unitIndex;
            unitCaption.text = unitOptions[unitIndex];
            unit.onValueChanged.AddListener(v =>
            {
                if (building)
                {
                    return;
                }
                unitIndex = v;
                pendingRebuild = true;
            });
            detailDropdowns.Add(unit);
            TextMeshProUGUI total = Ui.Label(row.transform, "= " + KSPUtil.PrintTime(rule.FixedTime, 3, false), -1f, 22f);
            total.color = Ui.Dim;

            ToggleGroup group = row.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;
            FixedModeOption(c, group, rule, FixedTimeMode.Scaled, "#LOC_T4S_FixedScaled", "#LOC_T4S_FixedScaledNote");
            FixedModeOption(c, group, rule, FixedTimeMode.Constant, "#LOC_T4S_FixedConstant", "#LOC_T4S_FixedConstantNote");
            FixedModeOption(c, group, rule, FixedTimeMode.Always, "#LOC_T4S_FixedAlways", "#LOC_T4S_FixedAlwaysNote");
        }

        private void FixedModeOption(Transform c, ToggleGroup group, ExperimentRule rule, FixedTimeMode mode, string key, string noteKey)
        {
            Toggle t = Ui.Toggle(c, Localizer.Format(key), rule.FixedMode == mode, -1f, 22f, on =>
            {
                if (building || !on || selected == null)
                {
                    return;
                }
                ExperimentRule r = ExperimentRules.GetRule(selected.Id).Clone();
                if (r.FixedMode != mode)
                {
                    r.FixedMode = mode;
                    Commit(r);
                }
            });
            t.group = group;
            TextMeshProUGUI note = Ui.Para(c, Localizer.Format(noteKey), SmallFont, Ui.Dim);
            note.margin = new Vector4(26f, 0f, 0f, 2f);
        }

        private static bool TryParse(string text, out double value)
        {
            return double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        // ------------------------------------------------------------------
        // Info tab
        // ------------------------------------------------------------------
        private static string SituationList(uint mask)
        {
            var names = new List<string>();
            foreach (ExperimentSituations s in Simulation.Situations)
            {
                if ((mask & (uint)s) != 0)
                {
                    names.Add(Localizer.Format("#LOC_T4S_Sit_" + s));
                }
            }
            return names.Count > 0 ? string.Join(", ", names.ToArray()) : null;
        }

        private void BuildInfoTab()
        {
            Transform c = detailContent;
            ScienceExperiment exp = selected.Experiment;
            Heading(c, "#LOC_T4S_SecDefinition");

            KeyValue(c, "#LOC_T4S_InfoId", selected.Id);
            KeyValue(c, "#LOC_T4S_InfoDefinedBy", selected.DefinitionFile != null
                ? selected.Mod + "  <color=" + Ui.Hex(Ui.Dim) + ">(" + selected.DefinitionFile + ")</color>"
                : selected.Mod + "  <color=" + Ui.Hex(Ui.Dim) + ">(" + Localizer.Format("#LOC_T4S_InfoBuiltIn") + ")</color>");
            KeyValue(c, "#LOC_T4S_InfoBaseValue", FormatNumber(exp.baseValue));
            KeyValue(c, "#LOC_T4S_InfoCap", FormatNumber(exp.scienceCap));
            KeyValue(c, "#LOC_T4S_InfoDataScale", FormatNumber(exp.dataScale));
            KeyValue(c, "#LOC_T4S_InfoSituations", SituationList(exp.situationMask) ?? "-");
            KeyValue(c, "#LOC_T4S_InfoBiome", SituationList(exp.biomeMask & exp.situationMask) ?? Localizer.Format("#LOC_T4S_BiomeNever"));
            KeyValue(c, "#LOC_T4S_InfoAtmosphere", Localizer.Format(exp.requireAtmosphere ? "#LOC_T4S_AtmRequired"
                : exp.requireNoAtmosphere ? "#LOC_T4S_AtmForbidden" : "#LOC_T4S_AtmAny"));

            ExperimentRule def = ExperimentRules.GetDefault(selected.Id);
            string defText = TimeLabel(def);
            if (!def.IsInstant && !def.DrawsEC)
            {
                defText += ", " + Localizer.Format("#LOC_T4S_DefaultNoEC");
            }
            if (!def.IsInstant && !def.Banks)
            {
                defText += ", " + Localizer.Format("#LOC_T4S_DefaultNoBank");
            }
            string source = ExperimentRules.GetDefaultSource(selected.Id);
            defText += "  <color=" + Ui.Hex(Ui.Dim) + ">(" + (source ?? Localizer.Format("#LOC_T4S_InfoNoDefaultNode")) + ")</color>";
            KeyValue(c, "#LOC_T4S_InfoDefaultRule", defText);

            KeyValue(c, "#LOC_T4S_InfoTimed", selected.Handled
                ? "<color=" + Ui.Hex(Ui.Good) + ">" + Localizer.Format("#LOC_T4S_TimedYes") + "</color>"
                : "<color=" + Ui.Hex(Ui.Warn) + ">" + Localizer.Format("#LOC_T4S_TimedNo") + "</color>");
        }

        private static void KeyValue(Transform c, string key, string value)
        {
            GameObject row = Ui.Row(c, "KV", -1f, 8f);
            HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.UpperLeft;
            h.childForceExpandHeight = false;
            TextMeshProUGUI k = Ui.Label(row.transform, Localizer.Format(key), 160f, 20f);
            k.color = Ui.Dim;
            k.fontSize = 13f;
            TextMeshProUGUI v = Ui.Para(row.transform, value, 13f, Color.white);
            v.GetComponent<LayoutElement>().minHeight = 20f;
            v.alignment = TextAlignmentOptions.MidlineLeft;
        }

        // ------------------------------------------------------------------
        // Parts tab
        // ------------------------------------------------------------------
        private void BuildPartsTab()
        {
            Transform c = detailContent;
            Heading(c, "#LOC_T4S_SecParts");

            if (selected.Parts.Count == 0)
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_PartsNone"), -1f, Ui.Dim);
                return;
            }

            bool career = HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;
            GameObject header = Ui.Row(c, "PartsHeader", 18f, 6f);
            PartCell(header.transform, Localizer.Format("#LOC_T4S_ColPart"), -1f, Ui.Dim, SmallFont);
            PartCell(header.transform, Localizer.Format("#LOC_T4S_ColModule"), 170f, Ui.Dim, SmallFont);
            if (career)
            {
                PartCell(header.transform, Localizer.Format("#LOC_T4S_ColUnlocked"), 70f, Ui.Dim, SmallFont);
            }

            foreach (ExperimentPart part in selected.Parts)
            {
                GameObject row = Ui.Row(c, "Part", 20f, 6f);
                Color color = part.Supported ? Color.white : Ui.Dim;
                PartCell(row.transform, part.Title, -1f, color, 13f);
                PartCell(row.transform, part.Module, 170f, part.Supported ? Color.white : Ui.Warn, 13f);
                if (career)
                {
                    bool unlocked = string.IsNullOrEmpty(part.Part.TechRequired) || ResearchAndDevelopment.PartModelPurchased(part.Part);
                    PartCell(row.transform, YesNo(unlocked, false), 70f, unlocked ? Ui.Good : Ui.Dim, 13f);
                }
            }

            if (!career)
            {
                Spacer(c, 4f);
                Ui.Para(c, Localizer.Format("#LOC_T4S_PartsUnlockedNote"), SmallFont, Ui.Dim);
            }
        }

        private static void PartCell(Transform parent, string text, float width, Color color, float size)
        {
            TextMeshProUGUI t = Ui.Label(parent, text, width, 20f);
            t.color = color;
            t.fontSize = size;
        }

        // ------------------------------------------------------------------
        // Simulation tab
        // ------------------------------------------------------------------
        private void BuildSimulationTab()
        {
            Transform c = detailContent;
            if (!selected.Handled)
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_NotHandled"), -1f, Ui.Warn);
                return;
            }

            ScienceExperiment exp = selected.Experiment;
            List<SimBody> bodies = Simulation.Bodies();
            Simulation.Normalize(exp, bodies);
            if (Simulation.Body == null)
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_SimNoBodies"), -1f, Ui.Dim);
                return;
            }

            Heading(c, "#LOC_T4S_SecLocation");
            BuildBodyRow(c, bodies);
            BuildSituationRow(c, exp);
            BuildBiomeRow(c, exp);
            BuildRunChoice(c);

            Spacer(c, 4f);
            BuildSimResult(c);
        }

        private GameObject LocationRow(Transform c, string key, float height)
        {
            GameObject row = Ui.Row(c, "Loc", height, 8f);
            HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.UpperLeft;
            h.childForceExpandHeight = false;
            TextMeshProUGUI label = Ui.Label(row.transform, key != null ? Localizer.Format(key) : "", LabelColumn, 22f);
            label.color = Ui.Dim;
            return row;
        }

        private void BuildBodyRow(Transform c, List<SimBody> bodies)
        {
            GameObject row = LocationRow(c, "#LOC_T4S_SimBody", 24f);
            TMP_Dropdown menu = Ui.Dropdown(row.transform, 230f, 22f, MenuRows, out TextMeshProUGUI caption);
            var options = new List<string>();
            int current = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                SimBody b = bodies[i];
                // Pixels: this TMP version reads "em" as the width of one space.
                string indent = b.Depth > 0 ? "<space=" + (b.Depth * 14).ToString(CultureInfo.InvariantCulture) + ">" : "";
                options.Add(indent + b.Name);
                if (b.Body == Simulation.Body && b.Ksc == Simulation.Ksc)
                {
                    current = i;
                    caption.text = b.Name;
                }
            }
            menu.AddOptions(options);
            menu.value = current;
            menu.onValueChanged.AddListener(v =>
            {
                if (building || v < 0 || v >= bodies.Count)
                {
                    return;
                }
                Simulation.Body = bodies[v].Body;
                Simulation.Ksc = bodies[v].Ksc;
                pendingRebuild = true;
            });
            detailDropdowns.Add(menu);
        }

        private void BuildSituationRow(Transform c, ScienceExperiment exp)
        {
            GameObject row = LocationRow(c, "#LOC_T4S_SimSituation", -1f);
            var gridGo = new GameObject("Situations", typeof(RectTransform));
            gridGo.transform.SetParent(row.transform, false);
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(112f, 22f);
            grid.spacing = new Vector2(4f, 4f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperLeft;
            Ui.Layout(gridGo, -1f, -1f, 1f, 0f);

            bool any = false;
            foreach (ExperimentSituations s in Simulation.Situations)
            {
                ExperimentSituations situation = s;
                bool allowed = Simulation.Allows(exp, Simulation.Body, Simulation.Ksc, situation);
                any |= allowed;
                Button b = Ui.Button(gridGo.transform, Localizer.Format("#LOC_T4S_Sit_" + situation), -1f, -1f, () =>
                {
                    if (building || Simulation.Situation == situation)
                    {
                        return;
                    }
                    Simulation.Situation = situation;
                    pendingRebuild = true;
                }, out TextMeshProUGUI label);
                Ui.SetInteractable(b, allowed);
                if (allowed && situation == Simulation.Situation && label != null)
                {
                    label.color = Ui.Heading;
                    label.fontStyle = FontStyles.Bold;
                }
            }

            if (!any)
            {
                TextMeshProUGUI t = Ui.Para(c, Localizer.Format("#LOC_T4S_SimNotHere", BodyLabel()), SmallFont, Ui.Warn);
                t.margin = new Vector4(LabelColumn + 8f, 0f, 0f, 0f);
            }
        }

        private void BuildBiomeRow(Transform c, ScienceExperiment exp)
        {
            GameObject row = LocationRow(c, "#LOC_T4S_SimBiome", 24f);
            if (!Simulation.Allows(exp, Simulation.Body, Simulation.Ksc, Simulation.Situation))
            {
                Ui.Label(row.transform, "-", -1f, 22f).color = Ui.Dim;
                return;
            }

            List<SimBiome> biomes = Simulation.Biomes(Simulation.Body, Simulation.Ksc);
            if (!Simulation.BiomeMatters(exp) || biomes.Count == 0)
            {
                TextMeshProUGUI t = Ui.Label(row.transform, Localizer.Format(Simulation.BiomeMatters(exp)
                    ? "#LOC_T4S_SimNoBiomes" : "#LOC_T4S_SimBiomeIrrelevant"), -1f, 22f);
                t.color = Ui.Dim;
                return;
            }

            TMP_Dropdown menu = Ui.Dropdown(row.transform, 230f, 22f, MenuRows, out TextMeshProUGUI caption);
            var options = new List<string>();
            int current = 0;
            for (int i = 0; i < biomes.Count; i++)
            {
                options.Add(biomes[i].Display);
                if (biomes[i].Tag == Simulation.Biome)
                {
                    current = i;
                }
            }
            menu.AddOptions(options);
            menu.value = current;
            caption.text = options[current];
            menu.onValueChanged.AddListener(v =>
            {
                if (building || v < 0 || v >= biomes.Count)
                {
                    return;
                }
                Simulation.Biome = biomes[v].Tag;
                pendingRebuild = true;
            });
            detailDropdowns.Add(menu);
        }

        private void BuildRunChoice(Transform c)
        {
            GameObject col = Ui.Column(c, "RunChoice", 0f, new RectOffset((int)LabelColumn + 8, 0, 2, 0));
            ToggleGroup group = col.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;
            bool rnd = Simulation.HasRnD;
            bool first = Simulation.FirstRun || !rnd;

            Toggle firstRun = Ui.Toggle(col.transform, Localizer.Format("#LOC_T4S_SimFirstRun"), first, -1f, 22f, on =>
            {
                if (building || !on)
                {
                    return;
                }
                Simulation.FirstRun = true;
                pendingRebuild = true;
            });
            firstRun.group = group;
            Toggle collected = Ui.Toggle(col.transform, Localizer.Format("#LOC_T4S_SimCollected"), !first, -1f, 22f, on =>
            {
                if (building || !on)
                {
                    return;
                }
                Simulation.FirstRun = false;
                pendingRebuild = true;
            });
            collected.group = group;
            Ui.SetInteractable(collected, rnd);
            if (!rnd)
            {
                Ui.Para(col.transform, Localizer.Format("#LOC_T4S_SimCollectedNoRnD"), SmallFont, Ui.Dim).margin = new Vector4(26f, 0f, 0f, 0f);
            }
        }

        private string BodyLabel()
        {
            return Simulation.Ksc
                ? Localizer.Format("#LOC_T4S_SimKscBody", Simulation.BodyName(Simulation.Body))
                : Simulation.BodyName(Simulation.Body);
        }

        private void BuildSimResult(Transform c)
        {
            SimResult result = Simulation.Compute(selected);
            if (!result.Possible)
            {
                return;
            }

            ExperimentRule rule = ExperimentRules.GetRule(selected.Id);
            TimeForScienceSettings settings = HighLogic.CurrentGame?.Parameters.CustomParams<TimeForScienceSettings>();
            float gain = HighLogic.CurrentGame != null ? HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier : 1f;
            string dim = "<color=" + Ui.Hex(Ui.Dim) + ">";

            GameObject box = Ui.Column(c, "Result", 2f, new RectOffset(10, 10, 6, 8));
            Ui.Box(box);
            Transform b = box.transform;

            // Science and subject
            string subject = result.SubjectKnown
                ? Localizer.Format("#LOC_T4S_SimSubjectCollected", FormatScience(result.SubjectScience * gain), FormatScience(result.SubjectCap * gain))
                : Localizer.Format("#LOC_T4S_SimSubjectFirst", FormatScience(result.SubjectCap * gain));
            KeyValue(b, "#LOC_T4S_SimScience", "<b>" + FormatScience(result.Science * gain) + "</b>  " + dim + "(" + subject + ")</color>");

            // Duration, big
            TextMeshProUGUI duration = Ui.Label(b, result.Seconds > 0
                ? KSPUtil.PrintTime(result.Seconds, 3, false)
                : Localizer.Format("#LOC_T4S_TimeInstant"), -1f, 30f);
            duration.fontSize = 22f;
            duration.fontStyle = FontStyles.Bold;
            duration.color = Ui.Heading;

            string why = RuleDescription(rule);
            if (rule.IsInstant)
            {
                why += "  ·  " + Localizer.Format("#LOC_T4S_SimInstantRule");
            }
            else if (result.Seconds <= 0)
            {
                why += "  ·  " + Localizer.Format("#LOC_T4S_SimNoScience");
            }
            TextMeshProUGUI whyLabel = Ui.Para(b, Localizer.Format("#LOC_T4S_SimRule", why), SmallFont, Ui.Dim);
            whyLabel.margin = new Vector4(0f, 0f, 0f, 4f);

            // Electric charge
            string ec;
            if (settings == null || !settings.EnableECConsumption)
            {
                ec = dim + Localizer.Format("#LOC_T4S_SimECOff") + "</color>";
            }
            else if (result.ECRate > 0f)
            {
                ec = Localizer.Format("#LOC_T4S_SimECValue",
                    result.ECRate.ToString("0.00", CultureInfo.InvariantCulture),
                    Math.Ceiling(result.ECRate * result.Seconds).ToString("0", CultureInfo.InvariantCulture));
            }
            else
            {
                ec = dim + Localizer.Format("#LOC_T4S_SimECNone") + "</color>";
            }
            KeyValue(b, "#LOC_T4S_SecEC", ec);

            // Banked progress
            KeyValue(b, "#LOC_T4S_SecBank", BankText(rule, settings, result, dim));

            // Notes
            Spacer(c, 2f);
            Ui.Para(c, Localizer.Format("#LOC_T4S_SimNoteStock"), SmallFont, Ui.Dim);
            if (selected.Parts.Exists(p => p.Supported && p.DMagic))
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_SimNoteDMagic"), SmallFont, Ui.Dim);
            }
            if (Simulation.HasRnD && Math.Abs(gain - 1f) > 0.001f)
            {
                Ui.Para(c, Localizer.Format("#LOC_T4S_SimNoteGain", (gain * 100f).ToString("0", CultureInfo.InvariantCulture)), SmallFont, Ui.Dim);
            }
        }

        private string BankText(ExperimentRule rule, TimeForScienceSettings settings, SimResult result, string dim)
        {
            if (settings == null || !settings.EnableBankedProgress)
            {
                return dim + Localizer.Format("#LOC_T4S_SimBankOff") + "</color>";
            }
            if (rule.IsInstant || result.Seconds <= 0)
            {
                return dim + Localizer.Format("#LOC_T4S_SimBankInstant") + "</color>";
            }
            if (!rule.Banks)
            {
                return dim + Localizer.Format("#LOC_T4S_SimBankNoRule") + "</color>";
            }

            int rerun = 0;
            int supported = 0;
            foreach (ExperimentPart part in selected.Parts)
            {
                if (part.Supported)
                {
                    supported++;
                    if (part.Rerunnable)
                    {
                        rerun++;
                    }
                }
            }
            if (rerun == 0)
            {
                return dim + Localizer.Format("#LOC_T4S_SimBankNoRerun") + "</color>";
            }
            return Localizer.Format(rerun < supported ? "#LOC_T4S_SimBankSomeParts" : "#LOC_T4S_SimBankPossible");
        }

        /// <summary>The rule in words: Normal, x20, Fixed 1h, 30m (Scaled), Instant.</summary>
        private static string RuleDescription(ExperimentRule rule)
        {
            if (rule.Time != TimeMode.Fixed || rule.FixedTime <= 0)
            {
                return TimeLabel(rule);
            }
            string mode = Localizer.Format(rule.FixedMode == FixedTimeMode.Always ? "#LOC_T4S_FixedAlways"
                : rule.FixedMode == FixedTimeMode.Constant ? "#LOC_T4S_FixedConstant" : "#LOC_T4S_FixedScaled");
            return TimeLabel(rule) + " (" + mode + ")";
        }

        private static string FormatScience(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------
        // Shared pieces
        // ------------------------------------------------------------------
        private static void Heading(Transform c, string key)
        {
            Spacer(c, 4f);
            TextMeshProUGUI t = Ui.Label(c, Localizer.Format(key), -1f, 20f);
            t.fontSize = 14f;
            t.fontStyle = FontStyles.Bold;
            t.color = Ui.Heading;
        }

        private static void Note(Transform c, string key)
        {
            TextMeshProUGUI t = Ui.Para(c, Localizer.Format(key), SmallFont, Ui.Dim);
            t.margin = new Vector4(26f, 0f, 0f, 0f);
        }

        private static void Spacer(Transform c, float height)
        {
            var go = new GameObject("Spacer", typeof(RectTransform));
            go.transform.SetParent(c, false);
            Ui.Layout(go, -1f, height, 1f, 0f);
        }

        private static void SourceLine(Transform c, bool changed, string defaultText)
        {
            GameObject row = Ui.Row(c, "Source", 18f, 0f);
            SourceLabel(row.transform, changed, defaultText);
        }

        private static void SourceLabel(Transform parent, bool changed, string defaultText)
        {
            TextMeshProUGUI t = Ui.Label(parent, changed
                ? Localizer.Format("#LOC_T4S_SourceChanged", defaultText)
                : Localizer.Format("#LOC_T4S_SourceDefault"), -1f, 18f);
            t.fontSize = SmallFont;
            t.color = changed ? Ui.Heading : Ui.Dim;
        }

        // ------------------------------------------------------------------
        // Bottom bar
        // ------------------------------------------------------------------
        private static readonly string[] PresetKeys =
        {
            "#autoLOC_7000039", "#autoLOC_7000040", "#autoLOC_7000041", "#autoLOC_7000042", "#autoLOC_7000043",
        };

        private void RefreshBottomBar()
        {
            Game game = HighLogic.CurrentGame;
            TimeForScienceSettings settings = game?.Parameters.CustomParams<TimeForScienceSettings>();
            if (settings == null)
            {
                saveSummary.text = "";
            }
            else
            {
                string dim = "<color=" + Ui.Hex(Ui.Dim) + ">";
                string on = Localizer.Format("#LOC_T4S_On");
                string off = Localizer.Format("#LOC_T4S_Off");
                int preset = (int)game.Parameters.preset;
                string text = dim + Localizer.Format("#LOC_T4S_BarSave") + "</color> ";
                if (preset >= 0 && preset < PresetKeys.Length)
                {
                    text += Localizer.Format("#LOC_T4S_BarPreset", Localizer.Format(PresetKeys[preset])) + "  ·  ";
                }
                text += Localizer.Format("#LOC_T4S_BarEC", settings.EnableECConsumption
                    ? Localizer.Format("#LOC_T4S_BarECOn", FormatNumber(settings.ECPerScienceRate))
                    : off);
                text += "  ·  " + Localizer.Format("#LOC_T4S_BarBank", settings.EnableBankedProgress ? on : off);
                if (game.Mode == Game.Modes.SANDBOX)
                {
                    text += "  ·  " + Localizer.Format("#LOC_T4S_BarSandbox", settings.EnableInSandbox ? on : off);
                }
                saveSummary.text = text;
            }

            int changed = 0;
            foreach (ExperimentInfo info in ExperimentCatalog.All)
            {
                if (ExperimentRules.IsCustomised(info.Id))
                {
                    changed++;
                }
            }
            changedCount.text = Localizer.Format("#LOC_T4S_BarChanged", changed);
            Ui.SetInteractable(resetAllButton, changed > 0);
        }

        private void OnResetAllClicked()
        {
            PopupDialog.SpawnPopupDialog(
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new MultiOptionDialog(
                    "TimeForScienceResetAll",
                    Localizer.Format("#LOC_T4S_ResetAllConfirm"),
                    Localizer.Format("#LOC_T4S_ModName"),
                    HighLogic.UISkin,
                    new DialogGUIButton(Localizer.Format("#LOC_T4S_ResetAllButton"), ExperimentRules.ResetAll, true),
                    new DialogGUIButton(Localizer.Format("#autoLOC_174783"), () => { }, true)),
                false,
                HighLogic.UISkin);
        }

        // ------------------------------------------------------------------
        // Helper components
        // ------------------------------------------------------------------
        /// <summary>Row selection. Must also take the press, or the window's BringToFront claims it and the click never fires.</summary>
        private sealed class RowClick : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
        {
            internal ExperimentWindow Window;
            internal ExperimentInfo Info;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (Window != null)
                {
                    Window.transform.SetAsLastSibling();
                }
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (Window != null && eventData.button == PointerEventData.InputButton.Left)
                {
                    Window.Select(Info);
                }
            }
        }

        private sealed class WindowDragger : MonoBehaviour, IBeginDragHandler, IDragHandler
        {
            internal RectTransform Target;
            internal Canvas Canvas;

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (Target != null)
                {
                    Target.SetAsLastSibling();
                }
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (Target == null)
                {
                    return;
                }
                float scale = Canvas != null && Canvas.scaleFactor > 0f ? Canvas.scaleFactor : 1f;
                Target.anchoredPosition += eventData.delta / scale;
            }
        }

        private sealed class BringToFront : MonoBehaviour, IPointerDownHandler
        {
            public void OnPointerDown(PointerEventData eventData)
            {
                transform.SetAsLastSibling();
            }
        }

        /// <summary>Blocks clicks on the scene behind while the pointer is over the window.</summary>
        private sealed class HoverLock : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            internal ExperimentWindow Window;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Window != null)
                {
                    Window.pointerInside = true;
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (Window != null)
                {
                    Window.pointerInside = false;
                }
            }
        }
    }
}
