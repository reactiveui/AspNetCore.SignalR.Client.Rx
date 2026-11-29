// Copyright (c) 2019-2026 ReactiveUI Association Incorporated. All rights reserved.
// ReactiveUI Association Incorporated licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive;
#else
namespace ReactiveUI.AspNetCore.SignalR.Client.Rx;
#endif

/// <summary>Observable handlers for client methods the server calls.</summary>
/// <remarks>Subscribing registers the handler on the connection, and disposing the subscription removes it.</remarks>
public static class OnMixins
{
    /// <summary>Observable handlers registered on a hub connection.</summary>
    /// <param name="connection">The hub connection.</param>
    extension(HubConnection connection)
    {
        /// <summary>Observes the server calling a client method that takes no arguments.</summary>
        /// <param name="methodName">The client method name the server calls.</param>
        /// <returns>An observable that emits once for each call. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> On(string methodName) =>
            Observable.CreateSafe<RxVoid>(observer =>
            {
                var handler = new Action(() => observer.OnNext(RxVoid.Default));
                return connection.On(methodName, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T">The type of the argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls.</param>
        /// <returns>An observable that emits the argument of each call. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<T> On<T>(HubMethod<T> method) =>
            Observable.CreateSafe<T>(observer =>
            {
                Action<T> handler = observer.OnNext;
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2)> On<T1, T2>(HubMethod<(T1 Value1, T2 Value2)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2)>(observer =>
            {
                var handler = new Action<T1, T2>((t1, t2) => observer.OnNext((t1, t2)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3)> On<T1, T2, T3>(HubMethod<(T1 Value1, T2 Value2, T3 Value3)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3)>(observer =>
            {
                var handler = new Action<T1, T2, T3>((t1, t2, t3) => observer.OnNext((t1, t2, t3)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <typeparam name="T4">The type of the fourth argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3, T4 Value4)> On<T1, T2, T3, T4>(HubMethod<(T1 Value1, T2 Value2, T3 Value3, T4 Value4)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3, T4 Value4)>(observer =>
            {
                var handler = new Action<T1, T2, T3, T4>((t1, t2, t3, t4) => observer.OnNext((t1, t2, t3, t4)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <typeparam name="T4">The type of the fourth argument the server passes.</typeparam>
        /// <typeparam name="T5">The type of the fifth argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5)> On<T1, T2, T3, T4, T5>(HubMethod<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5)>(observer =>
            {
                var handler = new Action<T1, T2, T3, T4, T5>((t1, t2, t3, t4, t5) => observer.OnNext((t1, t2, t3, t4, t5)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <typeparam name="T4">The type of the fourth argument the server passes.</typeparam>
        /// <typeparam name="T5">The type of the fifth argument the server passes.</typeparam>
        /// <typeparam name="T6">The type of the sixth argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6)> On<T1, T2, T3, T4, T5, T6>(
            HubMethod<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6)>(observer =>
            {
                var handler = new Action<T1, T2, T3, T4, T5, T6>((t1, t2, t3, t4, t5, t6) => observer.OnNext((t1, t2, t3, t4, t5, t6)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <typeparam name="T4">The type of the fourth argument the server passes.</typeparam>
        /// <typeparam name="T5">The type of the fifth argument the server passes.</typeparam>
        /// <typeparam name="T6">The type of the sixth argument the server passes.</typeparam>
        /// <typeparam name="T7">The type of the seventh argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7)> On<T1, T2, T3, T4, T5, T6, T7>(
            HubMethod<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7)>(observer =>
            {
                var handler = new Action<T1, T2, T3, T4, T5, T6, T7>((t1, t2, t3, t4, t5, t6, t7) => observer.OnNext((t1, t2, t3, t4, t5, t6, t7)));
                return connection.On(method.Name, handler);
            });

        /// <summary>Observes the server calling a client method.</summary>
        /// <typeparam name="T1">The type of the first argument the server passes.</typeparam>
        /// <typeparam name="T2">The type of the second argument the server passes.</typeparam>
        /// <typeparam name="T3">The type of the third argument the server passes.</typeparam>
        /// <typeparam name="T4">The type of the fourth argument the server passes.</typeparam>
        /// <typeparam name="T5">The type of the fifth argument the server passes.</typeparam>
        /// <typeparam name="T6">The type of the sixth argument the server passes.</typeparam>
        /// <typeparam name="T7">The type of the seventh argument the server passes.</typeparam>
        /// <typeparam name="T8">The type of the eighth argument the server passes.</typeparam>
        /// <param name="method">The client method the server calls; its type parameter lists the arguments in order.</param>
        /// <returns>An observable that emits the arguments of each call as a tuple. It never completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8)> On<T1, T2, T3, T4, T5, T6, T7, T8>(
            HubMethod<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8)> method) =>
            Observable.CreateSafe<(T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8)>(observer =>
            {
                var handler = new Action<T1, T2, T3, T4, T5, T6, T7, T8>((t1, t2, t3, t4, t5, t6, t7, t8) => observer.OnNext((t1, t2, t3, t4, t5, t6, t7, t8)));
                return connection.On(method.Name, handler);
            });
    }
}
