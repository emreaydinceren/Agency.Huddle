# Testing Blazor components with bUnit

## Contents

- Setting up a test
- Clicking without racing a re-render
- Finding elements and asserting text
- Reading component state
- Writing a red for a component that doesn't exist yet
- Avoiding Razor authoring traps

How to test Razor components in the feature test project for the component's feature (see *Where a test goes* in `agents/Testing.md`) with bUnit 2.13.3 and MudBlazor 9.12, and
the Razor authoring traps those tests keep catching. Read it before writing a component or its
tests. General test practice is in [Testing.md](Testing.md); per-component MudBlazor facts (which
parameter exists, how a component renders) are in
[MudBlazorImplementation.md](MudBlazorImplementation.md) → *Facts already checked* — check
there before guessing an API.

Distilled from the Tasks delivery (September 2026), which added ~40 component test classes.

Start from the shared bUnit helpers in `tests/Huddle.Tests.Common/Ui`: `UiTestHost.Create` and its `With*`
extensions, `ServicePresets.CopyFrom`, `RenderWithPopovers<T>`, `RenderedComponentExtensions` and
`DialogExtensions`. The catalogue, with the cases where a private copy stayed, is in
[Testing.md](Testing.md) under *Shared helpers*.

## Setting up a test

```csharp
/// <summary>Clicking a card's open button raises OnOpen once (modelled on TaskCardTests).</summary>
[Fact]
public async Task OpenButtonClick_RaisesOnOpen()
{
    TaskItem task = TestTasks.Make(id: "PLAT-0001", title: "T");
    int openCount = 0;
    using TempDataDir dir = new();
    await using MudBunitContext ctx = new();
    ctx.Services.AddSingleton<TimeProvider>(new ManualTimeProvider());
    ctx.Services.AddSingleton(new AvatarStore(dir.Options(), NullLogger<AvatarStore>.Instance));

    IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(builder =>
    {
        builder.OpenComponent<TaskCard>(0);
        builder.AddAttribute(1, nameof(TaskCard.Task), task);
        builder.AddAttribute(2, nameof(TaskCard.Fields), Array.Empty<string>());
        builder.AddAttribute(3, nameof(TaskCard.OnOpen), EventCallback.Factory.Create(this, () => openCount++));
        builder.CloseComponent();
    });

    await cut.InvokeAsync(() => cut.Find("div.task-card > button.task-card-open").ClickAsync());

    Assert.Equal(1, openCount);
}
```

For a component that needs the whole Tasks stack (stores, services, presence), register it with
`TaskToolHarness.AddTo(ctx.Services)` instead of adding services one by one.

- **Dispose `MudBunitContext` with `await using`.** Its services are `IAsyncDisposable` only.
- **The test owns what it builds, not the context.** `ctx.Services.AddSingleton(_ => harness)` does not
  hand `harness` to the container: the container disposes only what it built, and it builds this only
  if something resolves it. Nothing did in `ArchivedPageTests` and `NeedsYouComponentTests`, so every
  test leaked its data folder. Declare a `TaskToolHarness` or `TempDataDir` with `using`, or as a field
  of an `IDisposable` test class. Let the container own only what its factory itself creates, as
  `AddPersonaStore()` does.
- **Write `Xunit.TestContext.Current`.** With `using Bunit;` in scope, a bare `TestContext`
  resolves to bUnit's obsolete type (`CS0117`/`CS0618`).
- **Use `RenderWithPopovers`** for anything that opens a menu, select, popover or dialog. Their
  content portals into the popover provider, so search the returned root, not a
  `FindComponent<Owner>()` handle.
- bUnit 2.13.3 has no `SetParametersAndRender`; re-render with `cut.Render(p => …)`.
  Use `MudBunitContext.DisposeComponentsOnDispatcherAsync()` for any test that asserts after
  disposal (for example that a component unsubscribed). bUnit's `DisposeComponentsAsync()` can race a
  busy renderer dispatcher: it queues the detach, clears the root list, and reports success having
  disposed nothing.

## Clicking without racing a re-render

Two races, both only under load, and one idiom closes both:

