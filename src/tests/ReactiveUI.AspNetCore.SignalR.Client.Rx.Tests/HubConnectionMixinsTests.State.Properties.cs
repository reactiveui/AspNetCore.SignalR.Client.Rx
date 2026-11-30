// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for the connection state observables.</summary>
public sealed partial class HubConnectionMixinsTests
{
    /// <summary>The number of generated cases for tests that reconnect a live connection.</summary>
    private const int StateIterations = 20;

    /// <summary>The longest operation sequence a generated case runs.</summary>
    private const int MaxOperations = 8;

    /// <summary>The largest number of repeated starts a generated case makes.</summary>
    private const int MaxRepeats = 5;

    /// <summary>The operation that starts the connection when it is not connected.</summary>
    private const int StartOperation = 0;

    /// <summary>The operation that stops the connection.</summary>
    private const int StopOperation = 1;

    /// <summary>The operation that breaks the transport and waits for the reconnect.</summary>
    private const int ReconnectOperation = 2;

    /// <summary>The number of operations a generated step picks from.</summary>
    private const int OperationKinds = 3;

    /// <summary>Verifies the state observables and lifecycle events match a model across random start, stop and reconnect sequences.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StateObservablesFollowALifecycleModel(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Select(Gen.Int[0, OperationKinds - 1].List[1, MaxOperations], Gen.Int[0, MaxOperations]).SampleAsync(
            async sample =>
            {
                var (operations, requestedDisposeStep) = sample;
                var disposeStep = Math.Min(requestedDisposeStep, operations.Count);
                await EnsureDisconnectedAsync(app, cancellationToken);

                using var recorder = new LifecycleRecorder(app, cancellationToken);

                for (var step = 0; step < operations.Count; step++)
                {
                    if (step == disposeStep)
                    {
                        recorder.DisposeShortLivedSubscription();
                    }

                    await recorder.ApplyAsync(operations[step]);
                    await Assert.That(app.Connection.State).IsEqualTo(recorder.Connected ? HubConnectionState.Connected : HubConnectionState.Disconnected);
                }

                recorder.DisposeShortLivedSubscription();

                await AssertStatesAsync(recorder);
                await Assert.That(recorder.ClosedErrors.Count).IsEqualTo(recorder.ExpectedClosed);
                await Assert.That(recorder.ClosedErrors.TrueForAll(static error => error is null)).IsTrue();
                await Assert.That(recorder.ReconnectingCount).IsEqualTo(recorder.ExpectedReconnects);
                await Assert.That(recorder.ShortLivedClosedCount).IsEqualTo(recorder.ExpectedClosedBeforeDispose);
            },
            iter: StateIterations,
            threads: 1);
    }

    /// <summary>Verifies starting an already started connection any number of times leaves one connection and raises no close.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task EnsureStartedIsIdempotent(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Int[1, MaxRepeats].SampleAsync(
            async repeats =>
            {
                await EnsureDisconnectedAsync(app, cancellationToken);
                var closes = 0;
                using var closedSubscription = app.Connection.HasClosed().Subscribe(error => _ = Interlocked.Increment(ref closes));

                string? firstConnectionId = null;
                for (var index = 0; index < repeats; index++)
                {
                    _ = await app.Connection.EnsureStarted(cancellationToken).ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                    firstConnectionId ??= app.Connection.ConnectionId;

                    await Assert.That(app.Connection.State).IsEqualTo(HubConnectionState.Connected);
                    await Assert.That(app.Connection.ConnectionId).IsEqualTo(firstConnectionId);
                }

                await Assert.That(Volatile.Read(ref closes)).IsEqualTo(0);
            },
            iter: StateIterations,
            threads: 1);
    }

    /// <summary>Verifies waiting for a state completes at once when it is current and otherwise after the event that produces it.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WaitForStateCompletesWhenTheStateIsReported(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Select(Gen.Bool, Gen.Int[0, OperationKinds - 1]).SampleAsync(
            async sample =>
            {
                var (startConnected, target) = sample;
                await EnsureDisconnectedAsync(app, cancellationToken);
                if (startConnected)
                {
                    await EnsureConnectedAsync(app, cancellationToken);
                }

                var desired = target switch
                {
                    StartOperation => HubConnectionState.Disconnected,
                    StopOperation => HubConnectionState.Connected,
                    _ => HubConnectionState.Reconnecting,
                };
                var waited = app.Connection.WaitForState(desired).ToTask(cancellationToken);

                if (app.Connection.State == desired)
                {
                    await Assert.That(await waited.WaitAsync(TestTimeout, cancellationToken)).IsEqualTo(desired);
                    return;
                }

                // Starting raises no state event, so only the states an event reports can be awaited from a disconnected connection.
                if (!startConnected)
                {
                    await Assert.That(waited.IsCompleted).IsFalse();
                    return;
                }

                if (desired == HubConnectionState.Disconnected)
                {
                    await app.Connection.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                }
                else
                {
                    app.FailNextPoll();
                    await app.Connection.SendAsync("SendPing", cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                }

                await Assert.That(await waited.WaitAsync(TestTimeout, cancellationToken)).IsEqualTo(desired);
            },
            iter: StateIterations,
            threads: 1);
    }

    /// <summary>Checks the reported states against the model.</summary>
    /// <param name="recorder">The recorder that ran the operations.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task AssertStatesAsync(LifecycleRecorder recorder)
    {
        var observed = recorder.ObservedStates;
        await Assert.That(observed[0]).IsEqualTo(HubConnectionState.Disconnected);
        for (var index = 1; index < observed.Count; index++)
        {
            await Assert.That(observed[index]).IsNotEqualTo(observed[index - 1]);
        }

        // SignalR does not order its reconnecting and reconnected callbacks, so the exact order is only modelled without reconnects.
        if (recorder.ExpectedReconnects == 0)
        {
            await Assert.That(string.Join(',', observed)).IsEqualTo(string.Join(',', recorder.ExpectedStates));
        }
        else
        {
            await Assert.That(observed.Contains(HubConnectionState.Reconnecting)).IsTrue();
        }
    }

    /// <summary>Drives a connection through lifecycle operations while recording what the observables report and what a model predicts.</summary>
    private sealed class LifecycleRecorder : IDisposable
    {
        /// <summary>The test app.</summary>
        private readonly SignalRTestApp _app;

        /// <summary>The cancellation token.</summary>
        private readonly CancellationToken _cancellationToken;

        /// <summary>Signals each close the connection reports.</summary>
        private readonly Channel<Exception?> _closedSignal = Channel.CreateUnbounded<Exception?>();

        /// <summary>Signals each successful reconnect.</summary>
        private readonly Channel<string?> _reconnectedSignal = Channel.CreateUnbounded<string?>();

        /// <summary>Signals each reconnecting event.</summary>
        private readonly Channel<Exception?> _reconnectingSignal = Channel.CreateUnbounded<Exception?>();

        /// <summary>The subscriptions that live for the whole run.</summary>
        private readonly List<IDisposable> _subscriptions = [];

        /// <summary>The subscription that is disposed part way through the run.</summary>
        private readonly IDisposable _shortLived;

        /// <summary>The number of closes the short-lived subscription saw.</summary>
        private int _shortLivedClosedCount;

        /// <summary>The number of reconnecting events seen.</summary>
        private int _reconnectingCount;

        /// <summary>Latches to 1 once the short-lived subscription has been disposed.</summary>
        private int _shortLivedDisposed;

        /// <summary>Initializes a new instance of the <see cref="LifecycleRecorder"/> class and subscribes to the connection.</summary>
        /// <param name="app">The test app.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        internal LifecycleRecorder(SignalRTestApp app, CancellationToken cancellationToken)
        {
            _app = app;
            _cancellationToken = cancellationToken;
            _subscriptions.Add(app.Connection.StateChanges().Subscribe(ObservedStates.Add));
            _subscriptions.Add(app.Connection.HasClosed().Subscribe(ClosedErrors.Add));
            _subscriptions.Add(app.Connection.IsReconnecting().Subscribe(error =>
            {
                _ = Interlocked.Increment(ref _reconnectingCount);
                _ = _reconnectingSignal.Writer.TryWrite(error);
            }));
            _subscriptions.Add(app.Connection.HasReconnected().Subscribe(id => _ = _reconnectedSignal.Writer.TryWrite(id)));
            _shortLived = app.Connection.HasClosed().Subscribe(error => _ = Interlocked.Increment(ref _shortLivedClosedCount));

            // Registered last so it runs after every other closed handler, which makes it a reliable end-of-event signal.
            _subscriptions.Add(app.Connection.HasClosed().Subscribe(error => _ = _closedSignal.Writer.TryWrite(error)));
        }

        /// <summary>Gets the states the state observable reported.</summary>
        internal List<HubConnectionState> ObservedStates { get; } = [];

        /// <summary>Gets the states the model expects the state observable to report.</summary>
        internal List<HubConnectionState> ExpectedStates { get; } = [HubConnectionState.Disconnected];

        /// <summary>Gets the errors the closed observable reported.</summary>
        internal List<Exception?> ClosedErrors { get; } = [];

        /// <summary>Gets a value indicating whether the model has the connection connected.</summary>
        internal bool Connected { get; private set; }

        /// <summary>Gets the number of closes the model expects.</summary>
        internal int ExpectedClosed { get; private set; }

        /// <summary>Gets the number of closes the model expects before the short-lived subscription was disposed.</summary>
        internal int ExpectedClosedBeforeDispose { get; private set; }

        /// <summary>Gets the number of reconnects the model expects.</summary>
        internal int ExpectedReconnects { get; private set; }

        /// <summary>Gets the number of reconnecting events seen.</summary>
        internal int ReconnectingCount => Volatile.Read(ref _reconnectingCount);

        /// <summary>Gets the number of closes the short-lived subscription saw.</summary>
        internal int ShortLivedClosedCount => Volatile.Read(ref _shortLivedClosedCount);

        /// <inheritdoc/>
        public void Dispose()
        {
            _shortLived.Dispose();
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
        }

        /// <summary>Disposes the short-lived subscription once and freezes the number of closes it should have seen.</summary>
        internal void DisposeShortLivedSubscription()
        {
            if (Interlocked.Exchange(ref _shortLivedDisposed, 1) != 0)
            {
                return;
            }

            _shortLived.Dispose();
            ExpectedClosedBeforeDispose = ExpectedClosed;
        }

        /// <summary>Runs one operation against the connection and updates the model.</summary>
        /// <param name="operation">The operation to run.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        internal async Task ApplyAsync(int operation)
        {
            if (operation != StopOperation && !Connected)
            {
                _ = await _app.Connection.EnsureStarted(_cancellationToken).ToTask(_cancellationToken).WaitAsync(TestTimeout, _cancellationToken);
                Connected = true;
            }

            if (operation == StopOperation)
            {
                _ = await _app.Connection.StopObservable(_cancellationToken).ToTask(_cancellationToken).WaitAsync(TestTimeout, _cancellationToken);
                if (Connected)
                {
                    _ = await _closedSignal.Reader.ReadAsync(_cancellationToken).AsTask().WaitAsync(TestTimeout, _cancellationToken);
                    ExpectedClosed++;
                    AppendDistinct(HubConnectionState.Disconnected);
                }

                Connected = false;
            }
            else if (operation == ReconnectOperation)
            {
                _app.FailNextPoll();
                await _app.Connection.SendAsync("SendPing", _cancellationToken).WaitAsync(TestTimeout, _cancellationToken);
                _ = await _reconnectedSignal.Reader.ReadAsync(_cancellationToken).AsTask().WaitAsync(TestTimeout, _cancellationToken);
                _ = await _reconnectingSignal.Reader.ReadAsync(_cancellationToken).AsTask().WaitAsync(TestTimeout, _cancellationToken);
                ExpectedReconnects++;
                AppendDistinct(HubConnectionState.Reconnecting);
                AppendDistinct(HubConnectionState.Connected);
            }
        }

        /// <summary>Appends a state unless it equals the last one, mirroring the distinct-until-changed rule.</summary>
        /// <param name="state">The state to append.</param>
        private void AppendDistinct(HubConnectionState state)
        {
            if (ExpectedStates[^1] != state)
            {
                ExpectedStates.Add(state);
            }
        }
    }
}
