namespace CampusPulse.ViewModels;

public class AdminModerationViewModel : ContentPage
{
	public AdminModerationViewModel()
	{
		Content = new VerticalStackLayout
		{
			Children = {
				new Label { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, Text = "Welcome to .NET MAUI!"
				}
			}
		};
	}
}