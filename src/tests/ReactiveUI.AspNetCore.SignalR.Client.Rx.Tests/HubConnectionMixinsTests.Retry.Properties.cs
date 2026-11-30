// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for the retry counts of the start and stop observables.</summary>
public sealed partial class HubConnectionMixinsTests
{
    /// <summary>The largest retry count a generated case uses.</summary>
    private const int MaxRetryCount = 6;

    /// <summary>The largest number of failed negotiations a generated case injects.</summary>
    private const int MaxFailures = 8;

    /// <summary>The largest number of trigger values a generated case emits.</summary>
    private const int MaxTriggers = 4;

    /// <summary>Generates a retry count and the number of negotiations that fail before one succeeds.</summary>
    private static readonly Gen<(int RetryCount, int Failures)> RetryAndFailures =
        Gen.Select(Gen.Int[1, MaxRetryCount], Gen.Int[0, MaxFailures]);

    /// <summary>Verifies a limited start succeeds exactly when the failures stay below the retry count, and counts every attempt.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StartObservableSucceedsOnlyWhenFailuresStayBelowTheRetryCount(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await RetryAndFailures.SampleAsync(
            async sample =>
            {
                var (retryCount, failures) = sample;
                await EnsureDisconnectedAsync(app, cancellationToken);
                app.FailNextNegotiations(failures);

                var (count, error) = await CollectAsync(app.Connection.StartObservable(retryCount, cancellationToken), cancellationToken);

                await Assert.That(app.NegotiationAttempts).IsEqualTo(Math.Min(retryCount, failures + 1));
                if (failures < retryCount)
                {
                    await Assert.That(count).IsEqualTo(1);
                    await Assert.That(error).IsNull();
                    await Assert.That(app.Connection.State).IsEqualTo(HubConnectionState.Connected);
                }
                else
                {
                    await Assert.That(count).IsEqualTo(0);
                    await Assert.That(error).IsTypeOf<System.Net.Http.HttpRequestException>();
                    await Assert.That(app.Connection.State).IsEqualTo(HubConnectionState.Disconnected);
                }
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a zero retry count completes empty without a single attempt.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ZeroRetryCountNeverAttemptsToStart(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Int[0, MaxFailures].SampleAsync(
            async failures =>
            {
                app.FailNextNegotiations(failures);

                var (count, error) = await CollectAsync(app.Connection.StartObservable(0, cancellationToken), cancellationToken);

                await Assert.That(count).IsEqualTo(0);
                await Assert.That(error).IsNull();
                await Assert.That(app.NegotiationAttempts).IsEqualTo(0);
                await Assert.That(app.Connection.State).IsEqualTo(HubConnectionState.Disconnected);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies an unlimited start keeps retrying until the first success.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task NullRetryCountRetriesUntilTheStartSucceeds(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Int[0, MaxFailures].SampleAsync(
            async failures =>
            {
                await EnsureDisconnectedAsync(app, cancellationToken);
                app.FailNextNegotiations(failures);

                var (count, error) = await CollectAsync(app.Connection.StartObservable(null, cancellationToken), cancellationToken);

                await Assert.That(count).IsEqualTo(1);
                await Assert.That(error).IsNull();
                await Assert.That(app.NegotiationAttempts).IsEqualTo(failures + 1);
                await Assert.That(app.Connection.State).IsEqualTo(HubConnectionState.Connected);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies each subscription to one start observable runs its own attempt sequence.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StartObservableRunsAnIndependentAttemptSequencePerSubscription(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Select(Gen.Int[1, MaxRetryCount], Gen.Int[0, MaxFailures].List[1, MaxTriggers]).SampleAsync(
            async sample =>
            {
                var (retryCount, failureList) = sample;
                var start = app.Connection.StartObservable(retryCount, cancellationToken);
                var expected = 0;
                var actual = 0;

                foreach (var failures in failureList)
                {
                    await EnsureDisconnectedAsync(app, cancellationToken);
                    app.FailNextNegotiations(failures);
                    _ = await CollectAsync(start, cancellationToken);
                    expected += Math.Min(retryCount, failures + 1);
                    actual += app.NegotiationAttempts;
                }

                await Assert.That(actual).IsEqualTo(expected);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a limited stop emits once and disconnects, and a zero count leaves the connection untouched.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StopObservableHonoursTheRetryCount(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Int[0, MaxRetryCount - 1].SampleAsync(
            async retryCount =>
            {
                await EnsureConnectedAsync(app, cancellationToken);

                var (count, error) = await CollectAsync(app.Connection.StopObservable(retryCount, cancellationToken), cancellationToken);

                await Assert.That(error).IsNull();
                await Assert.That(count).IsEqualTo(retryCount == 0 ? 0 : 1);
                await Assert.That(app.Connection.State).IsEqualTo(retryCount == 0 ? HubConnectionState.Connected : HubConnectionState.Disconnected);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies the connection-source and trigger overloads agree with the connection overload.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StartOverloadsAgreeWithStartObservable(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Select(Gen.Int[0, MaxRetryCount], Gen.Int[0, MaxFailures]).SampleAsync(
            async sample =>
            {
                var (retryCount, failures) = sample;
                var direct = await RunStartAsync(app, failures, app.Connection.StartObservable(retryCount, cancellationToken), cancellationToken);
                var fromSource = await RunStartAsync(app, failures, Observable.Return(app.Connection).Start(retryCount, cancellationToken), cancellationToken);
                var fromTrigger = await RunStartAsync(app, failures, Observable.Return(0).Start(app.Connection, retryCount, cancellationToken), cancellationToken);

                var expectedCount = retryCount > 0 && failures < retryCount ? 1 : 0;
                await Assert.That(direct.Count).IsEqualTo(expectedCount);
                await Assert.That(fromSource.Count).IsEqualTo(expectedCount);
                await Assert.That(fromTrigger.Count).IsEqualTo(expectedCount);
                await Assert.That(fromSource.Error is null).IsEqualTo(direct.Error is null);
                await Assert.That(fromTrigger.Error is null).IsEqualTo(direct.Error is null);
                await Assert.That(fromSource.Attempts).IsEqualTo(direct.Attempts);
                await Assert.That(fromTrigger.Attempts).IsEqualTo(direct.Attempts);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a trigger emits the same connection once per value when every start succeeds.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task TriggerStartEmitsTheConnectionOncePerTriggerValue(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();

        await Gen.Int[1, MaxTriggers].SampleAsync(
            async triggerCount =>
            {
                await EnsureDisconnectedAsync(app, cancellationToken);
                app.FailNextNegotiations(0);
                var trigger = new ManualTrigger();
                var started = Channel.CreateUnbounded<HubConnection>();
                using var subscription = trigger.Start(app.Connection, 1, cancellationToken)
                    .Subscribe(connection => started.Writer.TryWrite(connection));

                for (var index = 0; index < triggerCount; index++)
                {
                    trigger.Emit(index);
                    var emitted = await started.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TestTimeout, cancellationToken);

                    await Assert.That(emitted).IsSameReferenceAs(app.Connection);
                    await app.Connection.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                }

                await Assert.That(started.Reader.TryRead(out _)).IsFalse();
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Stops the connection when it is not already disconnected.</summary>
    /// <param name="app">The test app.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task EnsureDisconnectedAsync(SignalRTestApp app, CancellationToken cancellationToken)
    {
        if (app.Connection.State != HubConnectionState.Disconnected)
        {
            await app.Connection.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
        }
    }

    /// <summary>Starts the connection without injected failures when it is not already connected.</summary>
    /// <param name="app">The test app.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task EnsureConnectedAsync(SignalRTestApp app, CancellationToken cancellationToken)
    {
        app.FailNextNegotiations(0);
        await app.Connection.EnsureStarted(cancellationToken).ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
    }

    /// <summary>Collects the items of a start observable and the start error, if any.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="source">The observable to collect.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The item count and the error the observable ended with.</returns>
    private static async Task<(int Count, Exception? Error)> CollectAsync<T>(IObservable<T> source, CancellationToken cancellationToken)
    {
        try
        {
            var items = await source.ToList().ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
            return (items.Count, null);
        }
        catch (System.Net.Http.HttpRequestException error)
        {
            return (0, error);
        }
    }

    /// <summary>Runs one start observable against a disconnected connection that fails the given number of negotiations.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="app">The test app.</param>
    /// <param name="failures">The number of negotiations to fail.</param>
    /// <param name="source">The start observable.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The item count, error and negotiation attempt count.</returns>
    private static async Task<(int Count, Exception? Error, int Attempts)> RunStartAsync<T>(
        SignalRTestApp app,
        int failures,
        IObservable<T> source,
        CancellationToken cancellationToken)
    {
        await EnsureDisconnectedAsync(app, cancellationToken);
        app.FailNextNegotiations(failures);
        var (count, error) = await CollectAsync(source, cancellationToken);
        return (count, error, app.NegotiationAttempts);
    }

    /// <summary>An observable the test pushes values into.</summary>
    private sealed class ManualTrigger : IObservable<int>
    {
        /// <summary>The current observer.</summary>
        private IObserver<int>? _observer;

        /// <inheritdoc/>
        public IDisposable Subscribe(IObserver<int> observer)
        {
            _observer = observer;
            return new Subscription(this);
        }

        /// <summary>Pushes a value to the subscriber.</summary>
        /// <param name="value">The value to push.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Emit(int value) => _observer?.OnNext(value);

        /// <summary>Detaches the observer when disposed.</summary>
        /// <param name="owner">The trigger that owns the observer.</param>
        private sealed class Subscription(ManualTrigger owner) : IDisposable
        {
            /// <inheritdoc/>
            public void Dispose() => owner._observer = null;
        }
    }
}
