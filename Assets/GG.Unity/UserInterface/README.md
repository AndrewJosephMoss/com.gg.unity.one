# GG Unity UserInterface

Opens UI Toolkit panels (screens, popups, toasts) in layers, and handles modality, focus, Back and results.

Requires Unity 6.5 (6000.5) or newer, because it uses `PanelRenderer`. Use 6000.5.4f1 or later if you can: before that, a `PanelRenderer` that is disabled and enabled again may not report its UI as ready, which would leave panels detached. The Input System package is optional and only needed for `PanelBackInput`.

## Assemblies

| Assembly | Contents |
| --- | --- |
| `GG.Unity.UserInterface.Panels` | The framework: `PanelManager`, `IPanelService`, `PanelDefinition`, `PanelController` |
| `GG.Unity.UserInterface.Panels.Common` | Ready-made Message, Confirm, Prompt, Toast and Loading panels, and the elements `LoadingButton`, `Spinner` and `SafeArea` |

If your code is in its own assembly definition and uses `MessageArgs` or `ConfirmArgs`, reference both.

## Opening a panel

Everything goes through `PanelManager.Service`:

```csharp
IPanelService panels = panelManager.Service;

panels.Open(inventoryDefinition);

try
{
    // The args and result types come from the definition, so mistakes don't compile.
    bool delete = await panels.OpenAsync(confirmDefinition, new ConfirmArgs { Title = "Delete save?" });
}
catch (OperationCanceledException)
{
    // The scene unloaded, or the token was cancelled, before the player answered.
}
```

- `OpenAsync` returns the default value if the player dismisses the panel. To tell that apart from an answer, use a nullable type: `OpenAsync<bool?>(confirmDefinition, args)` returns `null`.
- If the panel is a singleton that is already open, `OpenAsync` waits for it to close and then opens its own. `Open` brings the open one to front and ignores the new args.
- `Open` doesn't check args at compile time. Wrong ones are logged as an error and the panel isn't opened.

For buttons set up in the Inspector, use `PanelOpener`, or the `OpenPanel`, `CloseTopPanel` and `CloseAllPanels` methods on `PanelManager`.

## Making a panel

A panel is a definition (an asset with its settings) and a controller (its behaviour):

```csharp
[CreateAssetMenu(menuName = "My Game/Rename Panel")]
public class RenamePanelDefinition : PanelDefinition<RenameArgs, string>
{
    protected override PanelController<RenameArgs, string> CreatePanelController() =>
        new RenamePanelController();
}

public class RenamePanelController : PanelController<RenameArgs, string>
{
    protected override void Bind()
    {
        var input = Root.Q<TextField>("name");
        input.value = Args.CurrentName;
        Root.Q<Button>("ok").clicked += () => Close(input.value);
        Root.Q<Button>("cancel").clicked += () => Dismiss();
    }
}
```

- `Bind` runs when the panel opens and again if the UI reloads, always on fresh elements.
- Override `OnOpened` and `OnClosed` to subscribe to game events and unsubscribe again. Each runs once.
- Use `PanelDefinition<TArgs>` and `PanelController<TArgs>` for a panel that doesn't return anything.
- A panel with no behaviour needs only a `PanelDefinition` asset. Args passed to `Open` become its data source.

## Panel kinds

| Kind | Layer | Blocks input | Closes on Back | Takes focus |
| --- | --- | --- | --- | --- |
| Screen | Window | Yes | Yes | Yes |
| Dialog | Popup | Yes | Yes | Yes |
| Toast | Overlay | No | No | No |
| Hud | Hud | No | No | No |
| Loading | Overlay | Yes | No | No |
| Custom | You choose | You choose | You choose | You choose |

Apart from Custom, where you can choose this too, only one panel of each definition is open at a time.

Switching a definition to Custom starts from the settings of the kind it had. For example, for a dialog that Back can't close, choose Dialog, then Custom, and turn off Close On Back.

## Common panels

