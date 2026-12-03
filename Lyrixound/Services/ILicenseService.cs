using System;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public interface ILicenseService : IProEntitlementService
{
    Task RefreshAsync();

    /// <param name="ownerWindowHandle">
    /// HWND of the owner window for the Store purchase dialog (required for packaged WPF).
    /// </param>
    /// <param name="source">Where the purchase was started, for example the paywall placement.</param>
    Task<LicenseResult> PurchaseAsync(IntPtr ownerWindowHandle, string source);

    Task<LicenseResult> RestoreAsync();
}
