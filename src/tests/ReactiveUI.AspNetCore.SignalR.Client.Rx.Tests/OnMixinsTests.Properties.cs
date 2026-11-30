// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for the client method observables.</summary>
public sealed partial class OnMixinsTests
{
    /// <summary>The number of generated cases run against each in-memory server.</summary>
    private const int PropertyIterations = 40;

    /// <summary>The largest number of pushes a generated case sends.</summary>
    private const int MaxPushes = 20;

    /// <summary>The largest number of subscribers a generated case registers.</summary>
    private const int MaxSubscribers = 5;

    /// <summary>The longest text or method name a generated case uses.</summary>
    private const int MaxTextLength = 12;

    /// <summary>The divisor that finds the midpoint of a push sequence.</summary>
    private const int Midpoint = 2;

    /// <summary>The first printable ASCII character.</summary>
    private const char FirstAscii = ' ';

    /// <summary>The last printable ASCII character.</summary>
    private const char LastAscii = '~';

    /// <summary>The first Latin-1 supplement letter.</summary>
    private const char FirstLatin = '¡';

    /// <summary>The last character before the surrogate range.</summary>
    private const char LastBasicPlane = '퟿';

    /// <summary>The server method that echoes arguments back as a callback.</summary>
    private const string SendArgsMethod = "SendArgs";

    /// <summary>The callback name used to mark the end of a burst of pushes.</summary>
    private const string SentinelMethod = "Sentinel";

    /// <summary>Generates characters that survive JSON encoding, mixing ASCII and non-ASCII.</summary>
    private static readonly Gen<char> HubChar = Gen.OneOf(Gen.Char[FirstAscii, LastAscii], Gen.Char[FirstLatin, LastBasicPlane]);

    /// <summary>Generates text that survives JSON encoding.</summary>
    private static readonly Gen<string> HubText = Gen.String[HubChar, 0, MaxTextLength];

    /// <summary>Generates a non-empty callback method name.</summary>
    private static readonly Gen<string> HubName = Gen.String[HubChar, 1, MaxTextLength];

