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

        Task[]? pending = null;
        int count = 0;
        try
        {
            foreach (Func<T, Task> subscriber in Delegate.EnumerateInvocationList(handler))
            {
                Task task = subscriber(arg);
                if (task is not { IsCompletedSuccessfully: true })
                    AddPending(ref pending, ref count, task!);
            }

            return count == 0 ? Task.CompletedTask : Task.WhenAll(pending.AsSpan(0, count));
        }
        finally
        {
            if (pending is not null)
                Return(pending, count);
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

        Task[]? pending = null;
        int count = 0;
        try
        {
            foreach (Func<Task> subscriber in Delegate.EnumerateInvocationList(handler))
            {
                Task task = subscriber();
                if (task is not { IsCompletedSuccessfully: true })
                    AddPending(ref pending, ref count, task!);
            }

            return count == 0 ? Task.CompletedTask : Task.WhenAll(pending.AsSpan(0, count));
        }
        finally
        {
            if (pending is not null)
                Return(pending, count);
        }
    }

    private static void AddPending(ref Task[]? pending, ref int count, Task task)
    {
        pending ??= ArrayPool<Task>.Shared.Rent(8);
        if (count == pending.Length)
        {
            Task[] larger = ArrayPool<Task>.Shared.Rent(checked(count * 2));
            pending.AsSpan().CopyTo(larger);
            Return(pending, count);
            pending = larger;
        }

        pending[count++] = task;
    }

    private static void Return(Task[] tasks, int count)
    {
        Array.Clear(tasks, 0, count);
        ArrayPool<Task>.Shared.Return(tasks);
    }
}
