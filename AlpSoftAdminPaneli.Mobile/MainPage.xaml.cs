using System.Collections.ObjectModel;
using AlpSoftAdminPaneli.Mobile.Models;
using AlpSoftAdminPaneli.Mobile.Services;

namespace AlpSoftAdminPaneli.Mobile;

public partial class MainPage : ContentPage
{
   private readonly SqlLicenseService _sqlService;

	public ObservableCollection<LicenseRecordDto> Licenses { get; } = new();

 public MainPage(SqlLicenseService sqlService)
	{
		InitializeComponent();
     _sqlService = sqlService;
		BindingContext = this;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		await LoadLicensesAsync();
	}

	private async void OnSendClicked(object? sender, EventArgs e)
	{
		var appType = AppTypePicker.SelectedIndex == 1 ? "Stok" : "Uygulama";

		int userCount = 1;
		if (appType == "Uygulama" && !int.TryParse(UserCountEntry.Text?.Trim(), out userCount))
		{
			SetStatus("HATA: Kullanıcı sayısını kontrol edin.", Colors.Red);
			return;
		}

		if (string.IsNullOrWhiteSpace(EmailEntry.Text))
		{
			SetStatus("HATA: E-posta boş olamaz.", Colors.Red);
			return;
		}

		var months = PeriodPicker.SelectedIndex switch
		{
			1 => 24,
			2 => 36,
			_ => 12
		};

		SendButton.IsEnabled = false;
		SetStatus("İşlem yapılıyor...", Colors.Blue);

		var response = await _sqlService.SendLicenseAsync(new SendLicenseRequest(EmailEntry.Text.Trim(), userCount, months, appType));

		if (response?.Success == true)
		{
			SetStatus(response.Message, response.MailSent ? Colors.Green : Colors.Orange);
			await LoadLicensesAsync();
		}
		else
		{
			SetStatus("Veritabanı/API hatası.", Colors.Red);
		}

		SendButton.IsEnabled = true;
	}

	private async void OnRefreshClicked(object? sender, EventArgs e)
	{
		await LoadLicensesAsync();
	}

	private async Task LoadLicensesAsync()
	{
		try
		{
		 string appType = AppTypePicker?.SelectedIndex == 1 ? "Stok" : "Uygulama";
		 var list = await _sqlService.GetLicensesAsync(appType);
			Licenses.Clear();
			foreach (var item in list)
			{
				Licenses.Add(item);
			}

			if (list.Count > 0)
			{
				SetStatus("Liste güncellendi.", Colors.Gray);
			}
		}
		catch (Exception ex)
		{
			SetStatus("Liste yüklenemedi: " + ex.Message, Colors.Red);
		}
	}

	private void OnAppTypeChanged(object sender, EventArgs e)
	{
		if (UserCountEntry != null)
		{
			UserCountEntry.IsVisible = AppTypePicker.SelectedIndex != 1;
		}
		_ = LoadLicensesAsync();
	}

	private void SetStatus(string message, Color color)
	{
		StatusLabel.Text = message;
		StatusLabel.TextColor = color;
	}
}
