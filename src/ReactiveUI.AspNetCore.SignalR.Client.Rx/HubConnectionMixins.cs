// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx;
#endif

/// <summary>Observable wrappers for starting, stopping, calling and watching a <see cref="HubConnection"/>.</summary>
/// <remarks>Every observable is cold: each subscription performs the call, or registers the event handler, again.</remarks>
public static class HubConnectionMixins
{
    /// <summary>Observable operations on a hub connection.</summary>
    /// <param name="connection">The hub connection.</param>
    extension(HubConnection connection)
    {
        /// <summary>Starts the connection, retrying until it succeeds.</summary>
        /// <returns>An observable that emits once and completes when the connection has started.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StartObservable()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return ApplyRetry(Observable.FromAsync(() => ToRxVoidAsync(connection.StartAsync())), null);
        }

        /// <summary>Starts the connection, retrying until it succeeds or <paramref name="cancellationToken"/> is cancelled.</summary>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits once and completes when the connection has started.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StartObservable(CancellationToken cancellationToken)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return ApplyRetry(Observable.FromAsync(() => ToRxVoidAsync(connection.StartAsync(cancellationToken))), null);
        }

        /// <summary>Starts the connection, making at most <paramref name="retryCount"/> attempts.</summary>
        /// <param name="retryCount">
        /// The total number of start attempts. <see langword="null"/> retries until a start succeeds, and <c>0</c> completes
        /// without starting.
        /// </param>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits once when the connection has started, or fails with the last start error.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StartObservable(int? retryCount, CancellationToken cancellationToken)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            var source = Observable.FromAsync(() => ToRxVoidAsync(connection.StartAsync(cancellationToken)));
            return ApplyRetry(source, retryCount);
        }

        /// <summary>Starts the connection only when it is disconnected.</summary>
        /// <returns>An observable that emits once and completes when the connection is no longer disconnected.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> EnsureStarted() => connection.EnsureStarted(default);

        /// <summary>Starts the connection only when it is disconnected, retrying until it succeeds.</summary>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>
        /// An observable that emits once and completes: straight away when the connection is connecting, connected or
        /// reconnecting, otherwise after it has started.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> EnsureStarted(CancellationToken cancellationToken)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return connection.State == HubConnectionState.Disconnected
                ? connection.StartObservable(cancellationToken)
                : Observable.Return(RxVoid.Default);
        }

        /// <summary>Stops the connection, retrying until it succeeds.</summary>
        /// <returns>An observable that emits once and completes when the connection has stopped.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StopObservable()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return ApplyRetry(Observable.FromAsync(() => ToRxVoidAsync(connection.StopAsync())), null);
        }

        /// <summary>Stops the connection, retrying until it succeeds or <paramref name="cancellationToken"/> is cancelled.</summary>
        /// <param name="cancellationToken">Cancels the stop attempt in progress.</param>
        /// <returns>An observable that emits once and completes when the connection has stopped.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StopObservable(CancellationToken cancellationToken)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return ApplyRetry(Observable.FromAsync(() => ToRxVoidAsync(connection.StopAsync(cancellationToken))), null);
        }

        /// <summary>Stops the connection, making at most <paramref name="retryCount"/> attempts.</summary>
        /// <param name="retryCount">
        /// The total number of stop attempts. <see langword="null"/> retries until a stop succeeds, and <c>0</c> completes
        /// without stopping.
        /// </param>
        /// <param name="cancellationToken">Cancels the stop attempt in progress.</param>
        /// <returns>An observable that emits once when the connection has stopped, or fails with the last stop error.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> StopObservable(int? retryCount, CancellationToken cancellationToken)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            var source = Observable.FromAsync(() => ToRxVoidAsync(connection.StopAsync(cancellationToken)));
            return ApplyRetry(source, retryCount);
        }

        /// <summary>Streams the items a server streaming method produces.</summary>
        /// <typeparam name="T">The stream item type.</typeparam>
        /// <param name="method">The streaming hub method.</param>
        /// <param name="cancellationToken">Ends the stream; the observable then completes instead of failing.</param>
        /// <returns>
        /// An observable that starts the stream on subscription, emits each item, and completes when the server ends the
        /// stream or the stream is cancelled. Disposing the subscription cancels the stream.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<T> StreamObservable<T>(HubMethod<T> method, CancellationToken cancellationToken) =>
            connection.StreamObservable(method, cancellationToken, []);

        /// <summary>Streams the items a server streaming method produces for the given arguments.</summary>
        /// <typeparam name="T">The stream item type.</typeparam>
        /// <param name="method">The streaming hub method.</param>
        /// <param name="cancellationToken">Ends the stream; the observable then completes instead of failing.</param>
        /// <param name="args">The arguments passed to the server method.</param>
        /// <returns>
        /// An observable that starts the stream on subscription, emits each item, and completes when the server ends the
        /// stream or the stream is cancelled. Disposing the subscription cancels the stream.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<T> StreamObservable<T>(HubMethod<T> method, CancellationToken cancellationToken, params object?[] args)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.Create<T>(async (observer, subscriptionToken) =>
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, subscriptionToken);

                try
                {
                    var reader = await connection.StreamAsChannelCoreAsync<T>(method.Name, args, cts.Token).ConfigureAwait(false);
                    while (await reader.WaitToReadAsync(cts.Token).ConfigureAwait(false))
                    {
                        while (reader.TryRead(out var item))
                        {
                            observer.OnNext(item);
                        }
                    }

                    observer.OnCompleted();
                }
                catch (OperationCanceledException)
                {
                    observer.OnCompleted();
                }
                catch (Exception error)
                {
                    observer.OnError(error);
                }

                return Disposable.Empty;
            });
        }

        /// <summary>Invokes a server method and returns its result.</summary>
        /// <typeparam name="T">The type the server method returns.</typeparam>
        /// <param name="method">The hub method to invoke.</param>
        /// <param name="cancellationToken">Cancels the invocation.</param>
        /// <param name="args">The arguments passed to the server method.</param>
        /// <returns>An observable that emits the server's result once and completes, or fails with the server error.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<T> InvokeObservable<T>(HubMethod<T> method, CancellationToken cancellationToken, params object?[] args)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.FromAsync(() => connection.InvokeCoreAsync<T>(method.Name, args, cancellationToken));
        }

        /// <summary>Invokes a server method that returns no value and waits for it to finish.</summary>
        /// <param name="methodName">The server method name.</param>
        /// <param name="cancellationToken">Cancels the invocation.</param>
        /// <param name="args">The arguments passed to the server method.</param>
        /// <returns>An observable that emits once and completes after the server method returns, or fails with the server error.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> InvokeObservable(string methodName, CancellationToken cancellationToken, params object?[] args)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.FromAsync(() => ToRxVoidAsync(connection.InvokeCoreAsync(methodName, args, cancellationToken)));
        }

        /// <summary>Sends a call to a server method without waiting for the server to run it.</summary>
        /// <param name="methodName">The server method name.</param>
        /// <param name="cancellationToken">Cancels the send.</param>
        /// <param name="args">The arguments passed to the server method.</param>
        /// <returns>An observable that emits once and completes when the message has been sent.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<RxVoid> SendObservable(string methodName, CancellationToken cancellationToken, params object?[] args)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.FromAsync(() => ToRxVoidAsync(connection.SendCoreAsync(methodName, args, cancellationToken)));
        }

        /// <summary>Observes the connection closing.</summary>
        /// <returns>
        /// An observable that emits each time the connection closes: the error that closed it, or <see langword="null"/> when
        /// it closed without one. It never completes.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<Exception?> HasClosed()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.Create<Exception?>(observer =>
            {
                Task ClosedHandler(Exception? error)
                {
                    observer.OnNext(error);
                    return Task.CompletedTask;
                }

                connection.Closed += ClosedHandler;

                return Disposable.Create<(HubConnection Connection, Func<Exception?, Task> Handler)>(
                    (connection, ClosedHandler),
                    static state => state.Connection.Closed -= state.Handler);
            });
        }

        /// <summary>Observes the connection starting to reconnect after it lost its transport.</summary>
        /// <returns>
        /// An observable that emits the error that caused each reconnect, or <see langword="null"/> when there was none.
        /// It never completes.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<Exception?> IsReconnecting()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.Create<Exception?>(observer =>
            {
                Task ReconnectingHandler(Exception? error)
                {
                    observer.OnNext(error);
                    return Task.CompletedTask;
                }

                connection.Reconnecting += ReconnectingHandler;

                return Disposable.Create<(HubConnection Connection, Func<Exception?, Task> Handler)>(
                    (connection, ReconnectingHandler),
                    static state => state.Connection.Reconnecting -= state.Handler);
            });
        }

        /// <summary>Observes the connection reconnecting successfully.</summary>
        /// <returns>
        /// An observable that emits the new connection ID after each reconnect, or <see langword="null"/> when negotiation was
        /// skipped. It never completes.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<string?> HasReconnected()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return Observable.Create<string?>(observer =>
            {
                Task ReconnectedHandler(string? connectionId)
                {
                    observer.OnNext(connectionId);
                    return Task.CompletedTask;
                }

                connection.Reconnected += ReconnectedHandler;

                return Disposable.Create<(HubConnection Connection, Func<string?, Task> Handler)>(
                    (connection, ReconnectedHandler),
                    static state => state.Connection.Reconnected -= state.Handler);
            });
        }

        /// <summary>Observes the connection state.</summary>
        /// <returns>
        /// An observable that emits the current state on subscription, then the state after each closed, reconnecting and
        /// reconnected event when it differs from the last value. Starting the connection raises no event, so a
        /// <see cref="HubConnectionState.Connected"/> state from a start appears only with the next event.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<HubConnectionState> StateChanges()
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            // Each event maps to the state it announces rather than reading connection.State, because the handlers can run
            // after the connection has already moved on (for example Reconnecting running after the reconnect succeeded).
            return Observable.Merge(
                    connection.HasClosed().Select(static _ => HubConnectionState.Disconnected),
                    connection.IsReconnecting().Select(static _ => HubConnectionState.Reconnecting),
                    connection.HasReconnected().Select(static _ => HubConnectionState.Connected))
                .StartWith(connection.State)
                .DistinctUntilChanged();
        }

        /// <summary>Waits until the state changes report <paramref name="desiredState"/>.</summary>
        /// <param name="desiredState">The state to wait for.</param>
        /// <returns>
        /// An observable that emits <paramref name="desiredState"/> once and completes, straight away when the connection is
        /// already in that state.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
        public IObservable<HubConnectionState> WaitForState(HubConnectionState desiredState)
        {
            _ = connection ?? throw new ArgumentNullException(nameof(connection));

            return connection.StateChanges().Where(s => s == desiredState).Take(1);
        }
    }

    /// <summary>Starts each connection an observable produces.</summary>
    /// <param name="connection">The observable that produces connections.</param>
    extension(IObservable<HubConnection> connection)
    {
        /// <summary>Starts each connection, retrying until it succeeds.</summary>
        /// <returns>An observable that emits each connection once it has started.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start() =>
            connection.SelectMany(x => x.StartObservable().Select(_ => x));

        /// <summary>Starts each connection, retrying until it succeeds or <paramref name="cancellationToken"/> is cancelled.</summary>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits each connection once it has started.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start(CancellationToken cancellationToken) =>
            connection.SelectMany(x => x.StartObservable(cancellationToken).Select(_ => x));

        /// <summary>Starts each connection, making at most <paramref name="retryCount"/> attempts for each.</summary>
        /// <param name="retryCount">
        /// The total number of start attempts per connection. <see langword="null"/> retries until a start succeeds, and
        /// <c>0</c> emits nothing.
        /// </param>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits each connection once it has started, or fails with the last start error.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start(int? retryCount, CancellationToken cancellationToken) =>
            connection.SelectMany(x => x.StartObservable(retryCount, cancellationToken).Select(_ => x));
    }

    /// <summary>Starts a connection each time an observable emits.</summary>
    /// <typeparam name="T">The trigger value type, which is ignored.</typeparam>
    /// <param name="ignore">The observable whose values trigger a start.</param>
    extension<T>(IObservable<T> ignore)
    {
        /// <summary>Starts <paramref name="connection"/> each time the trigger emits, retrying until it succeeds.</summary>
        /// <param name="connection">The connection to start.</param>
        /// <returns>An observable that emits <paramref name="connection"/> after each start.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start(HubConnection connection) =>
            ignore.Select(_ => connection).SelectMany(x => x.StartObservable().Select(_ => x));

        /// <summary>Starts <paramref name="connection"/> each time the trigger emits, retrying until it succeeds or is cancelled.</summary>
        /// <param name="connection">The connection to start.</param>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits <paramref name="connection"/> after each start.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start(HubConnection connection, CancellationToken cancellationToken) =>
            ignore.Select(_ => connection).SelectMany(x => x.StartObservable(cancellationToken).Select(_ => x));

        /// <summary>Starts <paramref name="connection"/> each time the trigger emits, making at most <paramref name="retryCount"/> attempts.</summary>
        /// <param name="connection">The connection to start.</param>
        /// <param name="retryCount">
        /// The total number of start attempts per trigger. <see langword="null"/> retries until a start succeeds, and <c>0</c>
        /// emits nothing.
        /// </param>
        /// <param name="cancellationToken">Cancels the start attempt in progress.</param>
        /// <returns>An observable that emits <paramref name="connection"/> after each start, or fails with the last start error.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<HubConnection> Start(HubConnection connection, int? retryCount, CancellationToken cancellationToken) =>
            ignore.Select(_ => connection).SelectMany(x => x.StartObservable(retryCount, cancellationToken).Select(_ => x));
    }

    /// <summary>Resubscribes to <paramref name="source"/> after errors.</summary>
    /// <param name="source">The operation to retry.</param>
    /// <param name="retryCount">The total number of subscriptions, or <see langword="null"/> for no limit; <c>0</c> never subscribes.</param>
    /// <returns>The retrying observable.</returns>
    private static IObservable<RxVoid> ApplyRetry(IObservable<RxVoid> source, int? retryCount)
    {
        if (!retryCount.HasValue)
        {
            // OnErrorRetry can drop its resubscription when the first attempt fails before Subscribe returns, which leaves
            // the start hanging; Retry with the largest count is the same unbounded policy without that race.
            return source.Retry(int.MaxValue);
        }

        return retryCount.Value == 0
            ? Observable.Empty<RxVoid>()
            : source.Retry(retryCount.Value);
    }

    /// <summary>Awaits <paramref name="task"/> and returns <see cref="RxVoid.Default"/>.</summary>
    /// <param name="task">The task to await.</param>
    /// <returns>A task that completes with <see cref="RxVoid.Default"/> when <paramref name="task"/> completes.</returns>
    private static async Task<RxVoid> ToRxVoidAsync(Task task)
    {
        await task.ConfigureAwait(false);
        return RxVoid.Default;
    }
}