Each one needs a definition asset (**Create > GG.Unity > UserInterface > Panel Definitions**) with the matching UXML from `Runtime/Panels.Common`. For the default look, assign `Runtime/Panels.Common/Styles/DefaultPanels.uss` to the PanelManager's Style Sheet field.

```csharp
panels.Open(messageDefinition, new MessageArgs("Your progress is safe.", "Saved"));

bool quit = await panels.OpenAsync(confirmDefinition, new ConfirmArgs { Title = "Quit?" });

// null if the player cancelled
string name = await panels.OpenAsync(promptDefinition, new PromptArgs { Title = "Your name?", MaxLength = 16 });

// Doesn't wait. Several toasts are shown one after another.
panels.ShowToast(toastDefinition, "Saved");

// Stays until it's disposed. Overlapping work shares one panel, which closes when the last one is done.
using (var loading = panels.ShowLoading(loadingDefinition, "Saving…"))
{
    loading.Report(0.5f);
}
```

You can replace the UXML with your own. The controllers look for these names:

| Panel | Required | Optional |
| --- | --- | --- |
| Message | none | `Label` named `title`, `body` |
| Confirm | `Button` named `confirm` | `Button` named `cancel`; `Label` named `title`, `body` |
| Prompt | `TextField` named `input`; `Button` named `confirm` | `Button` named `cancel`; `Label` named `title`, `body`, `error` |
| Toast | `Label` named `message` | Any element named `toast` (tap it to close) |
| Loading | none | `Label` named `message`; `ProgressBar` named `progress`; a `Spinner`, or any other element, named `spinner` (it's rotated) |

### Loading button

`LoadingButton` is a `Button` for something that takes a while. Add it in UXML or the UI Builder, then:

```csharp
Root.Q<LoadingButton>("save").OnClickAsync(SaveGame);
```

Until `SaveGame` is done, the button shows a spinner instead of its text, keeps its size and ignores presses. If the work isn't a `Task`, use `clicked` and set `IsLoading` yourself. For work that should block the whole screen, use `ShowLoading` instead.

`Spinner` is also an element of its own. Its look comes from `DefaultPanels.uss`.

To change the colours, set the variables listed at the top of `DefaultPanels.uss` under `:root` in your theme.

## Phones

- In Panel Settings, use **Scale With Screen Size**, a reference resolution of 1080 x 1920 and a match of 0 (width). The default styles are sized for that.
- Put content in a `SafeArea` element to keep it clear of notches and the home indicator. Put backgrounds outside it, so they still reach the screen's edge.
- Add `PanelBackInput` to the PanelManager's GameObject to handle Android's Back button. Its Unhandled Back event runs when no panel wants it.

## Classes

Classes you can use in any panel's UXML: `panel-close` on a `Button` closes the panel, and `panel-initial-focus` marks the element to focus first.

Classes the framework sets on the host element, for your USS: `panel-host`, `panel-host--modal`, and `panel-host--visible`, which is added once the panel has been laid out and removed when it closes.

## UI reloads

Unity discards the whole element tree when the PanelRenderer's source asset or panel settings change, or its UXML is live-reloaded. Open panels are then rebuilt, and `Bind` runs again. `Root` is replaced, so don't store it or its children outside `Bind`.

If you implement `IPanelController` directly, also implement `IPanelReloadHandler`. Otherwise the panel is closed and anything awaiting it is cancelled.

## Sample

**Panel Showcase** has a button for each feature. Import it from the Package Manager. If the package lives in your `Assets` folder, copy `Samples~/PanelShowcase` to a folder in `Assets` instead, because Unity ignores folders that end in `~`. Then open `PanelShowcase.unity` and set the Game view to a portrait resolution.

`HomeController.cs` has a short example for each button.

## Tests

Run them from **Window > General > Test Runner**, in both the PlayMode and EditMode tabs. If the package isn't embedded in your project's `Packages` folder, add `"testables": ["com.golderagames.userinterface"]` to `Packages/manifest.json` first.
