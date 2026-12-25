using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Windows.Foundation;

namespace IslaFlotante
{
    /// Permite usar "await" con las operaciones asíncronas de Windows.
    static class AsyncBridge
    {
        public static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> operation)
        {
            var source = new TaskCompletionSource<T>();
            operation.Completed = (op, status) =>
            {
                if (status == AsyncStatus.Completed) source.TrySetResult(op.GetResults());
                else if (status == AsyncStatus.Error) source.TrySetException(op.ErrorCode);
                else source.TrySetCanceled();
            };
            return source.Task.GetAwaiter();
        }
    }
}
