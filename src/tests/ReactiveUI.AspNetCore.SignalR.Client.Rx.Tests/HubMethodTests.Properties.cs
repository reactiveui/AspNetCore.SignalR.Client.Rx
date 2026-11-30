// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive.Tests;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests;
#endif

/// <summary>Property tests for strongly typed hub method descriptors.</summary>
public sealed partial class HubMethodTests
{
    /// <summary>Verifies that any non-null name is kept unchanged, including empty and whitespace names.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DescriptorKeepsAnyNonNullNameUnchanged() =>
        Gen.String.SampleAsync(static async name =>
        {
            var method = new HubMethod<int>(name);

            await Assert.That(method.Name).IsEqualTo(name);
            await Assert.That(method.ResultType).IsEqualTo(typeof(int));
        });

    /// <summary>Verifies that descriptors with the same name and different result types report their own result type.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DescriptorResultTypeFollowsTypeArgumentForAnyName() =>
        Gen.String.SampleAsync(static async name =>
        {
            var text = new HubMethod<string>(name);
            var pair = new HubMethod<(int, string)>(name);

            await Assert.That(text.Name).IsEqualTo(pair.Name);
            await Assert.That(text.ResultType).IsEqualTo(typeof(string));
            await Assert.That(pair.ResultType).IsEqualTo(typeof((int, string)));
        });
}
