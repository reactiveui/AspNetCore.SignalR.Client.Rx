// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for the lifetime of connections created by <see cref="HubBuilder"/>.</summary>
public sealed partial class HubBuilderTests
{
    /// <summary>The number of generated cases per property.</summary>
    private const int PropertyIterations = 100;

    /// <summary>The largest number of subscriptions or user disposables a generated case uses.</summary>
    private const int MaxCount = 10;

    /// <summary>The number of exception types a generated builder failure picks from.</summary>
    private const int ExceptionKinds = 3;

    /// <summary>The first lower-case letter.</summary>
    private const char FirstLetter = 'a';

    /// <summary>The last lower-case letter.</summary>
    private const char LastLetter = 'z';

    /// <summary>Generates a URL path segment.</summary>
    private static readonly Gen<string> PathSegment = Gen.String[Gen.Char[FirstLetter, LastLetter], 1, MaxCount];

    /// <summary>Verifies each subscription runs the builder once and gets its own unstarted connection and disposable group.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task EachSubscriptionBuildsItsOwnUnstartedConnection() =>
        Gen.Select(Gen.Int[1, MaxCount], PathSegment).SampleAsync(
            async sample =>
            {
                var (count, path) = sample;
                var builds = 0;
                var observable = HubBuilder.Create(builder =>
                {
                    builds++;
                    return builder.WithUrl($"http://localhost/{path}");
                });
                var connections = new List<HubConnection>();
                var groups = new List<CompositeDisposable>();
                var subscriptions = new List<IDisposable>();

                for (var index = 0; index < count; index++)
                {
                    subscriptions.Add(observable.Subscribe(value =>
                    {
                        connections.Add(value.HubConnection);
                        groups.Add(value.Disposables);
                    }));
                }

                await Assert.That(builds).IsEqualTo(count);
                await Assert.That(new HashSet<HubConnection>(connections).Count).IsEqualTo(count);
                await Assert.That(new HashSet<CompositeDisposable>(groups).Count).IsEqualTo(count);
                foreach (var connection in connections)
                {
                    await Assert.That(connection.State).IsEqualTo(HubConnectionState.Disconnected);
                }

                foreach (var subscription in subscriptions)
                {
                    subscription.Dispose();
                }
            },
            iter: PropertyIterations);

    /// <summary>Verifies disposing a subset of the subscriptions disposes exactly those groups.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposingASubsetDisposesExactlyThoseGroups() =>
        Gen.Bool.List[1, MaxCount].SampleAsync(
            async disposeFlags =>
            {
                var observable = HubBuilder.Create(static builder => builder.WithUrl("http://localhost/testHub"));
                var groups = new List<CompositeDisposable>();
                var subscriptions = new List<IDisposable>();
                foreach (var _ in disposeFlags)
                {
                    subscriptions.Add(observable.Subscribe(value => groups.Add(value.Disposables)));
                }

                for (var index = 0; index < disposeFlags.Count; index++)
                {
                    if (disposeFlags[index])
                    {
                        subscriptions[index].Dispose();
                    }
                }

                for (var index = 0; index < disposeFlags.Count; index++)
                {
                    await Assert.That(groups[index].IsDisposed).IsEqualTo(disposeFlags[index]);
                    subscriptions[index].Dispose();
                }
            },
            iter: PropertyIterations);

    /// <summary>Verifies every disposable added to the group is disposed once, however often the subscription is disposed.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task UserDisposablesAreDisposedExactlyOnce() =>
        Gen.Int[0, MaxCount].SampleAsync(
            async count =>
            {
                var tracked = new List<CountingDisposable>();
                var subscription = HubBuilder.Create(static builder => builder.WithUrl("http://localhost/testHub"))
                    .Subscribe(value =>
                    {
                        for (var index = 0; index < count; index++)
                        {
                            var item = new CountingDisposable();
                            tracked.Add(item);
                            value.Disposables.Add(item);
                        }
                    });

                foreach (var item in tracked)
                {
                    await Assert.That(item.DisposeCount).IsEqualTo(0);
                }

                subscription.Dispose();
                subscription.Dispose();

                await Assert.That(tracked.Count).IsEqualTo(count);
                foreach (var item in tracked)
                {
                    await Assert.That(item.DisposeCount).IsEqualTo(1);
                }
            },
            iter: PropertyIterations);

    /// <summary>Verifies a failing builder delegate surfaces its own exception from Subscribe and emits no connection.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BuilderFailureSurfacesFromSubscribe() =>
        Gen.Select(Gen.Int[0, ExceptionKinds - 1], Gen.String[Gen.Char[FirstLetter, LastLetter], 0, MaxCount]).SampleAsync(
            async sample =>
            {
                var (kind, message) = sample;
                Exception failure = kind switch
                {
                    0 => new InvalidOperationException(message),
                    1 => new FormatException(message),
                    _ => new NotSupportedException(message),
                };
                var values = 0;
                Exception? thrown = null;

                try
                {
                    HubBuilder.Create(builder => throw failure).Subscribe(_ => values++).Dispose();
                }
                catch (Exception caught) when (ReferenceEquals(caught, failure))
                {
                    thrown = caught;
                }

                await Assert.That(values).IsEqualTo(0);
                await Assert.That(thrown).IsSameReferenceAs(failure);
            },
            iter: PropertyIterations);

    /// <summary>Counts how often it is disposed.</summary>
    private sealed class CountingDisposable : IDisposable
    {
        /// <summary>The number of dispose calls.</summary>
        private int _disposeCount;

        /// <summary>Gets the number of dispose calls.</summary>
        internal int DisposeCount => Volatile.Read(ref _disposeCount);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => Interlocked.Increment(ref _disposeCount);
    }
}
