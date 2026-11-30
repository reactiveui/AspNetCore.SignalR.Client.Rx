// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for the invoke, send and stream observables.</summary>
public sealed partial class HubConnectionMixinsTests
{
    /// <summary>The largest number of values, calls or subscriptions a generated case uses.</summary>
    private const int MaxCalls = 8;

    /// <summary>The largest magnitude of a generated double.</summary>
    private const double MaxMagnitude = 1e12;

    /// <summary>The server method that records a notification.</summary>
    private const string StoreMethod = "Store";

    /// <summary>The server method that streams ascending integers.</summary>
    private const string CountChannelMethod = "CountChannel";

    /// <summary>The marker the test writes to the server after a burst of calls.</summary>
    private const string SentinelText = "sentinel";

    /// <summary>Verifies invoke and send both deliver every value to the server unchanged and in order.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task InvokeAndSendObservablesDeliverEveryValueInOrder(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(HubText.List[0, MaxCalls], Gen.Bool).SampleAsync(
            async sample =>
            {
                var (values, useSend) = sample;
                foreach (var value in values)
                {
                    var call = useSend
                        ? app.Connection.SendObservable(StoreMethod, cancellationToken, value)
                        : app.Connection.InvokeObservable(StoreMethod, cancellationToken, value);
                    _ = await call.ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                }

                foreach (var value in values)
                {
                    await Assert.That(await app.Events.ReadNotificationAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken)).IsEqualTo(value);
                }
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies numbers and integer arrays survive a round trip through the server.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task NumbersAndArraysRoundTripThroughInvoke(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(Gen.Int, Gen.Long, Gen.Double[-MaxMagnitude, MaxMagnitude], Gen.Int.Array[0, MaxCalls]).SampleAsync(
            async sample =>
            {
                var (intValue, longValue, doubleValue, ints) = sample;

                var intEcho = await EchoAsync(app, nameof(TestHub.EchoInt), intValue, cancellationToken);
                var longEcho = await EchoAsync(app, nameof(TestHub.EchoLong), longValue, cancellationToken);
                var doubleEcho = await EchoAsync(app, nameof(TestHub.EchoDouble), doubleValue, cancellationToken);
                var intsEcho = await EchoAsync(app, nameof(TestHub.EchoInts), ints, cancellationToken);

                await Assert.That(intEcho).IsEqualTo(intValue);
                await Assert.That(longEcho).IsEqualTo(longValue);
                await Assert.That(doubleEcho).IsEqualTo(doubleValue);
                await Assert.That(intsEcho.Length).IsEqualTo(ints.Length);
                await Assert.That(string.Join(',', intsEcho)).IsEqualTo(string.Join(',', ints));
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies an invoke or send observable is cold: only subscriptions make server calls.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task InvokeAndSendObservablesCallTheServerOncePerSubscription(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(Gen.Int[0, MaxCalls], Gen.Bool).SampleAsync(
            async sample =>
            {
                var (subscriptions, useSend) = sample;
                var call = useSend
                    ? app.Connection.SendObservable(StoreMethod, cancellationToken, "call")
                    : app.Connection.InvokeObservable(StoreMethod, cancellationToken, "call");

                for (var index = 0; index < subscriptions; index++)
                {
                    _ = await call.ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                }

                await app.Connection.InvokeAsync(StoreMethod, SentinelText, cancellationToken).WaitAsync(TestTimeout, cancellationToken);

                for (var index = 0; index < subscriptions; index++)
                {
                    await Assert.That(await app.Events.ReadNotificationAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken)).IsEqualTo("call");
                }

                await Assert.That(await app.Events.ReadNotificationAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken)).IsEqualTo(SentinelText);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a hub exception reaches the subscriber as exactly one error and no value.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ServerHubExceptionIsDeliveredAsTheOnlyNotification(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await HubText.SampleAsync(
            async message =>
            {
                var (items, error) = await CollectAllAsync(app.Connection.InvokeObservable(nameof(TestHub.Fail), cancellationToken, message), cancellationToken);

                await Assert.That(items.Count).IsEqualTo(0);
                await Assert.That(error).IsTypeOf<HubException>();
                await Assert.That(error!.Message.Contains(message, StringComparison.Ordinal)).IsTrue();
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies taking a prefix of a stream yields exactly that prefix, completes, and leaves the connection usable.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task TakingAStreamPrefixYieldsExactlyThatPrefix(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Int[0, MaxStreamLength].SelectMany(static length => Gen.Int[0, length].Select(take => (length, take))).SampleAsync(
            async sample =>
            {
                var (length, take) = sample;
                var stream = app.Connection.StreamObservable(new HubMethod<int>(CountChannelMethod), cancellationToken, length).Take(take);

                var (items, error) = await CollectAllAsync(stream, cancellationToken);

                await Assert.That(error).IsNull();
                await Assert.That(items.Count).IsEqualTo(take);
                for (var index = 0; index < items.Count; index++)
                {
                    await Assert.That(items[index]).IsEqualTo(index + 1);
                }

                var echo = await app.Connection.InvokeObservable(new HubMethod<string>("EchoValue"), cancellationToken, "alive").ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                await Assert.That(echo).IsEqualTo("alive");
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies cancelling a stream part way completes it with an ascending prefix at least as long as the cancel point.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task CancellingAStreamCompletesWithAnAscendingPrefix(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Int[1, MaxStreamLength].SelectMany(static length => Gen.Int[1, length].Select(cancelAfter => (length, cancelAfter))).SampleAsync(
            async sample =>
            {
                var (length, cancelAfter) = sample;
                using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var items = new List<int>();
                var completed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);

                using var subscription = app.Connection.StreamObservable(new HubMethod<int>(CountChannelMethod), source.Token, length).Subscribe(
                    value =>
                    {
                        items.Add(value);
                        if (items.Count == cancelAfter)
                        {
                            source.Cancel();
                        }
                    },
                    error => completed.TrySetResult(error),
                    () => completed.TrySetResult(null));

                var failure = await completed.Task.WaitAsync(TestTimeout, cancellationToken);

                await Assert.That(failure).IsNull();
                await Assert.That(items.Count).IsGreaterThanOrEqualTo(cancelAfter);
                await Assert.That(items.Count).IsLessThanOrEqualTo(length);
                for (var index = 0; index < items.Count; index++)
                {
                    await Assert.That(items[index]).IsEqualTo(index + 1);
                }
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a token that is already cancelled completes a stream empty but fails an invoke or send.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task PreCancelledTokenCompletesStreamsEmptyAndFailsCalls(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Gen.Int[0, MaxStreamLength].SampleAsync(
            async length =>
            {
                var (streamed, streamError) = await CollectAllAsync(app.Connection.StreamObservable(new HubMethod<int>(CountChannelMethod), cancelled.Token, length), cancellationToken);
                var (_, invokeError) = await CollectAllAsync(app.Connection.InvokeObservable(StoreMethod, cancelled.Token, "value"), cancellationToken);
                var (_, sendError) = await CollectAllAsync(app.Connection.SendObservable(StoreMethod, cancelled.Token, "value"), cancellationToken);

                await Assert.That(streamError).IsNull();
                await Assert.That(streamed.Count).IsEqualTo(0);
                await Assert.That(invokeError).IsAssignableTo<OperationCanceledException>();
                await Assert.That(sendError).IsAssignableTo<OperationCanceledException>();
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Invokes a typed echo method and waits for its result.</summary>
    /// <typeparam name="T">The echoed type.</typeparam>
    /// <param name="app">The test app.</param>
    /// <param name="methodName">The echo method name.</param>
    /// <param name="value">The value to echo.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that returns the echoed value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<T> EchoAsync<T>(SignalRTestApp app, string methodName, T value, CancellationToken cancellationToken) =>
        app.Connection.InvokeObservable(new HubMethod<T>(methodName), cancellationToken, value).ToTask(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

    /// <summary>Collects every item of an observable together with the error it ended with, if any.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="source">The observable to collect.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The items and the terminal error.</returns>
    private static async Task<(List<T> Items, Exception? Error)> CollectAllAsync<T>(IObservable<T> source, CancellationToken cancellationToken)
    {
        var items = new List<T>();
        var completed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = source.Subscribe(items.Add, error => completed.TrySetResult(error), () => completed.TrySetResult(null));

        var failure = await completed.Task.WaitAsync(TestTimeout, cancellationToken);
        return (items, failure);
    }
}
