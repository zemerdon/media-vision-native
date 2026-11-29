using System;
using System.Threading;

namespace MediaVision.Core.Backup
{
    // Per-operation callback; never stored in shared manager settings.
    // An import never depends on a browser connection to finish.
    public static class NativeImportProgressContext
    {
        private static readonly AsyncLocal<Action<string, int>> Listener = new();

        public static IDisposable Subscribe(Action<string, int> callback)
        {
            var previous = Listener.Value;
            Listener.Value = callback;
            return new Restore(() => Listener.Value = previous);
        }

        public static void Report(string stage, int approximatePercent)
        {
            Listener.Value?.Invoke(stage, approximatePercent);
        }

        private sealed class Restore : IDisposable
        {
            private readonly Action _restore;
            public Restore(Action restore) => _restore = restore;
            public void Dispose() => _restore();
        }
    }
}
