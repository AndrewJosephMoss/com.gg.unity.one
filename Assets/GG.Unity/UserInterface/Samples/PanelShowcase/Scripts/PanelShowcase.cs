using System;
using GG.Unity.UserInterface.Panels;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>
    /// The only script in the scene that belongs to the sample. It creates the "game" and opens the first
    /// panels. From there on, panels open each other.
    /// </summary>
    public sealed class PanelShowcase : MonoBehaviour
    {
        [SerializeField]
        private PanelManager manager;

        [SerializeField]
        private PanelRenderer panelRenderer;

        [Header("Panels")]
        [SerializeField]
        private HudDefinition hud;

        [SerializeField]
        private HomeDefinition home;

        [SerializeField]
        private ConfirmPanelDefinition quitQuestion;

        private void Start()
        {
            var state = new ShowcaseState();
            manager.Service.Open(hud, state);
            manager.Service.Open(home, new HomeArgs(state, ReloadUi));
        }

        /// <summary>
        /// Called by PanelBackInput's Unhandled Back event, set up in the Inspector. It runs when Back is
        /// pressed and no open panel wants it.
        /// </summary>
        public async void AskToQuit()
        {
            try
            {
                var question = new ConfirmArgs { Title = "Quit?", ConfirmText = "Quit" };
                if (await manager.Service.OpenAsync(quitQuestion, question))
                {
                    Quit();
                }
            }
            catch (OperationCanceledException)
            {
                // The scene unloaded while the question was open.
            }
        }

        /// <summary>
        /// Swapping the source asset makes Unity throw away and rebuild the whole UI, as live reload does when
        /// you save a UXML file in Play Mode.
        /// </summary>
        private void ReloadUi() =>
            panelRenderer.visualTreeAsset =
                panelRenderer.visualTreeAsset == null
                    ? ScriptableObject.CreateInstance<VisualTreeAsset>()
                    : null;

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
