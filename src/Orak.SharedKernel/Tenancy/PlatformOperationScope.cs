namespace Orak.SharedKernel.Tenancy;

public sealed class PlatformOperationScope : IPlatformOperationScope
{
    private int _depth;

    public bool IsActive => _depth > 0;

    public IDisposable Begin()
    {
        _depth++;
        return new Scope(this);
    }

    private sealed class Scope(PlatformOperationScope owner) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                owner._depth--;
                _disposed = true;
            }
        }
    }
}
