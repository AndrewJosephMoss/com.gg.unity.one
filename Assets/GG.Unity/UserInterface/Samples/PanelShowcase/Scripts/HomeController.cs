using System;
using System.Threading;
using System.Threading.Tasks;
using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>One button for each feature. Each method below is a complete example of using it.</summary>
    public sealed class HomeController : PanelController<HomeArgs>
    {
        private readonly HomeDefinition panels;
        private string status = "Tap a button to try something.";
        private int bindCount;

        public HomeController(HomeDefinition panels) => this.panels = panels;

        protected override void Bind()
        {
            bindCount++;

            OnClick("message", ShowMessage);
            OnClick("confirm", AskQuestion);
            OnClick("queue", AskTwoQuestions);
            OnClick("timeout", AskWithTimeLimit);
            OnClick("prompt", AskForName);
            OnClick("difficulty", ChooseDifficulty);
            OnClick("toasts", ShowToasts);
            OnClick("loading", LoadTwoThings);
            OnClick("about", OpenAbout);
            OnClick("coins", AddCoins);
            OnClick("reload", ReloadUi);
            Root.Q<LoadingButton>("save").OnClickAsync(Save);

            ShowStatus(status);
        }

        // ---- Panels you don't wait for ----

        private Task ShowMessage()
        {
            Service.Open(
                panels.Message,
                new MessageArgs("Close me with OK, or with Back or Escape.", "Hello!")
            );
            return Task.CompletedTask;
        }

        /// <summary>A panel without a controller. Its UXML reads the args through data binding.</summary>
        private Task OpenAbout()
        {
            Service.Open(
                panels.About,
                new AboutPage
                {
                    Title = "About this screen",
                    Body =
                        "This panel has no script. Its UXML is bound to the object that was passed to Open.\n\n"
                        + "It is a Screen, so it covers the home screen and the HUD. The home screen stays open "
                        + "beneath it, and Back returns to it.",
                }
            );
            return Task.CompletedTask;
        }

        /// <summary>Toasts queue up and close by themselves. You can keep using the UI meanwhile.</summary>
        private Task ShowToasts()
        {
            Service.ShowToast(panels.Toast, "Toasts wait their turn");
            Service.ShowToast(panels.Toast, "Tap one to skip it");
            Service.ShowToast(panels.Toast, "This one stays a bit longer", duration: 4f);
            return Task.CompletedTask;
        }

        // ---- Panels that give an answer ----

        /// <summary>bool? tells "no" from "didn't answer". With plain OpenAsync, both are false.</summary>
        private async Task AskQuestion()
        {
            bool? answer = await Service.OpenAsync<bool?>(
                panels.Confirm,
                new ConfirmArgs
                {
                    Title = "Do you like it?",
                    Message = "You can also press Back, or tap outside the card.",
                    ConfirmText = "Yes",
                    CancelText = "No",
                }
            );

            ShowStatus(
                answer switch
                {
                    true => "You said yes.",
                    false => "You said no.",
                    null => "You didn't answer.",
                }
            );
        }

        /// <summary>Both calls use the same definition, so the second waits, and each gets its own answer.</summary>
        private async Task AskTwoQuestions()
        {
            var first = Service.OpenAsync(panels.Confirm, new ConfirmArgs { Title = "Question 1" });
            var second = Service.OpenAsync(panels.Confirm, new ConfirmArgs { Title = "Question 2" });

            bool[] answers = await Task.WhenAll(first, second);
            ShowStatus($"Question 1: {YesNo(answers[0])}. Question 2: {YesNo(answers[1])}.");
        }

        /// <summary>Cancelling the token closes the panel, and OpenAsync throws.</summary>
        private async Task AskWithTimeLimit()
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            try
            {
                bool accepted = await Service.OpenAsync(
                    panels.Confirm,
                    new ConfirmArgs { Title = "Quick!", Message = "This closes in 3 seconds." },
                    limit.Token
                );
                ShowStatus(accepted ? "Just in time." : "You turned it down.");
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                ShowStatus("Too slow.");
            }
        }

        private async Task AskForName()
        {
            string playerName = await Service.OpenAsync(
                panels.Prompt,
                new PromptArgs
                {
                    Title = "What's your name?",
                    Value = Args.State.PlayerName,
                    Placeholder = "Name",
                    MaxLength = 16,
                    Validate = text =>
                        text.Trim().Length < 3 ? "Use at least 3 characters." : null,
                }
            );

            if (playerName != null) // null: cancelled
            {
                Args.State.Rename(playerName.Trim());
                ShowStatus($"Hello, {Args.State.PlayerName}!");
            }
        }

        /// <summary>The sample's own panel. It takes a Difficulty and returns a Difficulty.</summary>
        private async Task ChooseDifficulty()
        {
            Difficulty? choice = await Service.OpenAsync(
                panels.Difficulty,
                Args.State.Difficulty
            );

            if (choice is Difficulty difficulty)
            {
                Args.State.SetDifficulty(difficulty);
                ShowStatus($"Difficulty set to {difficulty}.");
            }
        }

        // ---- Loading ----

        /// <summary>The loading panel stays until both are done, whichever finishes last.</summary>
        private async Task LoadTwoThings()
        {
            await Task.WhenAll(Load("Downloading level…", 20), Load("Unpacking textures…", 35));
            ShowStatus("Both are loaded.");
        }

        private async Task Load(string message, int steps)
        {
            using var loading = Service.ShowLoading(panels.Loading, message);
            for (int i = 0; i <= steps; i++)
            {
                loading.Report((float)i / steps);
                await Task.Delay(100);
            }
        }

        /// <summary>
        /// Only the button shows that it's busy, and the player can carry on meanwhile. LoadingButton takes
        /// care of the spinner, extra presses and errors, so it doesn't need Run below.
        /// </summary>
        private async Task Save()
        {
            await Task.Delay(2000);
            Service.ShowToast(panels.Toast, "Saved");
        }

        // ---- Game state and reloads ----

        /// <summary>This only changes the game. The HUD hears about it and updates itself.</summary>
        private Task AddCoins()
        {
            Args.State.AddCoins(10);
            return Task.CompletedTask;
        }

        /// <summary>Every element is rebuilt. This controller lives on, and Bind runs again.</summary>
        private Task ReloadUi()
        {
            status = $"The UI was rebuilt. Bind has now run {bindCount + 1} times.";
            Args.ReloadUi();
            return Task.CompletedTask;
        }

        // ---- Helpers ----

        private void ShowStatus(string text)
        {
            status = text; // kept, so that Bind can show it again after a reload
            Root.Q<Label>("status").text = text;
        }

        private void OnClick(string buttonName, Func<Task> action) =>
            Root.Q<Button>(buttonName).clicked += () => Run(action);

        private static async void Run(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (OperationCanceledException)
            {
                // The scene unloaded while a panel was open. There is nothing left to update.
            }
        }

        private static string YesNo(bool answer) => answer ? "yes" : "no";
    }
}
