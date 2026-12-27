using System.Collections.Concurrent;

namespace Tools;

internal static class SideBySide
{
    // Threads of its own: work that waits for programs would hold the few threads of the thread pool.
    public static IEnumerable<TResult> Run<TItem, TResult>(
        IEnumerable<TItem> items,
        int atOnce,
        Func<TItem, TResult> work)
    {
        List<Task<TResult>> tasks = items.Select(item => new Task<TResult>(() => work(item))).ToList();
        ConcurrentQueue<Task<TResult>> waiting = new ConcurrentQueue<Task<TResult>>(tasks);
        List<Thread> threads = Enumerable.Range(0, Math.Min(atOnce, tasks.Count))
            .Select(_ => new Thread(() => RunWaiting(waiting)))
            .ToList();
        foreach (Thread thread in threads)
        {
            thread.Start();
        }

        try
        {
            foreach (Task<TResult> task in tasks)
            {
                yield return task.GetAwaiter().GetResult();
            }
        }
        finally
        {
            waiting.Clear();
            foreach (Thread thread in threads)
            {
                thread.Join();
            }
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
