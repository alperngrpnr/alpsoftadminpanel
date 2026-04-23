using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Mail;
using AlpSoftAdminPaneli.Mobile.Models;
using Microsoft.Data.SqlClient;

namespace AlpSoftAdminPaneli.Mobile.Services;

public sealed class SqlLicenseService
{
    private const string ConnectionString = "Server=91.247.168.204,1433;Database=alpsoftservistakip;User Id=sa;Password=Alperengurpinar4160552009;TrustServerCertificate=True;Encrypt=False;Connect Timeout=30;";

    public async Task<List<LicenseRecordDto>> GetLicensesAsync(string appType = "Uygulama")
    {
        var list = new List<LicenseRecordDto>();
        try
        {
            using var conn = new SqlConnection(ConnectionString);
            await conn.OpenAsync();

            string tableName = appType == "Stok" ? "StockLicenses" : "Licenses";
            string query = $"SELECT LicenseKey, Email, UserCount, ExpireDate, IsUsed FROM {tableName} ORDER BY CreatedAt DESC";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(new LicenseRecordDto
                {
                    LicenseKey = reader.IsDBNull(0) ? string.Empty : reader.GetString(0),
                    Email = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    UserCount = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                    ExpireDate = reader.IsDBNull(3) ? DateTime.MinValue : reader.GetDateTime(3),
                    IsUsed = !reader.IsDBNull(4) && reader.GetBoolean(4)
                });
            }
        }
        catch (Exception ex)
        {
            var baseMessage = ex.GetBaseException().Message;
            System.Diagnostics.Debug.WriteLine($"SQL Hatasý (Get): {baseMessage}");
            throw new InvalidOperationException($"SQL baðlantýsý kurulamadý: {baseMessage}", ex);
        }
        return list;
    }

    public async Task<SendLicenseResponse> SendLicenseAsync(SendLicenseRequest request)
    {
        var selectedMonths = request.Months is 24 or 36 ? request.Months : 12;
        var licenseKey = GenerateLicenseKey();
        var expireDate = DateTime.Now.AddMonths(selectedMonths);

        try
        {
            using (var conn = new SqlConnection(ConnectionString))
            {
                await conn.OpenAsync();

                string tableName = request.AppType == "Stok" ? "StockLicenses" : "Licenses";
                string insert = $"INSERT INTO {tableName} (LicenseKey, Email, CreatedAt, ExpireDate, UserCount, IsUsed) VALUES (@k, @e, @c, @ex, @u, 0)";
                using var cmd = new SqlCommand(insert, conn);
                cmd.Parameters.AddWithValue("@k", licenseKey);
                cmd.Parameters.AddWithValue("@e", request.Email.Trim());
                cmd.Parameters.AddWithValue("@c", DateTime.Now);
                cmd.Parameters.AddWithValue("@ex", expireDate);
                cmd.Parameters.AddWithValue("@u", request.UserCount);
                await cmd.ExecuteNonQueryAsync();
            }

            var mailOk = await SendEmailAsync(request.Email.Trim(), licenseKey, request.UserCount, selectedMonths, request.AppType);
            var message = mailOk ? "BAÞARILI: Lisans ve mail gönderildi." : "Lisans kaydedildi ancak mail gönderilemedi.";

            return new SendLicenseResponse(true, message, licenseKey, expireDate, mailOk);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SQL Hatasý (Send): {ex.Message}");
            return new SendLicenseResponse(false, $"Hata: {ex.Message}", string.Empty, DateTime.MinValue, false);
        }
    }

    private string GenerateLicenseKey()
    {
        var guid = Guid.NewGuid().ToString("N").ToUpperInvariant();
        return $"{guid.Substring(0, 8)}-{guid.Substring(8, 8)}";
    }

    private async Task<bool> SendEmailAsync(string targetEmail, string key, int count, int month, string appType)
    {
        try
        {
            using var smtpClient = new SmtpClient("smtp.gmail.com")
            {
                Port = 587,
                Credentials = new NetworkCredential("alpsoft41@gmail.com", "czyv spkd lcer imna"),
                EnableSsl = true,
            };

            string appName = appType == "Stok" ? "Stok Takip Sistemi" : "Servis Takip Sistemi";
            string userCountText = appType == "Stok" ? "Sýnýrsýz (Stok Takibi)" : $"{count} Kiþi";

            using var mailMessage = new MailMessage
            {
                From = new MailAddress("alpsoft41@gmail.com", "AlpSoft Yazýlým"),
                Subject = $"AlpSoft {appName} - Lisans Anahtarýnýz Hazýr!",
                IsBodyHtml = true,
                Body = $@"
                    <div style='background-color: #1a1a1a; padding: 40px; font-family: Segoe UI, Arial; color: #ffffff; border-radius: 15px; max-width: 500px;'>
                        <div style='border-left: 5px solid #f1c40f; padding-left: 20px; margin-bottom: 30px;'>
                            <h1 style='color: #f1c40f; margin: 0; font-size: 28px; letter-spacing: 2px;'>ALPSOFT</h1>
                            <p style='margin: 0; color: #888;'>{appName}</p>
                        </div>
                        <p style='font-size: 16px;'>Merhaba, satýn aldýðýnýz lisans bilgileri aþaðýdadýr:</p>
                        <div style='background-color: #f1c40f; color: #1a1a1a; padding: 20px; text-align: center; border-radius: 8px; margin: 25px 0;'>
                            <span style='display: block; font-size: 12px; font-weight: bold; margin-bottom: 5px;'>LÝSANS ANAHTARI</span>
                            <span style='font-size: 24px; font-weight: bold; letter-spacing: 3px;'>{key}</span>
                        </div>
                        <div style='background-color: #262626; padding: 15px; border-radius: 8px; border: 1px solid #333;'>
                            <p style='margin: 5px 0;'>?? <b>Kullanýcý Limiti:</b> {userCountText}</p>
                            <p style='margin: 5px 0;'>?? <b>Lisans Süresi:</b> {month} Ay</p>
                            <p style='margin: 5px 0;'>? <b>Durum:</b> Aktif Edilmeye Hazýr</p>
                        </div>
                        <p style='font-size: 12px; color: #666; margin-top: 30px; text-align: center;'>
                            Bu anahtarý uygulama içindeki aktivasyon ekranýna girerek kullanabilirsiniz.<br>
                            © 2026 AlpSoft Yazýlým Teknolojileri
                        </p>
                    </div>"
            };

            mailMessage.To.Add(targetEmail);
            await smtpClient.SendMailAsync(mailMessage);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Mail Hatasý: {ex.Message}");
            return false;
        }
    }
}
