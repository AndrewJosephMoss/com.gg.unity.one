# Changelog

## [3.1.0]

### Added
- Toast, Loading and Prompt panels.
- UXML for every Common panel, and `DefaultPanels.uss` as their default look. Colours can be changed with variables in your theme.
- `SafeArea`, an element that keeps its content clear of notches and the home indicator.
- `PanelKind.Loading`: blocks all input and ignores Back.
- The Panel Showcase sample.

### Changed
- Toasts are singletons, so several of them are shown one after another. They used to overlap.
- `PanelBackInput` no longer needs an action. By default it listens to Escape, which is also Android's Back button, and gamepad B/East.

## [3.0.0]

### Breaking
- `PanelManager.OpenPanelAsync` is gone, and `OpenPanel` no longer takes args or returns the panel. Use `PanelManager.Service` in code.
- `PanelManager.CloseTopPanel` returns nothing, so it can be used in Inspector events. `IPanelService.CloseTopPanel` still says whether the request was handled.
- A Message or Confirm panel opened with the wrong type of args is now closed with an error. It used to ignore them.
- `PanelOpener` no longer reads its manager from the old serialized field name `service`.

### Added
- `PanelController<TArgs, TResult>` and `PanelDefinition<TArgs, TResult>`, with an `OpenAsync` that takes both types from the definition.
- `PanelKind` (Screen, Dialog, Toast, Hud, Custom) on definitions, with an Inspector that only shows the individual settings for Custom. Existing assets load as Custom and behave as before.

### Changed
- Focus handling and the singleton queue moved out of `PanelManagingService` into their own internal classes.

## [2.0.0]

### Breaking
- Requires Unity 6000.5. The manifest said 6000.0, but `PanelRenderer` doesn't exist before 6000.5.
- The Message and Confirm panels moved to the `GG.Unity.UserInterface.Panels.Common` assembly. Namespaces and script GUIDs are unchanged.
- `OpenAsync` and `Panel.Completion` are cancelled when the service is disposed. They used to complete with a default result.
- `OpenAsync` on a singleton that is already open waits its turn. It used to share the open panel's result.
- `Open` returns null, and the panel closes, if its controller throws from `OnOpen`.
- A Confirm panel whose UXML has no `confirm` button is closed with an error.
- `PanelClosed` is only raised for panels that raised `PanelOpened`.

### Added
- `IPanelReloadHandler`, for panels that should survive a UI reload.
- Play Mode tests and a README.

### Fixed
- Modal panels fill the screen and block input without a stylesheet.
- Opening a modal always takes focus away from the UI beneath it.
- The service keeps working after a PanelRenderer reload.
- USS transitions play when a panel opens.
- An answer given just before the token was cancelled is no longer lost.
- `OpenAsync` calls made while the service is being disposed no longer hang.
- Closing a toast no longer moves focus.
- Closing panels no longer pick up disabled styling.
- `PanelBackInput` is skipped when the Input System package isn't installed.
- Removed the log message on every Confirm panel close.
