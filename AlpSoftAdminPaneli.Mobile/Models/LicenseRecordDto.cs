namespace AlpSoftAdminPaneli.Mobile.Models;

public sealed class LicenseRecordDto
{
    public string LicenseKey { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int UserCount { get; set; }
    public DateTime ExpireDate { get; set; }
    public bool IsUsed { get; set; }
}
