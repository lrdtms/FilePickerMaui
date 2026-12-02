using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FilePickerMaui.ViewModels;

public partial class MainViewModel : ObservableObject
{
	private readonly IFilePicker _filePicker;

	public MainViewModel(IFilePicker filePicker) => _filePicker = filePicker;

	[ObservableProperty]
	public partial string SelectedFileName { get; set; } = "No file picked";

	[ObservableProperty]
	public partial string ContentType { get; set; } = string.Empty;

	[RelayCommand]
	private async Task PickFileAsync()
	{
		try
		{
			var result = await _filePicker.PickAsync(new PickOptions { PickerTitle = "Choose a file" });

			if (result is null)
			{
				SelectedFileName = "Cancelled";
				ContentType = string.Empty;
				return;
			}

			SelectedFileName = result.FileName;
			ContentType = result.ContentType ?? string.Empty;
		}
		catch (TaskCanceledException)
		{
			SelectedFileName = "Picker was already open; previous request cancelled";
		}
		catch (Exception ex)
		{
			SelectedFileName = $"Error: {ex.Message}";
		}
	}
}
