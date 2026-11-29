// Copyright (c) 2019-2026 ReactiveUI Association Incorporated. All rights reserved.
// ReactiveUI Association Incorporated licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx;
#endif

/// <summary>Names a hub method and the type it returns or passes to a client handler.</summary>
/// <typeparam name="TResult">The value an invocation returns, the item type of a stream, or a tuple of the arguments a client handler receives.</typeparam>
/// <param name="name">The hub method name, matched by SignalR on the server or client.</param>
/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
[System.Diagnostics.DebuggerDisplay("{Name,nq} ({ResultType.Name,nq})")]
public sealed class HubMethod<TResult>(string name)
{
    /// <summary>Gets the hub method name.</summary>
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

    /// <summary>Gets <typeparamref name="TResult"/> as a <see cref="Type"/>.</summary>
    public Type ResultType => typeof(TResult);
}
