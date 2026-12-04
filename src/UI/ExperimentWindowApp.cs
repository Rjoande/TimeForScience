using KSP.Localization;
using KSP.UI.Screens;
using ToolbarControl_NS;
using UnityEngine;

namespace TimeForScience
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class TimeForScienceToolbarRegistration : MonoBehaviour
    {
        public void Start()
        {
            ToolbarControl.RegisterMod(ExperimentWindowApp.ModId, Localizer.Format("#LOC_T4S_ModName"));
        }
    }

    /// <summary>Toolbar button that opens the experiments window; one instance
    /// per scene, see the two subclasses below.</summary>
    public abstract class ExperimentWindowApp : MonoBehaviour
    {
        internal const string ModId = "TimeForScience_NS";

        private ToolbarControl toolbarControl;
        private ExperimentWindow window;

        public void Start()
        {
            toolbarControl = gameObject.AddComponent<ToolbarControl>();
            toolbarControl.AddToAllToolbars(
                Open, Close,
                ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.VAB | ApplicationLauncher.AppScenes.SPH,
                ModId, "TimeForScienceButton",
                "TimeForScience/Textures/T4S_38",
                "TimeForScience/Textures/T4S_24",
                Localizer.Format("#LOC_T4S_ModName"));
        }

        private void Open()
        {
            if (window == null)
            {
                window = ExperimentWindow.Create(OnCloseClicked);
            }
        }

        private void Close()
        {
            if (window != null)
            {
                window.Close();
                window = null;
            }
        }

        private void OnCloseClicked()
        {
            Close();
            if (toolbarControl != null)
            {
                toolbarControl.SetFalse(false);
            }
        }

        public void OnDestroy()
        {
            Close();
            if (toolbarControl != null)
            {
                toolbarControl.OnDestroy();
                Destroy(toolbarControl);
            }
        }
    }

    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    public class ExperimentWindowAppSpaceCenter : ExperimentWindowApp
    {
    }

    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class ExperimentWindowAppEditor : ExperimentWindowApp
    {
    }
}