    /// <summary>Verifies every tuple overload hands each server argument to its own slot.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task TupleOverloadsDeliverEveryArgumentInItsOwnSlot(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        var two = Channel.CreateUnbounded<(int, int)>();
        var three = Channel.CreateUnbounded<(int, int, int)>();
        var four = Channel.CreateUnbounded<(int, int, int, int)>();
        var five = Channel.CreateUnbounded<(int, int, int, int, int)>();
        var six = Channel.CreateUnbounded<(int, int, int, int, int, int)>();
        var seven = Channel.CreateUnbounded<(int, int, int, int, int, int, int)>();
        var eight = Channel.CreateUnbounded<(int, int, int, int, int, int, int, int)>();
        var mixed = Channel.CreateUnbounded<(string, int, string, int, string, int, string, int)>();
        using var twoSubscription = app.Connection.On(new HubMethod<(int, int)>("Two")).Subscribe(value => two.Writer.TryWrite(value));
        using var threeSubscription = app.Connection.On(new HubMethod<(int, int, int)>("Three")).Subscribe(value => three.Writer.TryWrite(value));
        using var fourSubscription = app.Connection.On(new HubMethod<(int, int, int, int)>("Four")).Subscribe(value => four.Writer.TryWrite(value));
        using var fiveSubscription = app.Connection.On(new HubMethod<(int, int, int, int, int)>("Five")).Subscribe(value => five.Writer.TryWrite(value));
        using var sixSubscription = app.Connection.On(new HubMethod<(int, int, int, int, int, int)>("Six")).Subscribe(value => six.Writer.TryWrite(value));
        using var sevenSubscription = app.Connection.On(new HubMethod<(int, int, int, int, int, int, int)>("Seven")).Subscribe(value => seven.Writer.TryWrite(value));
        using var eightSubscription = app.Connection.On(new HubMethod<(int, int, int, int, int, int, int, int)>("Eight")).Subscribe(value => eight.Writer.TryWrite(value));
        using var mixedSubscription = app.Connection.On(new HubMethod<(string, int, string, int, string, int, string, int)>("Mixed")).Subscribe(value => mixed.Writer.TryWrite(value));
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(
            Gen.Select(Gen.Int, Gen.Int, Gen.Int, Gen.Int, Gen.Int, Gen.Int, Gen.Int, Gen.Int),
            Gen.Select(HubText, HubText, HubText, HubText)).SampleAsync(
            async sample =>
            {
                var ((a, b, c, d, e, f, g, h), (s1, s2, s3, s4)) = sample;

                await Assert.That(await PushAndReadAsync(app, "Two", [a, b], two, cancellationToken)).IsEqualTo((a, b));
                await Assert.That(await PushAndReadAsync(app, "Three", [a, b, c], three, cancellationToken)).IsEqualTo((a, b, c));
                await Assert.That(await PushAndReadAsync(app, "Four", [a, b, c, d], four, cancellationToken)).IsEqualTo((a, b, c, d));
                await Assert.That(await PushAndReadAsync(app, "Five", [a, b, c, d, e], five, cancellationToken)).IsEqualTo((a, b, c, d, e));
                await Assert.That(await PushAndReadAsync(app, "Six", [a, b, c, d, e, f], six, cancellationToken)).IsEqualTo((a, b, c, d, e, f));
                await Assert.That(await PushAndReadAsync(app, "Seven", [a, b, c, d, e, f, g], seven, cancellationToken)).IsEqualTo((a, b, c, d, e, f, g));
                await Assert.That(await PushAndReadAsync(app, "Eight", [a, b, c, d, e, f, g, h], eight, cancellationToken)).IsEqualTo((a, b, c, d, e, f, g, h));
                await Assert.That(await PushAndReadAsync(app, "Mixed", [s1, a, s2, b, s3, c, s4, d], mixed, cancellationToken))
                    .IsEqualTo((s1, a, s2, b, s3, c, s4, d));
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a subscription observes the pushed values in the order they were sent.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task OnObservesPushesInTheOrderTheyWereSent(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        var received = Channel.CreateUnbounded<string>();
        using var subscription = app.Connection.On(new HubMethod<string>("Push")).Subscribe(value => received.Writer.TryWrite(value));
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await HubText.List[0, MaxPushes].SampleAsync(
            async sent =>
            {
                foreach (var value in sent)
                {
                    await PushAsync(app, "Push", [value], cancellationToken);
                }

                var observed = new List<string>(sent.Count);
                for (var index = 0; index < sent.Count; index++)
                {
                    observed.Add(await ReadAsync(received, cancellationToken));
                }

                await Assert.That(observed.Count).IsEqualTo(sent.Count);
                await Assert.That(string.Join('\u0001', observed)).IsEqualTo(string.Join('\u0001', sent));
                await Assert.That(received.Reader.TryRead(out _)).IsFalse();
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies a push reaches only the subscription for its own method name, ignoring case.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task OnDeliversOnlyToSubscriptionsOfTheSameMethodName(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(HubName, HubName, HubText)
            .Where(static sample => !string.Equals(sample.Item1, sample.Item2, StringComparison.OrdinalIgnoreCase))
            .SampleAsync(
                async sample =>
                {
                    var (first, second, value) = sample;
                    var forFirst = Channel.CreateUnbounded<string>();
                    var forSecond = Channel.CreateUnbounded<string>();
                    using var firstSubscription = app.Connection.On(new HubMethod<string>(first)).Subscribe(item => forFirst.Writer.TryWrite(item));
                    using var secondSubscription = app.Connection.On(new HubMethod<string>(second)).Subscribe(item => forSecond.Writer.TryWrite(item));

                    await PushAsync(app, first, [value], cancellationToken);
                    await PushAsync(app, second, [$"{value}!"], cancellationToken);

                    await Assert.That(await ReadAsync(forFirst, cancellationToken)).IsEqualTo(value);
                    await Assert.That(await ReadAsync(forSecond, cancellationToken)).IsEqualTo($"{value}!");
                    await Assert.That(forFirst.Reader.TryRead(out _)).IsFalse();
                    await Assert.That(forSecond.Reader.TryRead(out _)).IsFalse();
                },
                iter: PropertyIterations,
                threads: 1);
    }

    /// <summary>Verifies the parameterless overload emits one value for every call.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ParameterlessOnEmitsOnePerCall(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        var calls = 0;
        var sentinel = Channel.CreateUnbounded<string>();
        using var callSubscription = app.Connection.On("Call").Subscribe(_ => Interlocked.Increment(ref calls));
        using var sentinelSubscription = app.Connection.On(new HubMethod<string>(SentinelMethod)).Subscribe(value => sentinel.Writer.TryWrite(value));
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Int[0, MaxPushes].SampleAsync(
            async count =>
            {
                var before = Volatile.Read(ref calls);
                for (var index = 0; index < count; index++)
                {
                    await PushAsync(app, "Call", [], cancellationToken);
                }

                // Callbacks run in arrival order, so the sentinel arriving means every earlier call was delivered.
                await PushAsync(app, SentinelMethod, ["done"], cancellationToken);
                _ = await ReadAsync(sentinel, cancellationToken);

                await Assert.That(Volatile.Read(ref calls) - before).IsEqualTo(count);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies disposing a subscription stops its values and leaves an independent subscription untouched.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task DisposedSubscriptionStopsReceivingAndLeavesOthersUntouched(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(HubText.List[0, MaxPushes], Gen.Int[0, MaxPushes]).SampleAsync(
            async sample =>
            {
                var (sent, requestedDisposeAt) = sample;
                var disposeAt = Math.Min(requestedDisposeAt, sent.Count);
                var disposed = Channel.CreateUnbounded<string>();
                var surviving = Channel.CreateUnbounded<string>();
                var method = new HubMethod<string>("Disposal");
                var disposable = app.Connection.On(method).Subscribe(value => disposed.Writer.TryWrite(value));
                using var survivor = app.Connection.On(method).Subscribe(value => surviving.Writer.TryWrite(value));

                for (var index = 0; index < sent.Count; index++)
                {
                    if (index == disposeAt)
                    {
                        disposable.Dispose();
                    }

                    await PushAsync(app, "Disposal", [sent[index]], cancellationToken);
                    await Assert.That(await ReadAsync(surviving, cancellationToken)).IsEqualTo(sent[index]);
                    if (index < disposeAt)
                    {
                        await Assert.That(await ReadAsync(disposed, cancellationToken)).IsEqualTo(sent[index]);
                    }
                }

                disposable.Dispose();
                await Assert.That(disposed.Reader.TryRead(out _)).IsFalse();
                await Assert.That(surviving.Reader.TryRead(out _)).IsFalse();
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies every live subscription of one observable receives each push once and a disposed one does not affect the rest.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task EachSubscriptionOfOneObservableReceivesEveryPush(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Select(Gen.Int[1, MaxSubscribers], Gen.Int[0, MaxSubscribers - 1], HubText.List[0, MaxPushes]).SampleAsync(
            async sample =>
            {
                var (subscriberCount, requestedDispose, sent) = sample;
                var dropped = requestedDispose % subscriberCount;
                var observable = app.Connection.On(new HubMethod<string>("Fan"));
                var channels = new Channel<string>[subscriberCount];
                var subscriptions = new IDisposable[subscriberCount];
                for (var index = 0; index < subscriberCount; index++)
                {
                    var channel = Channel.CreateUnbounded<string>();
                    channels[index] = channel;
                    subscriptions[index] = observable.Subscribe(value => channel.Writer.TryWrite(value));
                }

                var disposeAt = sent.Count / Midpoint;
                for (var index = 0; index < sent.Count; index++)
                {
                    if (index == disposeAt)
                    {
                        subscriptions[dropped].Dispose();
                    }

                    await PushAsync(app, "Fan", [sent[index]], cancellationToken);
                    for (var subscriber = 0; subscriber < subscriberCount; subscriber++)
                    {
                        if (subscriber == dropped && index >= disposeAt)
                        {
                            continue;
                        }

                        await Assert.That(await ReadAsync(channels[subscriber], cancellationToken)).IsEqualTo(sent[index]);
                    }
                }

                for (var index = 0; index < subscriberCount; index++)
                {
                    subscriptions[index].Dispose();
                    await Assert.That(channels[index].Reader.TryRead(out _)).IsFalse();
                }
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Asks the server to call a client method with the supplied arguments.</summary>
    /// <param name="app">The test app.</param>
    /// <param name="methodName">The client method name.</param>
    /// <param name="args">The callback arguments.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task PushAsync(SignalRTestApp app, string methodName, object?[] args, CancellationToken cancellationToken) =>
        app.Connection.InvokeCoreAsync(SendArgsMethod, [methodName, args], cancellationToken).WaitAsync(TestTimeout, cancellationToken);

    /// <summary>Reads the next value a subscription wrote to its channel.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="channel">The channel to read.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that returns the next value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<T> ReadAsync<T>(Channel<T> channel, CancellationToken cancellationToken) =>
        channel.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TestTimeout, cancellationToken);

    /// <summary>Pushes a callback and reads the value the matching subscription received.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="app">The test app.</param>
    /// <param name="methodName">The client method name.</param>
    /// <param name="args">The callback arguments.</param>
    /// <param name="channel">The channel the subscription writes to.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that returns the received value.</returns>
    private static async Task<T> PushAndReadAsync<T>(SignalRTestApp app, string methodName, object?[] args, Channel<T> channel, CancellationToken cancellationToken)
    {
        await PushAsync(app, methodName, args, cancellationToken);
        return await ReadAsync(channel, cancellationToken);
    }
}
