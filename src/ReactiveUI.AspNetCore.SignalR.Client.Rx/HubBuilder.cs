// Copyright (c) 2019-2026 ReactiveUI Association Incorporated. All rights reserved.
// ReactiveUI Association Incorporated licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx;
#endif

/// <summary>Creates SignalR hub connections whose lifetime follows a subscription.</summary>
public static class HubBuilder
{
    /// <summary>Builds a new <see cref="HubConnection"/> for each subscription and disposes it when that subscription ends.</summary>
    /// <param name="hubConnectionBuilder">Configures the builder, for example with the hub URL; its result is built once per subscription.</param>
    /// <returns>
    /// An observable that emits one value: the built, unstarted connection and a disposable group. Add the subscriptions
    /// made on the connection to the group so they end with it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="hubConnectionBuilder"/> is <see langword="null"/>.</exception>
    public static IObservable<(HubConnection HubConnection, CompositeDisposable Disposables)> Create(Func<HubConnectionBuilder, IHubConnectionBuilder> hubConnectionBuilder)
    {
        _ = hubConnectionBuilder ?? throw new ArgumentNullException(nameof(hubConnectionBuilder));

        return Observable.CreateSafe<(HubConnection HubConnection, CompositeDisposable Disposables)>(observer =>
        {
            var disposables = new CompositeDisposable();
            var connection = hubConnectionBuilder(new()).Build();
            observer.OnNext((connection, disposables));
            disposables.Add(Disposable.Create(connection, DisposeConnection));
            return disposables;
        });
    }

    /// <summary>Starts disposing <paramref name="connection"/> without waiting for it to finish.</summary>
    /// <param name="connection">The connection to dispose.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void DisposeConnection(HubConnection connection) =>
        Observable.FromAsync(() => DisposeConnectionAsync(connection)).Subscribe();

    /// <summary>Disposes <paramref name="connection"/>.</summary>
    /// <param name="connection">The connection to dispose.</param>
    /// <returns>A task that completes once the connection is disposed.</returns>
    private static async Task<RxVoid> DisposeConnectionAsync(HubConnection connection)
    {
        await connection.DisposeAsync().ConfigureAwait(false);
        return RxVoid.Default;
    }
}
