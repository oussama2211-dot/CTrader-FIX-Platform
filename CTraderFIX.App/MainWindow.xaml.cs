
using System;
using System.Windows;
using System.Windows.Media;

namespace CTraderFIX.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        AddLog("Application started.");
        AddLog("FIX 4.4 workstation initialized.");
        AddLog("Waiting for connection configuration.");
    }

    private void AddLog(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss");

        LogsListBox.Items.Add($"[{timestamp}] {message}");
        LogsListBox.ScrollIntoView(LogsListBox.Items[^1]);
    }

    private void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        string host = HostTextBox.Text.Trim();
        string username = UsernameTextBox.Text.Trim();
        string password = PasswordInput.Password;
        string senderCompId = SenderCompIdTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(senderCompId))
        {
            MessageBox.Show(
                "Please complete the connection settings.",
                "Missing Information",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        AddLog("Connection settings validated.");
        AddLog("Connection engine integration is the next step.");

        MessageBox.Show(
            "The interface is ready. The FIX connection engine has not been connected to these buttons yet.",
            "Interface Ready",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void DisconnectButton_Click(object sender, RoutedEventArgs e)
    {
        AddLog("No active FIX connection to disconnect.");
    }
}
