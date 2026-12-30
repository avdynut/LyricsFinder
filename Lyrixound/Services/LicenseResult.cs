namespace Lyrixound.Services;

public enum LicenseResult
{
    Success,
    AlreadyOwned,
    Restored,
    Cancelled,
    Failed,
    StoreUnavailable,
    NotFound,
    LicenseUnverified,
    LicenseMismatch
}
