<div align="center">

<a href="https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx"><img src="https://raw.githubusercontent.com/reactiveui/styleguide/master/logo/logo.svg" alt="ReactiveUI.AspNetCore.SignalR.Client.Rx" width="128"></a>

# ReactiveUI.AspNetCore.SignalR.Client.Rx: SignalR hubs as observables

[![Build](https://img.shields.io/github/actions/workflow/status/reactiveui/AspNetCore.SignalR.Client.Rx/ci-build.yml?branch=main&label=build&logo=githubactions&logoColor=white)](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/actions/workflows/ci-build.yml)
[![NuGet](https://img.shields.io/nuget/v/ReactiveUI.AspNetCore.SignalR.Client.Rx?label=nuget&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/ReactiveUI.AspNetCore.SignalR.Client.Rx)
[![Downloads](https://img.shields.io/nuget/dt/ReactiveUI.AspNetCore.SignalR.Client.Rx?label=downloads&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/ReactiveUI.AspNetCore.SignalR.Client.Rx)
[![Coverage](https://img.shields.io/codecov/c/github/reactiveui/AspNetCore.SignalR.Client.Rx?label=coverage&logo=codecov&logoColor=white)](https://codecov.io/gh/reactiveui/AspNetCore.SignalR.Client.Rx)
[![License](https://img.shields.io/github/license/reactiveui/AspNetCore.SignalR.Client.Rx?color=blue)](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/blob/main/LICENSE)
[![Discussions](https://img.shields.io/badge/discussions-ask%20a%20question-8A2BE2?logo=github&logoColor=white)](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/discussions)

</div>

ReactiveUI.AspNetCore.SignalR.Client.Rx turns a SignalR `HubConnection` into observables. Hub messages, server streams, method calls and connection state all become `IObservable<T>` values, so you can compose them with the rest of your reactive code.

The [order updates example](src/examples/README.md) connects to a hub, handles a dropped connection and reads a server stream in one runnable program.

## Table of Contents

- [Key features](#key-features)
- [Install](#install)
- [Quick start](#quick-start)
- [Listen to hub methods](#listen-to-hub-methods)
- [Start and stop the connection](#start-and-stop-the-connection)
- [Call the hub](#call-the-hub)
- [Read a server stream](#read-a-server-stream)
- [Watch the connection](#watch-the-connection)
- [Manage a connection with HubBuilder](#manage-a-connection-with-hubbuilder)
- [API overview](#api-overview)
- [Behavior details](#behavior-details)
- [Examples](#examples)
- [Contribute](#contribute)

## Key features

- Hub messages as observables, with up to eight typed arguments
- Start and stop the connection as observables, with optional retries
- Start the connection from any trigger, such as a button click
- Invoke, send and stream calls that honour a `CancellationToken`
- Connection state, closed, reconnecting and reconnected events as observables
- `HubBuilder` to build a connection and clean up its subscriptions in one place
- Built on `ReactiveUI.Primitives`, with a `.Reactive` package for System.Reactive apps
- Public API tracking for every target framework

## Install

Pick the package that matches your app.

| Package | Use it when | Namespace |
| --- | --- | --- |
| [ReactiveUI.AspNetCore.SignalR.Client.Rx](https://www.nuget.org/packages/ReactiveUI.AspNetCore.SignalR.Client.Rx) | Your app does not depend on System.Reactive | `ReactiveUI.AspNetCore.SignalR.Client.Rx` |
| [ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive](https://www.nuget.org/packages/ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive) | Your app uses System.Reactive | `ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive` |

```powershell
dotnet add package ReactiveUI.AspNetCore.SignalR.Client.Rx
```

```powershell
dotnet add package ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive
```

The lean package is built on `ReactiveUI.Primitives`. The `.Reactive` package is built on `ReactiveUI.Primitives.Reactive`, so its observables work with System.Reactive operators. Both have the same API.

Both packages target modern .NET (`net10.0`, `net11.0`) and .NET Framework (`net47`, `net471`, `net472`, `net48`, `net481`).

## Quick start

```csharp
using Microsoft.AspNetCore.SignalR.Client;
using ReactiveUI.AspNetCore.SignalR.Client.Rx;

var connection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/chat")
    .WithAutomaticReconnect()
    .Build();

// Print every message the hub sends to "ReceiveMessage".
using var messages = connection.On(new HubMethod<(string User, string Text)>("ReceiveMessage"))
    .Subscribe(message => Console.WriteLine($"{message.Value1}: {message.Value2}"));

// Start the connection.
using var started = connection.StartObservable().Subscribe();
```

## Listen to hub methods

`HubMethod<TResult>` names a hub method and the type it carries. `On` returns an observable that emits each time the hub calls that method.

```csharp
// No arguments.
connection.On("Ping").Subscribe(_ => Console.WriteLine("ping"));

// One argument.
connection.On(new HubMethod<int>("Counter")).Subscribe(count => Console.WriteLine(count));

// Several arguments arrive as a tuple, up to eight.
connection.On(new HubMethod<(string, int)>("Score"))
    .Subscribe(score => Console.WriteLine($"{score.Value1} has {score.Value2}"));
```

The handler is registered when you subscribe and removed when you dispose the subscription.

## Start and stop the connection

```csharp
// Start once.
connection.StartObservable().Subscribe();

// Retry the start up to three times.
connection.StartObservable(3, cancellationToken).Subscribe();

// Start only if the connection is disconnected.
connection.EnsureStarted().Subscribe();

// Stop.
connection.StopObservable().Subscribe();
```

`Start` starts a connection whenever another observable emits. Use it to connect from a screen event:

```csharp
connectClicked
    .Start(connection)
    .Subscribe(started => Console.WriteLine($"Connected as {started.ConnectionId}"));
```

## Call the hub

```csharp
// Invoke a method and read its result.
connection.InvokeObservable(new HubMethod<int>("Add"), cancellationToken, 1, 2)
    .Subscribe(sum => Console.WriteLine($"Sum: {sum}"));

// Invoke a method that returns nothing, and wait for the server to finish it.
connection.InvokeObservable("Reset", cancellationToken).Subscribe();

// Send a method without waiting for the server to run it.
connection.SendObservable("Notify", cancellationToken, "Hello")
    .Subscribe(_ => Console.WriteLine("Sent"));
```

## Read a server stream

`StreamObservable` emits each item the server streams, then completes when the stream ends.

```csharp
connection.StreamObservable(new HubMethod<int>("Countdown"), cancellationToken, 10)
    .Subscribe(
        value => Console.WriteLine($"Received: {value}"),
        error => Console.WriteLine($"Error: {error.Message}"),
        () => Console.WriteLine("Stream completed"));
```

## Watch the connection

```csharp
// The current state, then every change.
connection.StateChanges().Subscribe(state => Console.WriteLine($"State: {state}"));

// The connection's state once it matches, at once if it already does.
connection.WaitForState(HubConnectionState.Connected)
    .Subscribe(_ => Console.WriteLine("Connected"));

// Connection events.
connection.HasClosed().Subscribe(error => Console.WriteLine($"Closed: {error?.Message}"));
connection.IsReconnecting().Subscribe(error => Console.WriteLine("Reconnecting"));
connection.HasReconnected().Subscribe(id => Console.WriteLine($"Reconnected as {id}"));
```

## Manage a connection with HubBuilder

`HubBuilder.Create` builds the connection and gives you a disposable group for its subscriptions. Disposing the outer subscription disposes the group and the connection.

```csharp
using var lifetime = HubBuilder.Create(builder => builder.WithUrl("https://localhost:5001/chat"))
    .Subscribe(hub =>
    {
        var connection = hub.HubConnection;

        hub.Disposables.Add(connection.On(new HubMethod<(string, string)>("ReceiveMessage"))
            .Subscribe(message => Console.WriteLine($"{message.Value1}: {message.Value2}")));

        hub.Disposables.Add(connection.HasClosed()
            .Subscribe(error => Console.WriteLine($"Closed: {error?.Message}")));

        hub.Disposables.Add(connection.StartObservable().Subscribe());
    });
```

## API overview

### `HubMethod<TResult>`

| Member | Purpose |
| --- | --- |
| `HubMethod(string name)` | Names a hub method that carries `TResult` |
| `Name` | The hub method name |
| `ResultType` | The type the method carries |

### Hub messages

| Method | Purpose |
| --- | --- |
| `On(string methodName)` | Emits when the hub calls a method with no arguments |
| `On<T>(HubMethod<T>)` | Emits each value the hub sends |
| `On<T1, T2>(HubMethod<(T1, T2)>)` up to eight arguments | Emits each set of values as a tuple |

### Connection lifecycle

| Method | Purpose |
| --- | --- |
| `StartObservable()`, `StartObservable(CancellationToken)`, `StartObservable(int?, CancellationToken)` | Starts the connection, with optional retries |
| `StopObservable()`, `StopObservable(CancellationToken)`, `StopObservable(int?, CancellationToken)` | Stops the connection, with optional retries |
| `EnsureStarted()`, `EnsureStarted(CancellationToken)` | Starts the connection only if it is disconnected |
| `Start(...)` on `IObservable<HubConnection>` | Starts each connection the source emits |
| `Start(HubConnection, ...)` on `IObservable<T>` | Starts the connection each time the source emits |

### Calls and streams

| Method | Purpose |
| --- | --- |
| `InvokeObservable<T>(HubMethod<T>, CancellationToken, params object?[])` | Invokes a method and emits its result |
| `InvokeObservable(string, CancellationToken, params object?[])` | Invokes a method that returns nothing |
| `SendObservable(string, CancellationToken, params object?[])` | Sends a method without waiting for it to run |
| `StreamObservable<T>(HubMethod<T>, CancellationToken, params object?[])` | Emits each item of a server stream |

### Connection state and events

| Method | Purpose |
| --- | --- |
| `StateChanges()` | Emits the current `HubConnectionState`, then each change |
| `WaitForState(HubConnectionState)` | Emits once the connection is in a state, then completes |
| `HasClosed()` | Emits when the connection closes, with the error if there was one |
| `IsReconnecting()` | Emits when the connection starts to reconnect |
| `HasReconnected()` | Emits the new connection ID after a reconnect |

### `HubBuilder`

| Method | Purpose |
| --- | --- |
| `HubBuilder.Create(Func<HubConnectionBuilder, IHubConnectionBuilder>)` | Builds a connection and a disposable group for its subscriptions |

## Behavior details

- Hub handlers and connection events are registered when you subscribe, and removed when you dispose the subscription.
- Start, stop, invoke, send and stream calls run when you subscribe. Each new subscription makes the call again.
- `EnsureStarted` reads the connection state when you call it, not when you subscribe.
- Keep every subscription and dispose it when the screen or service that owns it goes away.

## Examples

The [examples](src/examples/README.md) folder has runnable apps for both packages:

- **Order updates:** a console client and an in-memory hub. It covers calls, streams, a dropped connection and automatic reconnection. It publishes with Native AOT.
- **Chat:** a minimal API chat server and a WPF client.

[LICENSE_THIRDPARTY](LICENSE_THIRDPARTY) lists the web libraries the chat server bundles.

## Contribute

ReactiveUI.AspNetCore.SignalR.Client.Rx is part of [ReactiveUI](https://github.com/reactiveui) and is released under the [MIT license](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/blob/main/LICENSE). We welcome contributions of every size, from bug reports and documentation to features and tests.

- **Questions:** ask in [GitHub Discussions](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/discussions).
- **Bugs and feature requests:** open a [GitHub issue](https://github.com/reactiveui/AspNetCore.SignalR.Client.Rx/issues/new/choose).
- **Larger changes:** open an issue or discussion first, so we can agree on the approach before you start.
- **Contributor guide:** read [reactiveui.net/contribute](https://www.reactiveui.net/contribute/) for [building and testing](https://www.reactiveui.net/contribute/building-and-testing/) and [pull requests](https://www.reactiveui.net/contribute/pull-requests/).

### Coding standards

Every pull request must meet these standards. The build checks most of them.

- Follow the [ReactiveUI C# style guide](https://www.reactiveui.net/contribute/software-style-guide/code-style/).
- The repository's `.editorconfig` and the StyleSharp, PerformanceSharp and SecuritySharp analyzers run on every build. Fix each finding in the code. Do not suppress it or relax the `.editorconfig`.
- Add tests for every bug fix and new feature.
- Document public APIs with XML documentation comments.
- Write commit messages in the [Conventional Commits](https://www.reactiveui.net/contribute/software-style-guide/commit-message-convention/) format.
- Follow the [Code of Conduct](https://github.com/reactiveui/.github/blob/main/CODE_OF_CONDUCT.md).

### Support the project

- Sponsor the maintainers on GitHub Sponsors: [reactivemarbles](https://github.com/sponsors/reactivemarbles), [glennawatson](https://github.com/sponsors/glennawatson) and [chrispulman](https://github.com/sponsors/chrispulman).
- Ask your employer to support open source, for example with the [balanced employee IP agreement](https://github.com/github/balanced-employee-ip-agreement).

## Sponsors

[JetBrains](https://www.jetbrains.com/) gives ReactiveUI's maintainers licences for its tools through its
[open source support programme](https://www.jetbrains.com/community/opensource/).
[Anthropic](https://www.anthropic.com/) supports them with [Claude](https://claude.com/) through
[Claude for Open Source](https://claude.com/contact-sales/claude-for-oss).
[OpenAI](https://openai.com/) supports them with [Codex](https://openai.com/codex/) through
[Codex for Open Source](https://developers.openai.com/community/codex-for-oss).
[Snyk](https://snyk.io/) gives the maintainers access to security tools through its
[Secure Developer Program](https://snyk.io/open-source/).

[![JetBrains](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/jetbrains.svg)](https://www.jetbrains.com/)
[![Claude by Anthropic](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/claude.svg)](https://claude.com/)
[![OpenAI](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/openai.svg)](https://openai.com/codex/)
[![Sponsored by Snyk](https://raw.githubusercontent.com/reactiveui/website/e37a112f97ea2e9ea54b21bb7ed9e56df034d618/docs/images/sponsors/snyk.svg)](https://snyk.io/)

See [our sponsors](https://www.reactiveui.net/sponsors/) for more information.
JetBrains, Claude, Anthropic, OpenAI and Codex names and logos are trademarks of their respective owners.
Snyk and the Snyk logo are trademarks of Snyk Ltd.