```csharp
await cut.InvokeAsync(() => cut.Find("button.save").ClickAsync());
```

- **Stale handler.** A component that re-renders on its own (an event handler that requeries with
  `_ = DispatchAsync(…)`, a watcher reload) can land a render between `Find` and `Click`, so the
  click hits a stale handler and throws `UnknownEventHandlerIdException`. Wrapping the pair in
  `InvokeAsync` makes it atomic.
- **Handler not finished.** bUnit 2.11.3's synchronous `Click()` / `ContextMenu()` discard the
  dispatch task. When a background render holds the renderer's dispatcher, the handler runs later,
  on another thread, after `Click()` has returned — measured at 31 ms — and the next assert reads
  the old state. `await cut.InvokeAsync(() => x.Click())` does **not** fix this; awaiting
  `ClickAsync()` / `ContextMenuAsync()` does, because that task completes when the handler does.
  This was the cause of the `RoomListTests` and `TaskViewNavTests` flakes.

Use it for every click whose effect the test asserts next — and the same for `ChangeAsync`,
`InputAsync`, `KeyDownAsync` and `ContextMenuAsync`. The exception is a handler that awaits
something the test must drive next: awaiting it would wait for that to finish, and the test hangs.
Fire those with `_ = cut.InvokeAsync(() => x.Click())` and `WaitForAssertion` on what appears (the
`TaskViewNavTests` delete-view pattern). The sweep found them in more places than the button that
opens a dialog: a **menu item** that opens a dialog, a dialog's **confirm** that opens a second
("leave?") dialog, and a confirm whose call the test is deliberately **holding** to observe the
in-progress state. A converted click that hangs until the test's timeout is one of these. If a click still races **inside** `InvokeAsync`, the component is
re-rendering when nothing changed — look for spurious events in the product (this found three real
store bugs), don't add a wait.

**Read recorded JS calls on the dispatcher.** bUnit adds each JS call a component makes to a plain
list, on the renderer's dispatcher. A test that reads `ctx.JSInterop.Invocations` (or calls
`VerifyInvoke`) while the component may still be calling JS — inside `WaitForAssertion`, in a poll
loop, after work the test did not await — can see a stale count or throw `Collection was modified`.
Snapshot the calls there instead:

```csharp
await cut.WaitForAssertionAsync(async () =>
    Assert.NotEmpty(await ctx.InvocationsOnDispatcherAsync(JsModule.Storage, "set")));
```

A read straight after a synchronous `cut.Render(...)` with nothing in flight is safe as it is. The `NameDialogTests` focus checks and the `LibraryExplorerTests` divider
retries are the cases that raced.

Never count a bare word in server-rendered HTML (`client.GetStringAsync(…)`): the Blazor prerender
markers carry random base64, which contains a short name like `Amy` by chance about once in a
hundred runs. Count the element that holds the name (its own `span`) instead.

- A `MudSelect` opens on **`mousedown`**, not `click` (a click throws `MissingEventHandlerException`).
- A `MudMenu` opens by clicking its activator **button**; read items as `div.mud-menu-item`
  (the `RoomListTests` pattern). Clicking a `MudMenuItem` completes asynchronously even when no
  dialog opens — bound "nothing happened" asserts with `WaitAsync(timeout, ct)`.
- A `MudRadioGroup` created inside `@foreach` and re-created by an async render silently ignores a
  DOM click — drive it with `Instance.ValueChanged.InvokeAsync(value)`.
- To test an action that opens a dialog: start it without awaiting, answer the dialog through the
  rendered dialog provider, then await the task.

## Finding elements and asserting text

- **Assert text on the element, exactly.** Find the element by a stable class hook and compare its
  trimmed `TextContent` with `Assert.Equal` — never `Assert.Contains` on `cut.Markup`. Add a class
  hook to the component if none exists.
- **Element handles aren't stable across queries.** Two `Find`s of the same node are neither
  `Same` nor `Equal`. Prove containment with the DOM: `Assert.True(card.Contains(button))`.
- **Assert placement as a whole list** — the zone's card ids, the menu's item labels — not by
  membership.
- Raw HTTP output encodes `'` as `&#x27;`. Parse HTML outside a render with
  `new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html)`.
