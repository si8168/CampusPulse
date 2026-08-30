namespace CampusPulse.Helpers;

public class PasswordHasher : ContentPage
{
	public PasswordHasher()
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

// SECURITY & UTILITY //