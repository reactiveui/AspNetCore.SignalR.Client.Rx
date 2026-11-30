// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for observable hub connection extension methods.</summary>
public sealed partial class HubConnectionMixinsTests
{
    /// <summary>The number of generated cases run against each in-memory server.</summary>
    private const int PropertyIterations = 40;

    /// <summary>The largest number of values a generated stream request asks for.</summary>
    private const int MaxStreamLength = 25;

    /// <summary>The first printable ASCII character.</summary>
    private const char FirstAscii = ' ';

    /// <summary>The last printable ASCII character.</summary>
    private const char LastAscii = '~';

    /// <summary>The first Latin-1 supplement letter.</summary>
    private const char FirstLatin = '¡';

    /// <summary>The last character before the surrogate range.</summary>
    private const char LastBasicPlane = '퟿';

    /// <summary>Generates text that survives JSON encoding, mixing ASCII and non-ASCII characters.</summary>
    private static readonly Gen<string> HubText = Gen.String[
        Gen.OneOf(Gen.Char[FirstAscii, LastAscii], Gen.Char[FirstLatin, LastBasicPlane]),
        0,
        MaxStreamLength];

    /// <summary>Verifies that a value passed to a hub invocation comes back unchanged.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task InvokeObservableReturnsEveryEchoedValueUnchanged(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await HubText.SampleAsync(
            async value =>
            {
                var echo = await app.Connection.InvokeObservable(new HubMethod<string>("EchoValue"), cancellationToken, value)
                    .ToTask(cancellationToken)
                    .WaitAsync(TestTimeout, cancellationToken);

                await Assert.That(echo).IsEqualTo(value);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies that a value pushed by the server reaches the matching client handler unchanged.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task OnReceivesEveryServerPushedValueUnchanged(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        var received = Channel.CreateUnbounded<string>();
        using var subscription = app.Connection.On(new HubMethod<string>("Echo")).Subscribe(value => received.Writer.TryWrite(value));
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await HubText.SampleAsync(
            async value =>
            {
                await app.Connection.InvokeAsync("SendEcho", value, cancellationToken).WaitAsync(TestTimeout, cancellationToken);
                var actual = await received.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TestTimeout, cancellationToken);

                await Assert.That(actual).IsEqualTo(value);
            },
            iter: PropertyIterations,
            threads: 1);
    }

    /// <summary>Verifies that a requested stream length yields exactly that many ascending values from both stream kinds.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task StreamObservableYieldsExactlyTheRequestedAscendingValues(CancellationToken cancellationToken)
    {
        await using var app = await SignalRTestApp.CreateAsync();
        await app.Connection.StartAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);

        await Gen.Int[0, MaxStreamLength].SampleAsync(
            async count =>
            {
                var values = await app.Connection.StreamObservable(new HubMethod<int>("CountChannel"), cancellationToken, count)
                    .ToList()
                    .ToTask(cancellationToken)
                    .WaitAsync(TestTimeout, cancellationToken);

                await Assert.That(values.Count).IsEqualTo(count);
                for (var index = 0; index < values.Count; index++)
                {
                    await Assert.That(values[index]).IsEqualTo(index + 1);
                }
            },
            iter: PropertyIterations,
            threads: 1);
    }
}
