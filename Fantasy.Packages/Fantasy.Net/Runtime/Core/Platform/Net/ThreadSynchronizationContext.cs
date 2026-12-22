#if FANTASY_NET
using System;
using System.Collections.Concurrent;
using System.Threading;

#pragma warning disable CS8765
#pragma warning disable CS8601
#pragma warning disable CS8618

namespace Fantasy;

/// <summary>
/// 线程的同步上下文
/// </summary>
public sealed class ThreadSynchronizationContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _queue = new();

    /// <summary>
    /// 是否还有排着没执行的逻辑
    /// </summary>
    internal bool HasPending => !_queue.IsEmpty;

    /// <summary>
    /// 执行调用这一刻已经排着的逻辑，执行期间新投递的留给下一次调用。
    /// 所以 Scene 再忙，每一圈也都轮得到定时器和各个 UpdateSystem。
    /// </summary>
    public void Update()
    {
        for (var remaining = _queue.Count; remaining > 0 && _queue.TryDequeue(out var actionHandler); remaining--)
        {
            try
            {
                actionHandler();
            }
            catch (Exception e)
            {
                Log.Error(e);
            }
        }
    }
        
    /// <summary>
    /// 投递一个逻辑到当前上下文
    /// </summary>
    /// <param name="callback"></param>
    /// <param name="state"></param>
    public override void Post(SendOrPostCallback callback, object state)
    {
        Post(() => callback(state));
    }
        
    /// <summary>
    /// 投递一个逻辑到当前上下文
    /// </summary>
    /// <param name="action"></param>
    public void Post(Action action)
    {
        _queue.Enqueue(action);
    }
}
#endif