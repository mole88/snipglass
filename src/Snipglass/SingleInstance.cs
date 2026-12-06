namespace Snipglass;

internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Snipglass.SingleInstance.Mutex";
    private const string EventName = @"Local\Snipglass.SingleInstance.ShowSettings";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _event;
    private readonly CancellationTokenSource _cts = new();

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsFirstInstance = createdNew;
        _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public bool IsFirstInstance { get; }

    public void SignalFirstInstance() => _event.Set();

    public void ListenForActivation(Action onActivate)
    {
        var thread = new Thread(() =>
        {
            while (!_cts.IsCancellationRequested)
            {
                var index = WaitHandle.WaitAny([_event, _cts.Token.WaitHandle]);
                if (index == 0)
                {
                    onActivate();
                }
                else
                {
                    return;
                }
            }
        })
        {
            IsBackground = true,
            Name = "Snipglass.ActivationListener"
        };
        thread.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (IsFirstInstance)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _event.Dispose();
        _cts.Dispose();
    }
}
