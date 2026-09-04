using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class AdminModerationPage : ContentPage
{
    private readonly AdministratorModerationViewModel _adminService;

    public AdminModerationPage()
    {
        InitializeComponent();

        _adminService = new AdministratorModerationViewModel();
    }


    // =========================================================
    // POSTS
    // =========================================================

    private async void DeletePost_Clicked(object sender, EventArgs e)
    {
        int postId = 1; // Placeholder ID

        bool result = await _adminService.DeletePostAsync(postId);

        await DisplayAlert(
            "Delete Post",
            result ? "Post deleted successfully." : "Unable to delete post.",
            "OK");
    }


    // =========================================================
    // REPORTS
    // =========================================================

    private async void ViewReports_Clicked(object sender, EventArgs e)
    {
        var reports = await _adminService.GetReportsAsync();

        await DisplayAlert(
            "Reports",
            $"Reports retrieved: {reports.Count}",
            "OK");
    }


    private async void ViewPendingReports_Clicked(object sender, EventArgs e)
    {
        var reports = await _adminService.GetPendingReportsAsync();

        await DisplayAlert(
            "Pending Reports",
            $"Pending reports: {reports.Count}",
            "OK");
    }


    private async void ResolveReport_Clicked(object sender, EventArgs e)
    {
        int reportId = 1; // Placeholder ID

        bool result = await _adminService.ResolveReportAsync(reportId);

        await DisplayAlert(
            "Resolve Report",
            result ? "Report resolved successfully." : "Unable to resolve report.",
            "OK");
    }


    private async void DismissReport_Clicked(object sender, EventArgs e)
    {
        int reportId = 1; // Placeholder ID

        bool result = await _adminService.DismissReportAsync(reportId);

        await DisplayAlert(
            "Dismiss Report",
            result ? "Report dismissed successfully." : "Unable to dismiss report.",
            "OK");
    }


    // =========================================================
    // USER ACCOUNTS
    // =========================================================

    private async void ResetPassword_Clicked(object sender, EventArgs e)
    {
        int userId = 1; // Placeholder ID

        bool result = await _adminService.ResetPasswordAsync(userId);

        await DisplayAlert(
            "Reset Password",
            result ? "Password reset process started." : "Unable to reset password.",
            "OK");
    }


    private async void DeactivateAccount_Clicked(object sender, EventArgs e)
    {
        int userId = 1; // Placeholder ID

        bool result = await _adminService.DeactivateAccountAsync(userId);

        await DisplayAlert(
            "Deactivate Account",
            result ? "Account deactivated successfully." : "Unable to deactivate account.",
            "OK");
    }


    private async void DeleteAccount_Clicked(object sender, EventArgs e)
    {
        int userId = 1; // Placeholder ID

        bool result = await _adminService.DeleteAccountAsync(userId);

        await DisplayAlert(
            "Delete Account",
            result ? "Account deleted successfully." : "Unable to delete account.",
            "OK");
    }
}