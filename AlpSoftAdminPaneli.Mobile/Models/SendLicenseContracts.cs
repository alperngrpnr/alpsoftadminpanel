namespace AlpSoftAdminPaneli.Mobile.Models;

public sealed record SendLicenseRequest(string Email, int UserCount, int Months, string AppType);

public sealed record SendLicenseResponse(bool Success, string Message, string LicenseKey, DateTime ExpireDate, bool MailSent);
