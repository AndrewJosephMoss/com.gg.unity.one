using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    internal sealed class LoadingPanelController : PanelController<LoadingState>
    {
        private readonly LoadingPanelDefinition definition;

        public LoadingPanelController(LoadingPanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            // A Spinner turns by itself. Your own UXML may use any other element.
            var spinner = Root.Q("spinner");
            if (spinner != null && spinner is not Spinner)
            {
                Spinner.Turn(spinner);
            }

            Refresh();
        }

        protected override void OnOpened()
        {
            if (Args != null)
            {
                Args.Changed += OnChanged;
            }
        }

        protected override void OnClosed()
        {
            if (Args != null)
            {
                Args.Changed -= OnChanged;
            }
        }

        private void OnChanged()
        {
            if (Args.Current == null)
            {
                Dismiss();
            }
            else
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            var work = Args?.Current;
            Root.Q<Label>("message").SetTextOrHide(work?.Message ?? definition.DefaultMessage);

            var bar = Root.Q<ProgressBar>("progress");
            if (bar != null)
            {
                bar.style.display =
                    work?.Progress != null ? DisplayStyle.Flex : DisplayStyle.None;
                bar.value = Mathf.Lerp(bar.lowValue, bar.highValue, work?.Progress ?? 0f);
            }
        }
    }
}
