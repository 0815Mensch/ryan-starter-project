using System.Collections.Concurrent;

namespace Tools;

internal static class SideBySide
{
    // Runs on threads of its own, as work that waits for programs would starve the thread pool.
    // Gives the results in the order of the items. After a failure, no further item starts.
    public static IEnumerable<TResult> Run<TItem, TResult>(
        IEnumerable<TItem> items,
        int atOnce,
        Func<TItem, TResult> work)
    {
        List<Task<TResult>> all = items.Select(item => new Task<TResult>(() => work(item))).ToList();
        ConcurrentQueue<Task<TResult>> waiting = new ConcurrentQueue<Task<TResult>>(all);
        List<Thread> threads = Enumerable.Range(0, atOnce)
            .Select(_ => new Thread(() => RunWaiting(waiting)))
            .ToList();
        threads.ForEach(thread => thread.Start());
        try
        {
            foreach (Task<TResult> task in all)
            {
                yield return task.GetAwaiter().GetResult();
            }
        }
        finally
        {
            waiting.Clear();
            threads.ForEach(thread => thread.Join());
        }
    }

    private static void RunWaiting<TResult>(ConcurrentQueue<Task<TResult>> waiting)
    {
        while (waiting.TryDequeue(out Task<TResult>? task))
        {
            task.RunSynchronously();
            if (task.IsFaulted)
            {
                waiting.Clear();
            }
        }
    }
}
