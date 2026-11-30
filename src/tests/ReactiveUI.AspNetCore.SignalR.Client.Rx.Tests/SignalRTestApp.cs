// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Hosts an in-memory SignalR app for tests.</summary>
internal sealed class SignalRTestApp : IAsyncDisposable
{
    /// <summary>The in-memory test host.</summary>
    private readonly IHost _host;

    /// <summary>The HTTP transport fault injector.</summary>
    private readonly Action _failNextPoll;

    /// <summary>The negotiation request counter and fault injector.</summary>
    private readonly NegotiationCounter _negotiation;

    /// <summary>Initializes a new instance of the <see cref="SignalRTestApp"/> class.</summary>
    /// <param name="host">The in-memory host.</param>
    /// <param name="connection">The SignalR client connection.</param>
    /// <param name="events">The server-side test event sink.</param>
    /// <param name="failNextPoll">The HTTP transport fault injector.</param>
    /// <param name="negotiation">The negotiation request counter and fault injector.</param>
    private SignalRTestApp(IHost host, HubConnection connection, TestHubEvents events, Action failNextPoll, NegotiationCounter negotiation)
    {
        _host = host;
        _failNextPoll = failNextPoll;
        _negotiation = negotiation;
        Connection = connection;
        Events = events;
    }

    /// <summary>Gets the SignalR client connection.</summary>
    internal HubConnection Connection { get; }

    /// <summary>Gets server-side test events.</summary>
    internal TestHubEvents Events { get; }

    /// <summary>Gets the number of negotiation requests made since the last <see cref="FailNextNegotiations"/> call.</summary>
    internal int NegotiationAttempts => _negotiation.Attempts;

    /// <summary>Creates and starts the in-memory SignalR host.</summary>
    /// <returns>A task that returns the test app.</returns>
    internal static async Task<SignalRTestApp> CreateAsync()
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(static webBuilder =>
            {
                _ = webBuilder
                    .UseTestServer()
                    .ConfigureServices(static services =>
                    {
                        _ = services.AddSignalR(static options => options.EnableDetailedErrors = true);
                        _ = services.AddSingleton<TestHubEvents>();
                    })
                    .Configure(static app =>
                    {
                        _ = app.UseRouting();
                        _ = app.UseEndpoints(static endpoints => _ = endpoints.MapHub<TestHub>("/testHub"));
                    });
            })
            .StartAsync()
            .ConfigureAwait(false);

        var server = host.GetTestServer();
        var failNextPoll = 0;
        var negotiation = new NegotiationCounter();
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/testHub", options =>
            {
                options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => new NegotiationFailureHandler(
                    new PollFailureHandler(server.CreateHandler(), () => Interlocked.Exchange(ref failNextPoll, 0) == 1),
                    negotiation);
            })
            .WithAutomaticReconnect([TimeSpan.Zero])
            .Build();
        var events = host.Services.GetRequiredService<TestHubEvents>();

        return new(host, connection, events, () => Interlocked.Exchange(ref failNextPoll, 1), negotiation);
    }

    /// <summary>Makes the next negotiation requests fail and resets the attempt count.</summary>
    /// <param name="failures">The number of negotiation requests to fail before requests succeed again.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void FailNextNegotiations(int failures) => _negotiation.Reset(failures);

    /// <summary>Fails the next long-poll request to interrupt the client transport.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void FailNextPoll() => _failNextPoll();

    /// <summary>Disposes the client connection and in-memory host.</summary>
    /// <returns>A task that represents the asynchronous dispose operation.</returns>
    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await Connection.DisposeAsync().ConfigureAwait(false);
        await _host.StopAsync().ConfigureAwait(false);
        _host.Dispose();
    }

    /// <summary>Counts negotiation requests and fails a configurable number of them.</summary>
    private sealed class NegotiationCounter
    {
        /// <summary>The number of negotiation requests seen.</summary>
        private int _attempts;

        /// <summary>The number of negotiation requests still to fail.</summary>
        private int _remainingFailures;

        /// <summary>Gets the number of negotiation requests seen.</summary>
        internal int Attempts => Volatile.Read(ref _attempts);

        /// <summary>Clears the attempt count and sets how many requests fail.</summary>
        /// <param name="failures">The number of requests to fail.</param>
        internal void Reset(int failures)
        {
            Volatile.Write(ref _attempts, 0);
            Volatile.Write(ref _remainingFailures, failures);
        }

        /// <summary>Records a negotiation request.</summary>
        /// <returns><see langword="true"/> when the request must fail.</returns>
        internal bool RecordAndShouldFail()
        {
            _ = Interlocked.Increment(ref _attempts);
            return Interlocked.Decrement(ref _remainingFailures) >= 0;
        }
    }

    /// <summary>Fails negotiation requests while the counter asks for it and forwards everything else.</summary>
    /// <param name="innerHandler">The handler that reaches the in-memory server.</param>
    /// <param name="negotiation">The negotiation request counter.</param>
    private sealed class NegotiationFailureHandler(System.Net.Http.HttpMessageHandler innerHandler, NegotiationCounter negotiation) : System.Net.Http.DelegatingHandler(innerHandler)
    {
        /// <summary>Forwards HTTP requests, failing negotiation requests the counter selects.</summary>
        /// <param name="request">The outgoing HTTP request.</param>
        /// <param name="cancellationToken">The request cancellation token.</param>
        /// <returns>The server response or the injected failure.</returns>
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.Method == System.Net.Http.HttpMethod.Post
            && request.RequestUri!.AbsolutePath.EndsWith("/negotiate", StringComparison.Ordinal)
            && negotiation.RecordAndShouldFail()
                ? Task.FromException<System.Net.Http.HttpResponseMessage>(new System.Net.Http.HttpRequestException("Negotiation failed."))
                : base.SendAsync(request, cancellationToken);
    }

    /// <summary>Injects one HTTP failure through the public long-poll transport.</summary>
    /// <param name="innerHandler">The in-memory server handler.</param>
    /// <param name="shouldFail">Consumes the pending poll failure request.</param>
    private sealed class PollFailureHandler(System.Net.Http.HttpMessageHandler innerHandler, Func<bool> shouldFail) : System.Net.Http.DelegatingHandler(innerHandler)
    {
        /// <summary>Forwards HTTP requests, failing one armed long-poll request.</summary>
        /// <param name="request">The outgoing HTTP request.</param>
        /// <param name="cancellationToken">The request cancellation token.</param>
        /// <returns>The server response or the injected transport failure.</returns>
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.Method == System.Net.Http.HttpMethod.Get && shouldFail()
                ? Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.BadGateway))
                : base.SendAsync(request, cancellationToken);
    }
}
