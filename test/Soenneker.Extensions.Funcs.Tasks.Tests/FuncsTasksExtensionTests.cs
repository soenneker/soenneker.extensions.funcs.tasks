using Soenneker.Tests.Unit;

namespace Soenneker.Extensions.Funcs.Tasks.Tests;

public sealed class FuncsTasksExtensionTests : UnitTest
{
    [Test]
    public async System.Threading.Tasks.Task CompletedSubscribersRunInOrderAndFaultsAreAggregated()
    {
        int calls = 0;
        System.Func<System.Threading.Tasks.Task> subscriber = () =>
        {
            calls++;
            return System.Threading.Tasks.Task.CompletedTask;
        };
        var handlers = subscriber + subscriber + subscriber;
        await handlers.InvokeIfDefined();
        await Assert.That(calls).IsEqualTo(3);

        System.Func<System.Threading.Tasks.Task> failure = () => System.Threading.Tasks.Task.FromException(new System.InvalidOperationException());
        var result = (failure + subscriber + failure).InvokeIfDefined();
        await Assert.That(result.Exception!.InnerExceptions.Count).IsEqualTo(2);
        await Assert.That(calls).IsEqualTo(4);
    }

    [Test]
    public async System.Threading.Tasks.Task OnePendingSubscriberPreservesCancellation()
    {
        var source = new System.Threading.Tasks.TaskCompletionSource();
        System.Func<int, System.Threading.Tasks.Task> pending = _ => source.Task;
        System.Func<int, System.Threading.Tasks.Task> done = _ => System.Threading.Tasks.Task.CompletedTask;
        var result = (done + pending + done).InvokeIfDefined(42);
        await Assert.That(result.IsCompleted).IsFalse();
        source.SetCanceled();
        await Assert.That(result.IsCanceled).IsTrue();
    }

    [Test]
    public async System.Threading.Tasks.Task Mixed_subscribers_preserve_order_and_all_faults_across_buffer_growth()
    {
        var gate = new System.Threading.Tasks.TaskCompletionSource();
        int calls = 0;
        System.Func<int, System.Threading.Tasks.Task> success = x =>
        {
            calls += x;
            return System.Threading.Tasks.Task.CompletedTask;
        };
        System.Func<int, System.Threading.Tasks.Task> handlers = success;
        handlers += _ => gate.Task;
        for (int i = 0; i < 40; i++)
        {
            int index = i;
            handlers += _ => System.Threading.Tasks.Task.FromException(new System.InvalidOperationException(index.ToString()));
            handlers += success;
        }

        var result = handlers.InvokeIfDefined(2);
        await Assert.That(calls).IsEqualTo(82);
        await Assert.That(result.IsCompleted).IsFalse();
        gate.SetResult();
        await result.ConfigureAwait(System.Threading.Tasks.ConfigureAwaitOptions.SuppressThrowing);
        var errors = result.Exception!.InnerExceptions;
        await Assert.That(errors.Count).IsEqualTo(40);
        for (int i = 0; i < errors.Count; i++)
            await Assert.That(errors[i].Message).IsEqualTo(i.ToString());
    }

    [Test]
    public async System.Threading.Tasks.Task Invalid_subscriber_result_still_invokes_later_subscribers()
    {
        int calls = 0;
        System.Func<System.Threading.Tasks.Task> invalid = () => null!;
        System.Func<System.Threading.Tasks.Task> last = () =>
        {
            calls++;
            return System.Threading.Tasks.Task.CompletedTask;
        };

        try
        {
            await (invalid + last).InvokeIfDefined();
            throw new System.InvalidOperationException("Expected invalid subscriber to fail.");
        }
        catch (System.ArgumentException)
        {
            await Assert.That(calls).IsEqualTo(1);
        }
    }
}
