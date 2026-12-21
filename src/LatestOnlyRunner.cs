using System;
using System.Threading;
using System.Threading.Tasks;

namespace HideTrayIconPlus
{
    public sealed class LatestOnlyResult<T>
    {
        public T Value { get; private set; }
        public bool IsCurrent { get; private set; }
        public int RequestId { get; private set; }

        public LatestOnlyResult(T value, bool isCurrent, int requestId)
        {
            Value = value;
            IsCurrent = isCurrent;
            RequestId = requestId;
        }
    }

    public sealed class LatestOnlyRunner
    {
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private int generation;

        public async Task<LatestOnlyResult<T>> Run<T>(Func<Task<T>> operation)
        {
            if (operation == null) throw new ArgumentNullException("operation");
            int request = Interlocked.Increment(ref generation);
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (request != Volatile.Read(ref generation)) return new LatestOnlyResult<T>(default(T), false, request);
                T value = await operation().ConfigureAwait(false);
                return new LatestOnlyResult<T>(value, request == Volatile.Read(ref generation), request);
            }
            finally
            {
                gate.Release();
            }
        }
    }
}
