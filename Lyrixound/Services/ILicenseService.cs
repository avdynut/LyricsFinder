using System;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public interface ILicenseService : IProEntitlementService
{
    bool LastRefreshSucceeded { get; }

    Task RefreshAsync();

    /// <param name="ownerWindowHandle">
    /// HWND of the owner window for the Store purchase dialog (required for packaged WPF).
    /// </param>
    /// <param name="source">Where the purchase was started, for example the paywall placement.</param>
    /// <param name="paywallId">Identifier shared by the paywall and purchase events.</param>
    Task<LicenseResult> PurchaseAsync(IntPtr ownerWindowHandle, string source, string paywallId = null);

    Task<LicenseResult> RestoreAsync(string source = "restore", string paywallId = null);

    void StartWatching();
}
