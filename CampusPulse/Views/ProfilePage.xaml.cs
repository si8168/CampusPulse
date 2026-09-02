using Microsoft.Maui.Controls;
using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class ProfilePage : ContentPage
{
    public ProfilePage(ProfileViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}