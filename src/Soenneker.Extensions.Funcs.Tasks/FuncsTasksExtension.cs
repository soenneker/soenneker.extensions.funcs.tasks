using System;
using System.Buffers;
using System.Threading.Tasks;

namespace Soenneker.Extensions.Funcs.Tasks;

/// <summary>
/// A collection of helpful Func Task extension methods.
/// </summary>
public static class FuncsTasksExtension
{
    /// <summary>
    /// Invokes a multicast handler (Func&lt;T, Task&gt;) if it's not null.
    /// Awaits all subscribers and aggregates exceptions via Task.WhenAll.
    /// Optimized to avoid GetInvocationList allocations for single-cast and to minimize allocations for multi-cast.
    /// </summary>
    /// <returns>Invokes a multicast handler (Func&lt;T, Task&gt;) if it's not null. Awaits all subscribers and aggregates exceptions via Task.WhenAll. Optimized to avoid GetInvocationList allocations for single-cast and to minimize allocations for multi-cast.</returns>
    public static Task InvokeIfDefined<T>(this Func<T, Task>? handler, T arg)
    {
        if (handler is null)
            return Task.CompletedTask;

        if (handler.HasSingleTarget)
            return handler(arg);

        var invocationList = Delegate.EnumerateInvocationList(handler);
        var len = 0;
        foreach (Func<T, Task> _ in invocationList)
            len++;

        if (len == 2)
        {
            var enumerator = invocationList.GetEnumerator();
            enumerator.MoveNext();
            Task t0 = enumerator.Current(arg);
            enumerator.MoveNext();
            Task t1 = enumerator.Current(arg);
            return t0 is { IsCompletedSuccessfully: true } && t1 is { IsCompletedSuccessfully: true }
                ? Task.CompletedTask
                : Task.WhenAll(t0!, t1!);
        }

        // 3+: rent buffer to avoid allocating Task[] every call
        Task[] rented = ArrayPool<Task>.Shared.Rent(len);
        try
        {
            var i = 0;
            foreach (Func<T, Task> subscriber in invocationList)
                rented[i++] = subscriber(arg);

            return WhenAllUnlessCompleted(rented, len);
        }
        finally
        {
            // Clear to avoid holding Task references (and their captured state) in the pool
            Array.Clear(rented, 0, len);
            ArrayPool<Task>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// Invokes a multicast handler (Func&lt;Task&gt;) if it's not null.
    /// Awaits all subscribers and aggregates exceptions via Task.WhenAll.
    /// Optimized to avoid GetInvocationList allocations for single-cast and to minimize allocations for multi-cast.
    /// </summary>
    /// <returns>Invokes a multicast handler (Func&lt;Task&gt;) if it's not null. Awaits all subscribers and aggregates exceptions via Task.WhenAll. Optimized to avoid GetInvocationList allocations for single-cast and to minimize allocations for multi-cast.</returns>
    public static Task InvokeIfDefined(this Func<Task>? handler)
    {
        if (handler is null)
            return Task.CompletedTask;

        if (handler.HasSingleTarget)
            return handler();

        var invocationList = Delegate.EnumerateInvocationList(handler);
        var len = 0;
        foreach (Func<Task> _ in invocationList)
            len++;

        if (len == 2)
        {
            var enumerator = invocationList.GetEnumerator();
            enumerator.MoveNext();
            Task t0 = enumerator.Current();
            enumerator.MoveNext();
            Task t1 = enumerator.Current();
            return t0 is { IsCompletedSuccessfully: true } && t1 is { IsCompletedSuccessfully: true }
                ? Task.CompletedTask
                : Task.WhenAll(t0!, t1!);
        }

        Task[] rented = ArrayPool<Task>.Shared.Rent(len);
        try
        {
            var i = 0;
            foreach (Func<Task> subscriber in invocationList)
                rented[i++] = subscriber();

            return WhenAllUnlessCompleted(rented, len);
        }
        finally
        {
            Array.Clear(rented, 0, len);
            ArrayPool<Task>.Shared.Return(rented);
        }
    }

    // Avoid allocating an exact-sized array; still feed WhenAll with only the used prefix.
    private static Task WhenAllUnlessCompleted(Task[] tasks, int length)
    {
        ReadOnlySpan<Task> pending = tasks.AsSpan(0, length);
        foreach (Task task in pending)
        {
            if (task is not { IsCompletedSuccessfully: true })
                return Task.WhenAll(pending);
        }

        return Task.CompletedTask;
    }
}
