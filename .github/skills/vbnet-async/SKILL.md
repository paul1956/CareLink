---
name: vbnet-async
description: Asynchronous programming, cancellation, and threading in Visual Basic .NET.
---

# Asynchronous Visual Basic .NET

## Choose the correct contract

- Inspect target frameworks and existing asynchronous conventions. Prefer `Async Function ... As Task` or `Task(Of T)` for awaitable operations. Reserve `Async Sub` for event handlers or contracts that require a `Sub`.
- Use `Await` for asynchronous I/O. Use `Task.Run` for suitable CPU-bound work when offloading is useful, not as a substitute for an available asynchronous I/O API.
- Avoid blocking on tasks with `.Result`, `.Wait()` or `GetAwaiter().GetResult()` inside asynchronous flows, especially on UI or request threads. Await tasks and preserve asynchronous exception propagation.
- Return an existing task directly when no additional asynchronous work, cleanup or exception handling is needed. Do not remove `Await` when doing so would change the lifetime of a `Using` block or exception-handling scope.

## Cancellation and lifetime

- Accept and propagate `CancellationToken` when the operation supports cancellation. Check it at sensible boundaries for CPU-bound loops; do not silently swallow `OperationCanceledException`.
- Distinguish cancellation from faults and timeouts. Dispose owned `CancellationTokenSource` instances after operations have finished using them; do not dispose a caller-owned source.
- Use `Try ... Finally` or `Using` for cleanup. For synchronization with `SemaphoreSlim`, release only after a successful acquisition; never use `Await` inside `SyncLock`.
- Observe all started tasks. For concurrent independent work use `Task.WhenAll` when appropriate, bound concurrency for large workloads, and account for partial failure and cancellation.

## Synchronization context

- In reusable libraries, use `ConfigureAwait(False)` when no caller context is needed and when consistent with project conventions. It does not force execution onto a background thread, and it does not make an operation thread-safe.
- In Windows Forms or WPF UI code, preserve the UI synchronization context when subsequent code touches controls. When context is not guaranteed, marshal to the owning UI thread using a framework-compatible mechanism (`Control.BeginInvoke`/`Invoke`, or WPF `Dispatcher`). Do not access disposed controls or update UI directly from a worker thread.
- Use synchronization for shared mutable data. Avoid holding locks across asynchronous waits and avoid unbounded fire-and-forget operations.

## Example: context-independent library method

```vb
Public Shared Async Function ReadTextAsync(
    reader As TextReader,
    cancellationToken As CancellationToken
) As Task(Of String)
    If reader Is Nothing Then Throw New ArgumentNullException(NameOf(reader))
    cancellationToken.ThrowIfCancellationRequested()
    Dim text As String = Await reader.ReadToEndAsync().ConfigureAwait(False)
    cancellationToken.ThrowIfCancellationRequested()
    Return text
End Function
```

This example does not cancel the underlying read on frameworks where the overload lacks a token. Prefer the cancellation-aware overload when the target framework supports it. The reader is borrowed, not disposed here.

## Verify

Test completion, cancellation before and during work, exceptions, cleanup, and concurrency limits. Avoid relying on arbitrary sleeps or a particular continuation thread. Use bounded waits for tests that exercise asynchronous coordination.

## References

- https://learn.microsoft.com/dotnet/visual-basic/programming-guide/concepts/async/
- https://learn.microsoft.com/dotnet/standard/threading/cancellation-in-managed-threads
- https://learn.microsoft.com/dotnet/api/system.threading.tasks.task.configureawait