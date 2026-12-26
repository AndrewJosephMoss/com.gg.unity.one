using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    internal sealed class LoadingPanelController : PanelController<LoadingState>
    {
        private const float SpinnerDegreesPerSecond = 360f;

        private readonly LoadingPanelDefinition definition;

        public LoadingPanelController(LoadingPanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            var spinner = Root.Q("spinner");
            spinner
                ?.schedule.Execute(() =>
                {
                    // Real time, so it keeps turning while the game is paused.
                    float degrees = Time.realtimeSinceStartup * SpinnerDegreesPerSecond % 360f;
                    spinner.style.rotate = new Rotate(Angle.Degrees(degrees));
                })
                .Every(16);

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
