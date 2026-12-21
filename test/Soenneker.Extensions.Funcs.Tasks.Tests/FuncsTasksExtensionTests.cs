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
}
