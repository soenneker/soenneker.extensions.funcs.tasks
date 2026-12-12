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
}
