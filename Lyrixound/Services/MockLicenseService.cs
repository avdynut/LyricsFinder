using Lyrixound.Configuration;
using System;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public interface IMockLicenseService : ILicenseService
{
    bool SimulatePro { get; set; }
}

public class MockLicenseService : LicenseServiceBase, IMockLicenseService
{
    private readonly Settings _settings;

    public MockLicenseService(Settings settings) : base(settings)
    {
        _settings = settings;
        // Debug sessions always start as the free version so paywall flows can be tested.
        _settings.DevSimulatePro = false;
        _settings.Save();
        SetIsPro(false);
    }

    public bool SimulatePro
    {
        get => _settings.DevSimulatePro;
        set
        {
            _settings.DevSimulatePro = value;
            _settings.Save();
            SetIsPro(value);
        }
    }

    protected override Task RefreshCoreAsync()
    {
        SetIsPro(_settings.DevSimulatePro);
        return Task.CompletedTask;
    }

    public override Task<LicenseResult> PurchaseAsync(IntPtr ownerWindowHandle, string source, string paywallId = null)
    {
        SimulatePro = true;
        return Task.FromResult(LicenseResult.Success);
    }

    public override Task<LicenseResult> RestoreAsync(string source = "restore", string paywallId = null)
    {
        SetIsPro(_settings.DevSimulatePro);
        return Task.FromResult(_settings.DevSimulatePro ? LicenseResult.Restored : LicenseResult.NotFound);
    }
}
