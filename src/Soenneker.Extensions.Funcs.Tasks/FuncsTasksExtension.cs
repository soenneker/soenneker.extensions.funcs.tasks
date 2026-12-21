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

        var subscribers = Delegate.EnumerateInvocationList(handler);
        while (subscribers.MoveNext())
        {
            Task task = subscribers.Current(arg);
            if (task is not { IsCompletedSuccessfully: true })
                return AwaitRemaining(subscribers, task!, arg);
        }

        return Task.CompletedTask;
    }

    private static Task AwaitRemaining<T>(Delegate.InvocationListEnumerator<Func<T, Task>> subscribers, Task first, T arg)
    {
        Span<Task> buffer = [first, null!, null!, null!, null!, null!, null!, null!];
        Task[]? pending = null;
        int count = 1;
        try
        {
            while (subscribers.MoveNext())
            {
                Task task = subscribers.Current(arg);
                if (task is not { IsCompletedSuccessfully: true })
                {
                    if (count == buffer.Length)
                        buffer = Grow(buffer, ref pending);

                    buffer[count++] = task!;
                }
            }

            return Task.WhenAll(buffer[..count]);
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

        var subscribers = Delegate.EnumerateInvocationList(handler);
        while (subscribers.MoveNext())
        {
            Task task = subscribers.Current();
            if (task is not { IsCompletedSuccessfully: true })
                return AwaitRemaining(subscribers, task!);
        }

        return Task.CompletedTask;
    }

    private static Task AwaitRemaining(Delegate.InvocationListEnumerator<Func<Task>> subscribers, Task first)
    {
        Span<Task> buffer = [first, null!, null!, null!, null!, null!, null!, null!];
        Task[]? pending = null;
        int count = 1;
        try
        {
            while (subscribers.MoveNext())
            {
                Task task = subscribers.Current();
                if (task is not { IsCompletedSuccessfully: true })
                {
                    if (count == buffer.Length)
                        buffer = Grow(buffer, ref pending);

                    buffer[count++] = task!;
                }
            }

            return Task.WhenAll(buffer[..count]);
        }
        finally
        {
            if (pending is not null)
                Return(pending, count);
        }
    }

    private static Task[] Grow(ReadOnlySpan<Task> buffer, ref Task[]? pending)
    {
        Task[] larger = ArrayPool<Task>.Shared.Rent(checked(buffer.Length * 2));
        buffer.CopyTo(larger);
        if (pending is not null)
            Return(pending, buffer.Length);

        pending = larger;
        return larger;
    }

    private static void Return(Task[] tasks, int count)
    {
        Array.Clear(tasks, 0, count);
        ArrayPool<Task>.Shared.Return(tasks);
    }
}
