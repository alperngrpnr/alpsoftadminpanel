using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace AlpSoftAdminPanel
{
    public partial class MainWindow : Window
    {
        // Bağlantı dizesini merkezi bir yere aldık
        private readonly string connStr = "Server=91.247.168.204;Database=alpsoftservistakip;User Id=sa;Password=Alperengurpinar4160552009;TrustServerCertificate=True;";

        public MainWindow()
        {
            InitializeComponent();
            _ = RefreshGrid(); // Açılışta listeyi doldur
        }

        // Tablo için veri modeli
        public class LicenseRecord
        {
            public string LicenseKey { get; set; }
            public string Email { get; set; }
            public int UserCount { get; set; }
            public DateTime ExpireDate { get; set; }
            public bool IsUsed { get; set; }
        }

        // Lisans Anahtarı Üretme Metodu
        private string GenerateLicenseKey()
        {
            string guid = Guid.NewGuid().ToString("N").ToUpper();
            return $"{guid.Substring(0, 8)}-{guid.Substring(8, 8)}";
        }

        // Veritabanından verileri çeken metod
        private async Task RefreshGrid()
        {
            try
            {
                var list = new List<LicenseRecord>();
                string appType = "Uygulama"; // Default
                if (cmbAppType != null && cmbAppType.SelectedIndex == 1)
                {
                    appType = "Stok";
                }

                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    await conn.OpenAsync();

                    // Stok tablosunu otomatik oluştur (eğer yoksa)
                    string createTableQuery = @"
                    IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='StockLicenses' and xtype='U')
                    CREATE TABLE StockLicenses (
                        Id INT PRIMARY KEY IDENTITY(1,1),
                        LicenseKey NVARCHAR(50) NOT NULL,
                        Email NVARCHAR(100) NOT NULL,
                        CreatedAt DATETIME NOT NULL,
                        ExpireDate DATETIME NOT NULL,
                        UserCount INT NOT NULL,
                        IsUsed BIT NOT NULL
                    )";
                    using (SqlCommand createCmd = new SqlCommand(createTableQuery, conn))
                    {
                        await createCmd.ExecuteNonQueryAsync();
                    }

                    string query = appType == "Stok" 
                        ? "SELECT LicenseKey, Email, UserCount, ExpireDate, IsUsed FROM StockLicenses ORDER BY CreatedAt DESC"
                        : "SELECT LicenseKey, Email, UserCount, ExpireDate, IsUsed FROM Licenses ORDER BY CreatedAt DESC";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                list.Add(new LicenseRecord
                                {
                                    LicenseKey = reader.GetString(0),
                                    Email = reader.GetString(1),
                                    UserCount = reader.GetInt32(2),
                                    ExpireDate = reader.GetDateTime(3),
                                    IsUsed = reader.GetBoolean(4)
                                });
                            }
                        }
                    }
                }
                dgLicenses.ItemsSource = list;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Liste yüklenemedi: " + ex.Message);
            }
        }

        // Gönder Butonu Tetikleyicisi
        private async void BtnGonder_Click(object sender, RoutedEventArgs e)
        {
            string email = txtEmail.Text.Trim();

            string appType = cmbAppType.SelectedIndex == 1 ? "Stok" : "Uygulama";

            string userCountStr = txtUserCount.Text.Trim();
            int userCount = 1;

            if (appType == "Uygulama" && !int.TryParse(userCountStr, out userCount))
            {
                lblStatus.Foreground = System.Windows.Media.Brushes.Red;
                lblStatus.Text = "HATA: Kullanıcı sayısını kontrol edin!";
                return;
            }

            if (string.IsNullOrEmpty(email))
            {
                lblStatus.Foreground = System.Windows.Media.Brushes.Red;
                lblStatus.Text = "HATA: Mail alanını kontrol edin!";
                return;
            }

            // ComboBox'tan seçilen ayı belirle
            int selectedMonths = 12;
            if (cmbPeriod.SelectedIndex == 1) selectedMonths = 24;
            else if (cmbPeriod.SelectedIndex == 2) selectedMonths = 36;

            btnGonder.IsEnabled = false;
            lblStatus.Foreground = System.Windows.Media.Brushes.Blue;
            lblStatus.Text = "İşlem yapılıyor...";

            string licenseKey = GenerateLicenseKey();
            DateTime expireDate = DateTime.Now.AddMonths(selectedMonths);

            // Veritabanına kaydet
            bool dbResult = await SaveToDatabase(licenseKey, email, userCount, expireDate, appType);

            if (dbResult)
            {
                // E-posta gönder
                bool mailResult = await SendEmail(email, licenseKey, userCount, selectedMonths, appType);

                if (mailResult)
                {
                    lblStatus.Foreground = System.Windows.Media.Brushes.Green;
                    lblStatus.Text = "BAŞARILI: Lisans ve Mail gönderildi.";
                    await RefreshGrid(); // Tabloyu güncelle
                }
                else
                {
                    lblStatus.Foreground = System.Windows.Media.Brushes.Orange;
                    lblStatus.Text = "Lisans kaydedildi ancak Mail gönderilemedi!";
                }
            }
            else
            {
                lblStatus.Foreground = System.Windows.Media.Brushes.Red;
                lblStatus.Text = "Veritabanı hatası!";
            }

            btnGonder.IsEnabled = true;
        }

        // Veritabanı Kayıt Metodu
        private async Task<bool> SaveToDatabase(string key, string email, int count, DateTime exDate, string appType)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    await conn.OpenAsync();
                    string tableName = appType == "Stok" ? "StockLicenses" : "Licenses";
                    string query = $"INSERT INTO {tableName} (LicenseKey, Email, CreatedAt, ExpireDate, UserCount, IsUsed) VALUES (@k, @e, @c, @ex, @u, 0)";
                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@k", key);
                        cmd.Parameters.AddWithValue("@e", email);
                        cmd.Parameters.AddWithValue("@c", DateTime.Now);
                        cmd.Parameters.AddWithValue("@ex", exDate);
                        cmd.Parameters.AddWithValue("@u", count);
                        await cmd.ExecuteNonQueryAsync();
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        // Mail Gönderme Metodu
        private async Task<bool> SendEmail(string targetEmail, string key, int count, int month, string appType)
        {
            try
            {
                var smtpClient = new SmtpClient("smtp.gmail.com")
                {
                    Port = 587,
                    Credentials = new NetworkCredential("alpsoft41@gmail.com", "swxk pmkc pcnc iukg"),
                    EnableSsl = true,
                };

                string appName = appType == "Stok" ? "Stok Takip Sistemi" : "Servis Takip Sistemi";
                string userCountText = appType == "Stok" ? "Sınırsız (Stok Takibi)" : $"{count} Kişi";

                var mailMessage = new MailMessage
                {
                    From = new MailAddress("alpsoft41@gmail.com", "AlpSoft Yazılım"),
                    Subject = $"AlpSoft {appName} - Lisans Anahtarınız Hazır!",
                    IsBodyHtml = true,
                    Body = $@"
                    <div style='background-color: #1a1a1a; padding: 40px; font-family: Segoe UI, Arial; color: #ffffff; border-radius: 15px; max-width: 500px;'>
                        <div style='border-left: 5px solid #f1c40f; padding-left: 20px; margin-bottom: 30px;'>
                            <h1 style='color: #f1c40f; margin: 0; font-size: 28px; letter-spacing: 2px;'>ALPSOFT</h1>
                            <p style='margin: 0; color: #888;'>{appName}</p>
                        </div>
                        <p style='font-size: 16px;'>Merhaba, satın aldığınız lisans bilgileri aşağıdadır:</p>
                        <div style='background-color: #f1c40f; color: #1a1a1a; padding: 20px; text-align: center; border-radius: 8px; margin: 25px 0;'>
                            <span style='display: block; font-size: 12px; font-weight: bold; margin-bottom: 5px;'>LİSANS ANAHTARI</span>
                            <span style='font-size: 24px; font-weight: bold; letter-spacing: 3px;'>{key}</span>
                        </div>
                        <div style='background-color: #262626; padding: 15px; border-radius: 8px; border: 1px solid #333;'>
                            <p style='margin: 5px 0;'>👤 <b>Kullanıcı Limiti:</b> {userCountText}</p>
                            <p style='margin: 5px 0;'>📅 <b>Lisans Süresi:</b> {month} Ay</p>
                            <p style='margin: 5px 0;'>✅ <b>Durum:</b> Aktif Edilmeye Hazır</p>
                        </div>
                        <p style='font-size: 12px; color: #666; margin-top: 30px; text-align: center;'>
                            Bu anahtarı uygulama içindeki aktivasyon ekranına girerek kullanabilirsiniz.<br>
                            © 2026 AlpSoft Yazılım Teknolojileri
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

        // Pencere İşlemleri
        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }
    }
}