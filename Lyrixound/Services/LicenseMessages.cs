namespace Lyrixound.Services;

public static class LicenseMessages
{
    public const string PurchaseSuccess = "Pro is unlocked. Enjoy your lyrics.";
    public const string AlreadyOwned = "You already support Lyrixound on this account. Thank you!";
    public const string Restored = "Your previous Pro purchase has been restored.";
    public const string NotFound = "We couldn't find a Pro purchase for this Microsoft account. Check that Microsoft Store is signed in to the account you used, then try again.";
    public const string PurchaseFailed = "The purchase didn't go through. Check your connection and Microsoft Store, then try again or restore your purchase.";
    public const string StoreUnavailable = "Microsoft Store is not available in this build.";
    public const string LicenseUnverified = "The purchase went through, but Lyrixound could not confirm the license yet. Check your connection, then restore your purchase.";
    public const string LicenseMismatch = "Microsoft Store reported a purchase, but Pro is not active on this account yet. Try Restore purchase, or email support.";
    public const string RestoreFailed = "Lyrixound could not check Microsoft Store just now. Check your connection and try Restore purchase again.";

    public static string For(LicenseResult result) => result switch
    {
        LicenseResult.Success => PurchaseSuccess,
        LicenseResult.AlreadyOwned => AlreadyOwned,
        LicenseResult.Restored => Restored,
        LicenseResult.Cancelled => null,
        LicenseResult.NotFound => NotFound,
        LicenseResult.StoreUnavailable => StoreUnavailable,
        LicenseResult.LicenseUnverified => LicenseUnverified,
        LicenseResult.LicenseMismatch => LicenseMismatch,
        _ => PurchaseFailed
    };
}
