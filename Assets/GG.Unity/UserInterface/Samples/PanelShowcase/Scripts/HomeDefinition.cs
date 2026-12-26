using System;
using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>What the home screen needs from whoever opens it.</summary>
    public sealed class HomeArgs
    {
        public ShowcaseState State { get; }
        public Action ReloadUi { get; }

        public HomeArgs(ShowcaseState state, Action reloadUi)
        {
            State = state;
            ReloadUi = reloadUi;
        }
    }

    /// <summary>
    /// The definition is an asset, so it can hold references to other assets. Here, those are the panels that
    /// the home screen opens.
    /// </summary>
    [CreateAssetMenu(menuName = "GG.Unity/UserInterface/Samples/Home")]
    public sealed class HomeDefinition : PanelDefinition<HomeArgs>
    {
        [Header("Panels opened from here")]
        [SerializeField]
        private MessagePanelDefinition message;

        [SerializeField]
        private ConfirmPanelDefinition confirm;

        [SerializeField]
        private PromptPanelDefinition prompt;

        [SerializeField]
        private ToastPanelDefinition toast;

        [SerializeField]
        private LoadingPanelDefinition loading;

        [SerializeField]
        private DifficultyDefinition difficulty;

        [SerializeField, Tooltip("A plain Panel Definition: no script, only UXML with data binding.")]
        private PanelDefinition about;

        public MessagePanelDefinition Message => message;
        public ConfirmPanelDefinition Confirm => confirm;
        public PromptPanelDefinition Prompt => prompt;
        public ToastPanelDefinition Toast => toast;
        public LoadingPanelDefinition Loading => loading;
        public DifficultyDefinition Difficulty => difficulty;
        public PanelDefinition About => about;

        protected override PanelController<HomeArgs, object> CreatePanelController() =>
            new HomeController(this);
    }
}
