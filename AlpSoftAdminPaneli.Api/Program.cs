using System.Net;
using System.Net.Mail;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowAll");
// app.UseHttpsRedirection(); // Bunu pasif yapmalýsýn

app.MapGet("/api/licenses", async (IConfiguration configuration) =>
{
    var connectionString = configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return Results.Problem("Connection string is missing.", statusCode: 500);
    }

    var list = new List<LicenseRecordDto>();

    await using var conn = new SqlConnection(connectionString);
    await conn.OpenAsync();

    const string query = "SELECT LicenseKey, Email, UserCount, ExpireDate, IsUsed FROM Licenses ORDER BY CreatedAt DESC";
    await using var cmd = new SqlCommand(query, conn);
    await using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        list.Add(new LicenseRecordDto
        {
            LicenseKey = reader.GetString(0),
            Email = reader.GetString(1),
            UserCount = reader.GetInt32(2),
            ExpireDate = reader.GetDateTime(3),
            IsUsed = reader.GetBoolean(4)
        });
    }

    return Results.Ok(list);
});

app.MapPost("/api/licenses/send", async (SendLicenseRequest request, IConfiguration configuration) =>
{
    if (string.IsNullOrWhiteSpace(request.Email) || request.UserCount <= 0)
    {
        return Results.BadRequest(new ApiResult(false, "Geçersiz istek."));
    }

    var selectedMonths = request.Months is 24 or 36 ? request.Months : 12;
    var licenseKey = GenerateLicenseKey();
    var expireDate = DateTime.Now.AddMonths(selectedMonths);

    var connectionString = configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return Results.Problem("Connection string is missing.", statusCode: 500);
    }

    await using (var conn = new SqlConnection(connectionString))
    {
        await conn.OpenAsync();

        const string insert = "INSERT INTO Licenses (LicenseKey, Email, CreatedAt, ExpireDate, UserCount, IsUsed) VALUES (@k, @e, @c, @ex, @u, 0)";
        await using var cmd = new SqlCommand(insert, conn);
        cmd.Parameters.AddWithValue("@k", licenseKey);
        cmd.Parameters.AddWithValue("@e", request.Email.Trim());
        cmd.Parameters.AddWithValue("@c", DateTime.Now);
        cmd.Parameters.AddWithValue("@ex", expireDate);
        cmd.Parameters.AddWithValue("@u", request.UserCount);
        await cmd.ExecuteNonQueryAsync();
    }

    var mailOk = await SendEmailAsync(configuration, request.Email.Trim(), licenseKey, request.UserCount, selectedMonths);
    var message = mailOk
        ? "BAÞARILI: Lisans ve mail gönderildi."
        : "Lisans kaydedildi ancak mail gönderilemedi.";

    return Results.Ok(new SendLicenseResponse(true, message, licenseKey, expireDate, mailOk));
});

app.Run();

static string GenerateLicenseKey()
{
    var guid = Guid.NewGuid().ToString("N").ToUpperInvariant();
    return $"{guid.Substring(0, 8)}-{guid.Substring(8, 8)}";
}

static async Task<bool> SendEmailAsync(IConfiguration configuration, string targetEmail, string key, int count, int month)
{
    var smtpHost = configuration["Smtp:Host"];
    var smtpUser = configuration["Smtp:User"];
    var smtpPass = configuration["Smtp:Password"];
    var fromEmail = configuration["Smtp:FromEmail"];
    var fromName = configuration["Smtp:FromName"] ?? "AlpSoft Yazýlým";

    if (string.IsNullOrWhiteSpace(smtpHost) ||
        string.IsNullOrWhiteSpace(smtpUser) ||
        string.IsNullOrWhiteSpace(smtpPass) ||
        string.IsNullOrWhiteSpace(fromEmail))
    {
        return false;
    }

    try
    {
        using var smtpClient = new SmtpClient(smtpHost)
        {
            Port = int.TryParse(configuration["Smtp:Port"], out var port) ? port : 587,
            Credentials = new NetworkCredential(smtpUser, smtpPass),
            EnableSsl = true,
        };

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Subject = "AlpSoft Servis Takip - Lisans Anahtarýnýz Hazýr!",
            IsBodyHtml = true,
            Body = $@"
                    <div style='background-color: #1a1a1a; padding: 40px; font-family: Segoe UI, Arial; color: #ffffff; border-radius: 15px; max-width: 500px;'>
                        <div style='border-left: 5px solid #f1c40f; padding-left: 20px; margin-bottom: 30px;'>
                            <h1 style='color: #f1c40f; margin: 0; font-size: 28px; letter-spacing: 2px;'>ALPSOFT</h1>
                            <p style='margin: 0; color: #888;'>Servis Takip Sistemi</p>
                        </div>
                        <p style='font-size: 16px;'>Merhaba, satýn aldýðýnýz lisans bilgileri aþaðýdadýr:</p>
                        <div style='background-color: #f1c40f; color: #1a1a1a; padding: 20px; text-align: center; border-radius: 8px; margin: 25px 0;'>
                            <span style='display: block; font-size: 12px; font-weight: bold; margin-bottom: 5px;'>LÝSANS ANAHTARI</span>
                            <span style='font-size: 24px; font-weight: bold; letter-spacing: 3px;'>{key}</span>
                        </div>
                        <div style='background-color: #262626; padding: 15px; border-radius: 8px; border: 1px solid #333;'>
                            <p style='margin: 5px 0;'>?? <b>Kullanýcý Limiti:</b> {count} Kiþi</p>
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
    catch
    {
        return false;
    }
}

public sealed class LicenseRecordDto
{
    public string LicenseKey { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int UserCount { get; set; }
    public DateTime ExpireDate { get; set; }
    public bool IsUsed { get; set; }
}

public sealed record SendLicenseRequest(string Email, int UserCount, int Months);

public sealed record SendLicenseResponse(bool Success, string Message, string LicenseKey, DateTime ExpireDate, bool MailSent);

public sealed record ApiResult(bool Success, string Message);
