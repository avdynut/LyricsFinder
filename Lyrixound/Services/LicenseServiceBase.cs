using Lyrixound.Configuration;
using Lyrixound.Core.Licensing;
using System;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public abstract class LicenseServiceBase : ILicenseService
{
    private readonly Settings _settings;
    private readonly LicenseRefreshGate _refreshGate = new();
    private bool _isPro;

    protected LicenseServiceBase(Settings settings)
    {
        _settings = settings;
        _isPro = settings.CachedIsPro ?? false;
    }

    public bool IsPro => _isPro;

    public bool LastRefreshSucceeded { get; protected set; }

    public event EventHandler EntitlementChanged;

    public Task RefreshAsync() => _refreshGate.RunAsync(_ => RefreshCoreAsync());

    public abstract Task<LicenseResult> PurchaseAsync(IntPtr ownerWindowHandle, string source, string paywallId = null);

    public abstract Task<LicenseResult> RestoreAsync(string source = "restore", string paywallId = null);

    public virtual void StartWatching()
    {
    }

    protected abstract Task RefreshCoreAsync();

    protected void SetIsPro(bool isPro)
    {
        LastRefreshSucceeded = true;

        if (_isPro == isPro)
        {
            TouchLicenseCheck();
            return;
        }

        _isPro = isPro;
        _settings.CachedIsPro = isPro;
        _settings.LicenseCheckedAt = DateTime.UtcNow;
        _settings.Save();
        EntitlementChanged?.Invoke(this, EventArgs.Empty);
    }

    protected void TouchLicenseCheck()
    {
        _settings.LicenseCheckedAt = DateTime.UtcNow;
        _settings.Save();
    }

    protected DateTime? GetLicenseCheckedAt() => _settings.LicenseCheckedAt;

    protected void MarkRefreshFailed()
    {
        LastRefreshSucceeded = false;
        TouchLicenseCheck();
    }
}