- The `wwwroot/` JS modules and the `wwwroot/css/` stylesheets have no browser runner: pin their rules as source facts
  (`AppJsSourceTests`, `AppCssTasksTests`), using ordered `IndexOf` checks where order matters.
- A component's call into one of the app's JS modules is recorded on that module, by the bare export name, not on
  `JSInterop` under a dotted global name. Set it up and read it through `MudBunitContext.Module(JsModule.X)`
  (`Module(JsModule.Clipboard).Setup<bool>("copy")`). Never call `JSInterop.SetupModule` for an app module on a
  `MudBunitContext`: the context already did, imports are cached per context, and a second handler only reaches imports
  made after it. A plain `BunitContext` calls `SetupModule(JsModule.X.Path)` once, before the first render.

## Reading component state

- **Bindable parameters** (`Value`, `SelectedValues`) are blocked from tests by analyzer
  `MUD0012`: read them with `component.Instance.GetState(x => x.Value)` (`using MudBlazor.Extensions;`),
  or read the rendered input's `value` attribute.
- **Plain parameters** (`Lines`, `MaxLines`, `Size`, `DateFormat`) read directly from
  `.Instance`; `GetState` throws for them.
- `MudSelectItem<T>` components exist even while the select is closed (`FindComponents`); their
  DOM exists only when open.
- `MudBadge.BadgeAriaLabel` is the assertable "says it in words" surface (tooltip text isn't in
  static markup without hover).
- `ISnackbar.ShownSnackbars` exposes only `Message` and `Severity` — no key; assert de-duplication
  by count. A message built from a `RenderFragment` (for a link) must be asserted through markup.
- To prove "Dispose unsubscribes", reflect the event's backing field and count
  `GetInvocationList()`; filter on `Target is YourComponent` when framework parts (drop zones)
  subscribe too.

## Writing a red for a component that doesn't exist yet

- Render it with the builder form and a fully qualified name, and omit the `using`:
  `builder.OpenComponent<Agency.Huddle.App.Components.Tasks.TaskCard>(0); builder.AddAttribute(1, nameof(TaskCard.Task), task);`.
  The lambda form `parameters.Add(p => p.Task, task)` pollutes the red with `CS9174`/`CS1929`.
- Object-initialising a MudBlazor component (`new MudChip<T> { Value = … }`) is blocked by `BL0005` —
  drive the rendered component instead (for a chip, `chip.Instance.OnClose.InvokeAsync(chip.Instance)`).
- Rendering a `RenderFragment<T>` item template a second time with `RenderWithPopovers` in the same
  context throws "already a subscriber" — use plain `ctx.Render(fragment)`.

## Avoiding Razor authoring traps

| Trap | Fix |
| --- | --- |
| `Search="this.search"` passes the **literal text** to a string parameter | `Search="@this.search"` (found twice on one page) |
| `@for` whose body captures `i` inside a child's `ChildContent` throws at render | `@foreach (var (value, index) in list.Select((v, i) => (v, i)))` |
| An `internal` type as a `[Parameter]` type | `CS0053` — the parameter's type must be public |
| Injecting an internal service into a public component | `@inject` is fine; `[Inject] required` gives `CS9032` |
| A component injecting `IOptions<T>` | Add `@using Microsoft.Extensions.Options` |
| `OnClick="this.Callback.InvokeAsync"` with `MouseEventArgs` | `CS0121` ambiguous — wrap it in a private method |
| `@onclick:stopPropagation` on a MudBlazor component with its own `OnClick` | `RZ10010` — wrap the component in a plain `<span @onclick:stopPropagation="true">` |
| An injected `ILogger` never called | `S4487` — call it or remove it |
| A parent's `StateHasChanged` doesn't re-render `MudDropContainer` items | Call `container.Refresh()` after the data changes |
| A parent reads a child component's state (for example "has unsaved edits") | Polling on the parent's render goes stale. Have the child raise an `EventCallback<bool>` when the state flips, and store it in the parent |
| A record holding an `IReadOnlyList<T>` compared for "changed" | Record equality compares the list by reference — write structural `Equals`/`GetHashCode` |
